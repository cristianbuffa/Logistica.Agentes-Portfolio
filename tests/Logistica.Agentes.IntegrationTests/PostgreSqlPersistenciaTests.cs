using System.Data.Common;
using Logistica.Agentes.Aplicacion.Pedidos;
using Logistica.Agentes.Dominio.Entregas;
using Logistica.Agentes.Dominio.Manufactura.Materiales;
using Logistica.Agentes.Dominio.Manufactura.OrdenesProduccion;
using Logistica.Agentes.Dominio.Manufactura.Productos;
using Logistica.Agentes.Dominio.Pedidos;
using Logistica.Agentes.Infraestructura.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Logistica.Agentes.Rag;
using Pgvector.EntityFrameworkCore;

namespace Logistica.Agentes.IntegrationTests;

[AttributeUsage(AttributeTargets.Method)]
public sealed class PostgreSqlFactAttribute : FactAttribute
{
    public PostgreSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LOGISTICA_TEST_CONNECTION")))
        {
            Skip = "Configure LOGISTICA_TEST_CONNECTION para ejecutar pruebas contra PostgreSQL real.";
        }
    }
}

[CollectionDefinition("PostgreSQL integration")]
public sealed class PostgreSqlIntegrationCollection
{
}

[Collection("PostgreSQL integration")]
public sealed class PostgreSqlPersistenciaTests : IAsyncLifetime
{
    private readonly string? _connectionString =
        Environment.GetEnvironmentVariable("LOGISTICA_TEST_CONNECTION");
    private readonly string _schema = $"logistica_test_{Guid.NewGuid():N}";
    private DbContextOptions<LogisticaDbContext> _options = null!;

    public async Task InitializeAsync()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
        {
            return;
        }

        await using (var context = CrearContexto(_connectionString))
        {
            await context.Database.OpenConnectionAsync();
            await using var command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = $"CREATE SCHEMA \"{_schema}\"";
            await command.ExecuteNonQueryAsync();
        }

        var connectionBuilder = new DbConnectionStringBuilder
        {
            ConnectionString = _connectionString
        };
        connectionBuilder["Search Path"] = $"{_schema},public";
        _options = new DbContextOptionsBuilder<LogisticaDbContext>()
            .UseNpgsql(connectionBuilder.ConnectionString, npgsql => npgsql.UseVector())
            .Options;

        await using var migrationContext = new LogisticaDbContext(_options);
        await migrationContext.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
        {
            return;
        }

