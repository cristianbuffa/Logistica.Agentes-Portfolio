using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Logistica.Agentes.Aplicacion.Pedidos;
using Logistica.Agentes.Dominio.Entregas;
using Logistica.Agentes.Dominio.Pedidos;
using Logistica.Agentes.Infraestructura.Persistencia;
using Logistica.Agentes.Mcp.Herramientas;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Pgvector.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Logistica.Agentes.IntegrationTests;

[Collection("PostgreSQL integration")]
public sealed class PedidosApiPostgreSqlTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string? _connectionString =
        Environment.GetEnvironmentVariable("LOGISTICA_TEST_CONNECTION");
    private readonly string _schema = $"logistica_api_test_{Guid.NewGuid():N}";
    private DbContextOptions<LogisticaDbContext> _options = null!;
    private string _schemaConnectionString = null!;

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
        _schemaConnectionString = connectionBuilder.ConnectionString;
        _options = new DbContextOptionsBuilder<LogisticaDbContext>()
            .UseNpgsql(_schemaConnectionString, npgsql => npgsql.UseVector())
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
    public async Task Api_PersisteFlujoDeEntregaEnPostgreSqlEntreRequests()
    {
        using var factory = CrearAplicacion();
        using var client = factory.CreateClient();
        var ahora = DateTimeOffset.UtcNow;
        var fechaCreacion = ahora.AddHours(-1);
        var fechaEstimada = ahora.AddDays(1);

        using var crearResponse = await client.PostAsJsonAsync("/api/pedidos", new
        {
            numero = $"PED-API-PG-{Guid.NewGuid():N}",
            destinatario = "Cliente de integración",
            direccionDestino = "Calle 123",
            fechaCreacion,
            fechaEstimadaEntrega = fechaEstimada
        });

        Assert.Equal(HttpStatusCode.Created, crearResponse.StatusCode);
        var creado = await crearResponse.Content.ReadFromJsonAsync<PedidoDto>(OpcionesJson);
        Assert.NotNull(creado);
        Assert.Equal(EstadoEntrega.Pendiente, creado.Entrega.Estado);
        Assert.Empty(creado.Entrega.Historial);

        using var asignarResponse = await client.PostAsJsonAsync(
            $"/api/pedidos/{creado.Id}/entrega/estado",
            new { estado = "Asignada" });
        Assert.Equal(HttpStatusCode.OK, asignarResponse.StatusCode);

        using var transitoResponse = await client.PostAsJsonAsync(
            $"/api/pedidos/{creado.Id}/entrega/estado",
            new { estado = "EnTransito" });
        Assert.Equal(HttpStatusCode.OK, transitoResponse.StatusCode);

        var fechaEntregaReal = DateTimeOffset.UtcNow;
        using var registrarResponse = await client.PostAsJsonAsync(
            $"/api/pedidos/{creado.Id}/entrega/registrar",
            new { fechaEntregaReal });
        Assert.Equal(HttpStatusCode.OK, registrarResponse.StatusCode);

        using var consultaResponse = await client.GetAsync($"/api/pedidos/{creado.Id}");
        Assert.Equal(HttpStatusCode.OK, consultaResponse.StatusCode);
        var consultado = await consultaResponse.Content.ReadFromJsonAsync<PedidoDto>(OpcionesJson);

        Assert.NotNull(consultado);
        Assert.Equal(creado.Id, consultado.Id);
        Assert.Equal(EstadoEntrega.Entregada, consultado.Entrega.Estado);
        Assert.Equal(ConPrecisionPostgreSql(fechaCreacion), consultado.FechaCreacion);
        Assert.Equal(ConPrecisionPostgreSql(fechaEstimada), consultado.Entrega.FechaEstimadaEntrega);
        Assert.Equal(ConPrecisionPostgreSql(fechaEntregaReal), consultado.Entrega.FechaEntregaReal);
        Assert.Equal(TimeSpan.Zero, consultado.FechaCreacion.Offset);
        Assert.Equal(TimeSpan.Zero, consultado.Entrega.FechaEntregaReal!.Value.Offset);
        Assert.Collection(
            consultado.Entrega.Historial,
            cambio =>
            {
                Assert.Equal(EstadoEntrega.Pendiente, cambio.EstadoAnterior);
                Assert.Equal(EstadoEntrega.Asignada, cambio.EstadoNuevo);
            },
            cambio =>
            {
                Assert.Equal(EstadoEntrega.Asignada, cambio.EstadoAnterior);
                Assert.Equal(EstadoEntrega.EnTransito, cambio.EstadoNuevo);
            },
            cambio =>
            {
                Assert.Equal(EstadoEntrega.EnTransito, cambio.EstadoAnterior);
                Assert.Equal(EstadoEntrega.Entregada, cambio.EstadoNuevo);
            });

        await using var verificationContext = new LogisticaDbContext(_options);
        var almacenado = await verificationContext.PedidosConHistorialOrdenado
            .SingleAsync(pedido => pedido.Id == creado.Id);
        Assert.Equal(EstadoEntrega.Entregada, almacenado.Entrega.Estado);
        Assert.Equal(3, almacenado.Entrega.Historial.Count);
    }

    [PostgreSqlFact]
    public async Task Readiness_RespondeSaludableCuandoPostgreSqlEstaDisponible()
    {
        using var factory = CrearAplicacion();
        using var client = factory.CreateClient();

        using var livenessResponse = await client.GetAsync("/health/live");
        using var readinessResponse = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, livenessResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, readinessResponse.StatusCode);
        Assert.Equal("Healthy", (await readinessResponse.Content.ReadAsStringAsync()).Trim());
    }

    [PostgreSqlFact]
    public async Task Mcp_ConsultaPedidosYDemoradasEnPostgreSql()
    {
        var fechaReferencia = DateTimeOffset.UtcNow;
        var pedido = new Pedido(
            $"PED-MCP-PG-{Guid.NewGuid():N}",
            "Cliente de integración",
            "Calle 123",
            fechaReferencia.AddDays(-1),
            fechaReferencia.AddDays(-2));

        await using (var contexto = new LogisticaDbContext(_options))
        {
            contexto.Pedidos.Add(pedido);
            await contexto.SaveChangesAsync();
        }

        using var factory = CrearServidorMcp();
        using var httpClient = factory.CreateClient();
        await using var mcpClient = await McpClient.CreateAsync(new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(httpClient.BaseAddress!, "/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp
            },
            httpClient));

        var herramientas = await mcpClient.ListToolsAsync();
        Assert.Equal(
            [
                "analizar_disponibilidad_orden_produccion",
                "listar_entregas_demoradas",
                "listar_materiales",
                "listar_ordenes_produccion",
                "listar_pedidos",
                "listar_productos",
                "obtener_material",
                "obtener_orden_produccion",
                "obtener_pedido",
                "obtener_producto"
            ],
            herramientas.Select(herramienta => herramienta.Name).Order().ToArray());
        Assert.All(
            herramientas,
            herramienta =>
            {
                Assert.True(herramienta.ProtocolTool.Annotations?.ReadOnlyHint);
                Assert.False(herramienta.ProtocolTool.Annotations?.DestructiveHint);
            });

        var listado = await mcpClient.CallToolAsync(
            "listar_pedidos",
            new Dictionary<string, object?>());
        var consulta = await mcpClient.CallToolAsync(
            "obtener_pedido",
            new Dictionary<string, object?> { ["pedidoId"] = pedido.Id.ToString() });
        var demoradas = await mcpClient.CallToolAsync(
            "listar_entregas_demoradas",
            new Dictionary<string, object?> { ["fechaReferencia"] = fechaReferencia });

        Assert.Contains(pedido.Id.ToString(), Assert.IsType<TextContentBlock>(
            Assert.Single(listado.Content)).Text);
        Assert.Contains(pedido.Id.ToString(), Assert.IsType<TextContentBlock>(
            Assert.Single(consulta.Content)).Text);
        Assert.Contains(pedido.Id.ToString(), Assert.IsType<TextContentBlock>(
            Assert.Single(demoradas.Content)).Text);
    }

    private WebApplicationFactory<Program> CrearAplicacion() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureIntegrationTestAuthentication();
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:LogisticaDb", _schemaConnectionString);
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:LogisticaDb"] = _schemaConnectionString
                }));
        });

    private WebApplicationFactory<Logistica.Agentes.Mcp.Program> CrearServidorMcp() =>
        new WebApplicationFactory<Logistica.Agentes.Mcp.Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:LogisticaDb", _schemaConnectionString);
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:LogisticaDb"] = _schemaConnectionString
                }));
        });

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