        await using var context = CrearContexto(_connectionString);
        await context.Database.OpenConnectionAsync();
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = $"DROP SCHEMA IF EXISTS \"{_schema}\" CASCADE";
        await command.ExecuteNonQueryAsync();
    }

    [PostgreSqlFact]
    public async Task Migraciones_CreanTablasRelacionesEIndicesEsperados()
    {
        await using var context = new LogisticaDbContext(_options);
        var connection = context.Database.GetDbConnection();
        await context.Database.OpenConnectionAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                (SELECT COUNT(*) = 6
                 FROM pg_constraint
                 WHERE connamespace = current_schema()::regnamespace AND contype = 'f')
                AND
                (SELECT COUNT(*) = 2
                 FROM pg_indexes
                 WHERE schemaname = current_schema()
                   AND indexname IN (
                       'IX_entregas_pedido_id',
                       'IX_entregas_historial_entrega_id_orden')
                   AND indexdef LIKE 'CREATE UNIQUE INDEX%')
                AND
                (SELECT COUNT(*) = 3
                 FROM "__EFMigrationsHistory")
                AND
                (SELECT COUNT(*) = 1
                 FROM "__EFMigrationsHistory"
                 WHERE "MigrationId" = '20261016172504_Inicial')
                AND
                (SELECT COUNT(*) = 1
                 FROM "__EFMigrationsHistory"
                 WHERE "MigrationId" = '20261126124655_AgregarManufactura')
                AND
                (SELECT COUNT(*) = 1
                 FROM "__EFMigrationsHistory"
                 WHERE "MigrationId" = '20261202120000_AgregarRag')
                AND EXISTS (
                    SELECT 1
                    FROM information_schema.tables
                    WHERE table_schema = current_schema()
                      AND table_name IN (
                          'materiales',
                          'productos',
                          'productos_materiales',
                          'rag_documents',
                          'rag_chunks',
                          'ordenes_produccion')
                    GROUP BY table_schema
                    HAVING COUNT(*) = 6)
            """;

        Assert.True((bool)(await command.ExecuteScalarAsync())!);

        var entrega = context.Model.FindEntityType(typeof(Entrega))!;
        var relacion = Assert.Single(entrega.GetForeignKeys());
        Assert.True(relacion.IsUnique);
    }

    [PostgreSqlFact]
    public async Task Rag_BuscaFragmentosPorDistanciaCoseno()
    {
        await using var context = new LogisticaDbContext(_options);
        var repositorio = new RepositorioRagPostgres(context);
        var consulta = new float[ConfiguracionRag.DimensionesEmbeddingIniciales];
        consulta[0] = 1;
        var cercano = (float[])consulta.Clone();
        var lejano = new float[ConfiguracionRag.DimensionesEmbeddingIniciales];
        lejano[1] = 1;

        await repositorio.ReemplazarDocumentoAsync(
            "guia.txt",
            ".txt",
            new string('a', 64),
            [
                new FragmentoRagIndexado(0, "Fragmento lejano", lejano),
                new FragmentoRagIndexado(1, "Fragmento cercano", cercano)
            ],
            CancellationToken.None);

        var resultados = await repositorio.BuscarAsync(consulta, 2, CancellationToken.None);

        Assert.Equal("Fragmento cercano", resultados[0].Contenido);
        Assert.True(resultados[0].DistanciaCoseno < resultados[1].DistanciaCoseno);
    }

    [PostgreSqlFact]
    public async Task Manufactura_PersisteProductoComposicionMaterialYOrden()
    {
        var material = new Material(Guid.NewGuid(), "MAT-PG-1", "Acero", "kg", 20m);
        var producto = new Producto(
            Guid.NewGuid(),
            "PROD-PG-1",
            "Soporte",
            "Soporte metálico",
            [new MaterialRequerido(material.Id, 1.5m)]);
        var orden = new OrdenProduccion(
            Guid.NewGuid(),
            "OP-PG-1",
            producto.Id,
            4,
            EstadoOrdenProduccion.Planificada,
            new DateOnly(2026, 11, 26),
            new DateOnly(2026, 12, 1));

        await using (var escritura = new LogisticaDbContext(_options))
        {
            escritura.Materiales.Add(material);
            escritura.Productos.Add(producto);
            escritura.OrdenesProduccion.Add(orden);
            await escritura.SaveChangesAsync();
        }

        await using var lectura = new LogisticaDbContext(_options);
        var materialGuardado = await lectura.Materiales.SingleAsync(item => item.Id == material.Id);
        var productoGuardado = await lectura.Productos
            .Include(item => item.Materiales)
            .SingleAsync(item => item.Id == producto.Id);
        var ordenGuardada = await lectura.OrdenesProduccion.SingleAsync(item => item.Id == orden.Id);

        Assert.Equal(20m, materialGuardado.StockDisponible);
        Assert.Equal(1.5m, Assert.Single(productoGuardado.Materiales).Cantidad);
        Assert.Equal(material.Id, Assert.Single(productoGuardado.Materiales).MaterialId);
        Assert.Equal(producto.Id, ordenGuardada.ProductoId);
        Assert.Equal(EstadoOrdenProduccion.Planificada, ordenGuardada.Estado);
    }

    [PostgreSqlFact]
    public async Task PedidoYEntrega_SeRecuperanDespuesDeCerrarElContexto()
    {
        var creacion = DateTimeOffset.UtcNow.AddDays(-2).ToOffset(TimeSpan.FromHours(-4));
        var estimada = DateTimeOffset.UtcNow.AddDays(-1).ToOffset(TimeSpan.FromHours(3));
        Guid pedidoId;

        await using (var contextoEscritura = new LogisticaDbContext(_options))
        {
            var pedido = new Pedido("PED-PG-1", "Cliente", "Calle 1", estimada, creacion);
            pedidoId = pedido.Id;
            contextoEscritura.Pedidos.Add(pedido);
            await contextoEscritura.SaveChangesAsync();
        }

        await using var contextoLectura = new LogisticaDbContext(_options);
        var recuperado = await contextoLectura.PedidosConHistorialOrdenado
            .SingleAsync(pedido => pedido.Id == pedidoId);

        Assert.Equal("PED-PG-1", recuperado.Numero);
        Assert.Equal(EstadoEntrega.Pendiente, recuperado.Entrega.Estado);
        Assert.Equal(ConPrecisionPostgreSql(creacion), recuperado.FechaCreacion);
        Assert.Equal(ConPrecisionPostgreSql(estimada), recuperado.Entrega.FechaEstimadaEntrega);
        Assert.Equal(TimeSpan.Zero, recuperado.FechaCreacion.Offset);
        Assert.Equal(TimeSpan.Zero, recuperado.Entrega.FechaEstimadaEntrega.Offset);
        Assert.Empty(recuperado.Entrega.Historial);
    }

    [PostgreSqlFact]
    public async Task AgregadoCompleto_SePersisteEnLaPrimeraEscrituraConElHistorialEnOrden()
    {
        var fechaCreacion = DateTimeOffset.UtcNow.AddDays(-3);
        var fechaEstimada = DateTimeOffset.UtcNow.AddDays(2);
        Guid pedidoId;

        await using (var contextoEscritura = new LogisticaDbContext(_options))
        {
            var pedido = new Pedido(
                "PED-PG-INICIAL-COMPLETO",
                "Cliente",
                "Calle 3",
                fechaEstimada,
                fechaCreacion);
            pedido.Entrega.CambiarEstado(EstadoEntrega.Asignada);
            pedido.Entrega.CambiarEstado(EstadoEntrega.EnTransito);
            pedidoId = pedido.Id;

            contextoEscritura.Pedidos.Add(pedido);
            await contextoEscritura.SaveChangesAsync();
        }

        await using var contextoLectura = new LogisticaDbContext(_options);
        var recuperado = await contextoLectura.PedidosConHistorialOrdenado
            .SingleAsync(pedido => pedido.Id == pedidoId);

        Assert.Equal(EstadoEntrega.EnTransito, recuperado.Entrega.Estado);
        Assert.Equal(2, recuperado.Entrega.Historial.Count);
        Assert.Collection(
            recuperado.Entrega.Historial,
            cambio =>
            {
                Assert.Equal(EstadoEntrega.Pendiente, cambio.EstadoAnterior);
                Assert.Equal(EstadoEntrega.Asignada, cambio.EstadoNuevo);
            },
            cambio =>
            {
                Assert.Equal(EstadoEntrega.Asignada, cambio.EstadoAnterior);
                Assert.Equal(EstadoEntrega.EnTransito, cambio.EstadoNuevo);
            });
    }

    [PostgreSqlFact]
    public async Task HistorialEstadosYFechaReal_SePersistenEnOrdenYEnUtc()
    {
        var fechaCreacion = DateTimeOffset.UtcNow.AddDays(-3);
        var fechaEstimada = DateTimeOffset.UtcNow.AddDays(-2);
        Guid pedidoId;

        await using (var contextoEscritura = new LogisticaDbContext(_options))
        {
            var pedido = new Pedido("PED-PG-2", "Cliente", "Calle 2", fechaEstimada, fechaCreacion);
            pedidoId = pedido.Id;
            contextoEscritura.Pedidos.Add(pedido);
            await contextoEscritura.SaveChangesAsync();
        }

        var instanteAsignacion = DateTimeOffset.UtcNow.AddHours(-2).ToOffset(TimeSpan.FromHours(2));
        var instanteTransito = DateTimeOffset.UtcNow.AddHours(-1).ToOffset(TimeSpan.FromHours(-3));
        var fechaEntregaReal = DateTimeOffset.UtcNow.AddMinutes(-10).ToOffset(TimeSpan.FromHours(5));

        await using (var contextoActualizacion = new LogisticaDbContext(_options))
        {
            var pedido = await contextoActualizacion.PedidosConHistorialOrdenado
                .SingleAsync(pedido => pedido.Id == pedidoId);
            pedido.Entrega.CambiarEstado(EstadoEntrega.Asignada, instanteAsignacion);
            pedido.Entrega.CambiarEstado(EstadoEntrega.EnTransito, instanteTransito);
            pedido.Entrega.RegistrarEntrega(fechaEntregaReal);
            await contextoActualizacion.SaveChangesAsync();
        }

        await using var contextoLectura = new LogisticaDbContext(_options);
        var recuperado = await contextoLectura.PedidosConHistorialOrdenado
            .SingleAsync(pedido => pedido.Id == pedidoId);
        var historial = recuperado.Entrega.Historial;

        Assert.Equal(EstadoEntrega.Entregada, recuperado.Entrega.Estado);
        Assert.Equal(ConPrecisionPostgreSql(fechaEntregaReal), recuperado.Entrega.FechaEntregaReal);
        Assert.Equal(TimeSpan.Zero, recuperado.Entrega.FechaEntregaReal!.Value.Offset);
        Assert.Collection(
            historial,
            cambio =>
            {
                Assert.Equal(EstadoEntrega.Pendiente, cambio.EstadoAnterior);
                Assert.Equal(EstadoEntrega.Asignada, cambio.EstadoNuevo);
                Assert.Equal(ConPrecisionPostgreSql(instanteAsignacion), cambio.FechaCambio);
            },
            cambio =>
            {
                Assert.Equal(EstadoEntrega.Asignada, cambio.EstadoAnterior);
                Assert.Equal(EstadoEntrega.EnTransito, cambio.EstadoNuevo);
                Assert.Equal(ConPrecisionPostgreSql(instanteTransito), cambio.FechaCambio);
            },
            cambio =>
            {
                Assert.Equal(EstadoEntrega.EnTransito, cambio.EstadoAnterior);
                Assert.Equal(EstadoEntrega.Entregada, cambio.EstadoNuevo);
                Assert.Equal(TimeSpan.Zero, cambio.FechaCambio.Offset);
            });
    }

    [PostgreSqlFact]
    public async Task ConsultaDeDemoradas_UsaPostgresFechaDeReferenciaYReglaDelDominio()
    {
        var fechaReferencia = DateTimeOffset.UtcNow.AddDays(-1);
        var fechaCreacion = fechaReferencia.AddDays(-10);
        var vencida = fechaReferencia.AddMinutes(-1);
        var posterior = fechaReferencia.AddMinutes(1);
        var pendienteEnLimite = new Pedido(
            "PED-PG-DEMORA-LIMITE",
            "Cliente",
            "Calle 4",
            fechaReferencia,
            fechaCreacion);
        var asignadaVencida = new Pedido(
            "PED-PG-DEMORA-ASIGNADA",
            "Cliente",
            "Calle 5",
            vencida,
            fechaCreacion);
        asignadaVencida.Entrega.CambiarEstado(EstadoEntrega.Asignada);

        var transitoPosterior = new Pedido(
            "PED-PG-DEMORA-FUTURA",
            "Cliente",
            "Calle 6",
            posterior,
            fechaCreacion);
        transitoPosterior.Entrega.CambiarEstado(EstadoEntrega.Asignada);
        transitoPosterior.Entrega.CambiarEstado(EstadoEntrega.EnTransito);

        var entregadaVencida = new Pedido(
            "PED-PG-DEMORA-ENTREGADA",
            "Cliente",
            "Calle 7",
            vencida,
            fechaCreacion);
        entregadaVencida.Entrega.CambiarEstado(EstadoEntrega.Asignada);
        entregadaVencida.Entrega.CambiarEstado(EstadoEntrega.EnTransito);
        entregadaVencida.Entrega.RegistrarEntrega(DateTimeOffset.UtcNow.AddMinutes(-1));

        var canceladaVencida = new Pedido(
            "PED-PG-DEMORA-CANCELADA",
            "Cliente",
            "Calle 8",
            vencida,
            fechaCreacion);
        canceladaVencida.Entrega.CambiarEstado(EstadoEntrega.Cancelada);

        var pedidosEsperados = new[] { pendienteEnLimite, asignadaVencida };
        var todosLosPedidos = new[]
        {
            pendienteEnLimite,
            asignadaVencida,
            transitoPosterior,
            entregadaVencida,
            canceladaVencida
        };

        await using (var contextoEscritura = new LogisticaDbContext(_options))
        {
            contextoEscritura.Pedidos.AddRange(todosLosPedidos);
            await contextoEscritura.SaveChangesAsync();
        }

        List<Guid> candidatosIds;
        await using (var contextoConsulta = new LogisticaDbContext(_options))
        {
            candidatosIds = await contextoConsulta
                .PedidosCandidatosDemorados(fechaReferencia)
                .Select(pedido => pedido.Id)
                .ToListAsync();
        }

        Assert.Equal(
            pedidosEsperados.Select(pedido => pedido.Id).Order(),
            candidatosIds.Order());
        Assert.DoesNotContain(transitoPosterior.Id, candidatosIds);
        Assert.DoesNotContain(entregadaVencida.Id, candidatosIds);
        Assert.DoesNotContain(canceladaVencida.Id, candidatosIds);

        var schemaConnectionBuilder = new DbConnectionStringBuilder
        {
            ConnectionString = _connectionString!
        };
        schemaConnectionBuilder["Search Path"] = _schema;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:LogisticaDb"] = schemaConnectionBuilder.ConnectionString
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogisticaPostgres(configuration);
        services.AddScoped<IPedidos, Pedidos>();
        await using var serviceProvider = services.BuildServiceProvider();
        await using var scope = serviceProvider.CreateAsyncScope();
        var casoDeUso = scope.ServiceProvider.GetRequiredService<IPedidos>();

        var demoradas = await casoDeUso.ListarEntregasDemoradasAsync(
            fechaReferencia,
            CancellationToken.None);

        Assert.Equal(
            pedidosEsperados.Select(pedido => pedido.Id).Order(),
            demoradas.Select(entrega => entrega.PedidoId).Order());
        Assert.All(
            demoradas,
            entrega => Assert.True(
                todosLosPedidos.Single(pedido => pedido.Id == entrega.PedidoId)
                    .Entrega.EstaDemorada(fechaReferencia)));
    }

    private static LogisticaDbContext CrearContexto(string connectionString)
    {
        var options = new DbContextOptionsBuilder<LogisticaDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.UseVector())
            .Options;
        return new LogisticaDbContext(options);
    }

    private static DateTimeOffset ConPrecisionPostgreSql(DateTimeOffset fecha)
    {
        var utc = fecha.ToUniversalTime();
        return new DateTimeOffset(utc.Ticks - utc.Ticks % 10, TimeSpan.Zero);
    }
}