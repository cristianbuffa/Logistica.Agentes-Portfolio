using Logistica.Agentes.Dominio.Entregas;
using Logistica.Agentes.Dominio.Manufactura.Materiales;
using Logistica.Agentes.Dominio.Manufactura.OrdenesProduccion;
using Logistica.Agentes.Dominio.Manufactura.Productos;
using Logistica.Agentes.Dominio.Pedidos;
using Logistica.Agentes.Infraestructura.Persistencia;
using Logistica.Agentes.Infraestructura.Persistencia.Autorizacion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Pgvector.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Logistica.Agentes.UnitTests.Persistencia;

public sealed class LogisticaDbContextModelTests
{
    [Fact]
    public void Modelo_MapeaElAgregadoConHistorialOrdenadoYEstadosComoTexto()
    {
        using var context = CrearContexto();
        var pedido = context.Model.FindEntityType(typeof(Pedido))!;
        var entrega = context.Model.FindEntityType(typeof(Entrega))!;
        var historial = entrega.FindNavigation(nameof(Entrega.Historial))!.TargetEntityType;

        Assert.Equal("pedidos", pedido.GetTableName());
        Assert.Equal("entregas", entrega.GetTableName());
        Assert.Equal("entregas_historial", historial.GetTableName());
        Assert.Null(pedido.FindProperty(nameof(Pedido.FechaCreacion)));

        var relacion = Assert.Single(entrega.GetForeignKeys());
        Assert.True(relacion.IsUnique);
        Assert.Equal(typeof(Pedido), relacion.PrincipalEntityType.ClrType);

        Assert.Equal(
            new[] { "EntregaId", "Id" },
            historial.FindPrimaryKey()!.Properties.Select(property => property.Name));
        Assert.True(historial.GetIndexes()
            .Single(index => index.Properties.Any(property => property.Name == "Orden"))
            .IsUnique);
        Assert.Equal(
            typeof(string),
            entrega.FindProperty(nameof(Entrega.Estado))!.GetTypeMapping().Converter!.ProviderClrType);
        Assert.Equal(
            typeof(string),
            historial.FindProperty(nameof(CambioEstadoEntrega.EstadoAnterior))!
                .GetTypeMapping().Converter!.ProviderClrType);
        Assert.Equal(
            "timestamp with time zone",
            entrega.FindProperty("FechaCreacion")!.GetColumnType());
    }

    [Fact]
    public void Modelo_MapeaManufacturaConComposicionYOrdenesRelacionadas()
    {
        using var context = CrearContexto();
        var material = context.Model.FindEntityType(typeof(Material))!;
        var producto = context.Model.FindEntityType(typeof(Producto))!;
        var orden = context.Model.FindEntityType(typeof(OrdenProduccion))!;
        var composicion = producto.FindNavigation(nameof(Producto.Materiales))!.TargetEntityType;

        Assert.Equal("materiales", material.GetTableName());
        Assert.Equal("productos", producto.GetTableName());
        Assert.Equal("productos_materiales", composicion.GetTableName());
        Assert.Equal("ordenes_produccion", orden.GetTableName());
        Assert.Contains(
            composicion.GetForeignKeys(),
            foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(Material));
        Assert.Contains(
            orden.GetForeignKeys(),
            foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(Producto));
    }

    [Fact]
    public void Modelo_MapeaCatalogoDeAutorizacionYPermisosIniciales()
    {
        using var context = CrearContexto();
        var model = context.GetService<IDesignTimeModel>().Model;
        var usuario = model.FindEntityType(typeof(UsuarioAutorizacion))!;
        var rol = model.FindEntityType(typeof(RolAutorizacion))!;
        var permiso = model.FindEntityType(typeof(PermisoAutorizacion))!;
        var funcionalidad = model.FindEntityType(typeof(FuncionalidadAutorizacion))!;
        var asignacionRolPermiso = model.FindEntityType(typeof(RolPermisoAutorizacion))!;

        Assert.Equal("usuarios", usuario.GetTableName());
        Assert.Equal("roles", rol.GetTableName());
        Assert.Equal("permisos", permiso.GetTableName());
        Assert.Equal("funcionalidades", funcionalidad.GetTableName());
        Assert.Equal("usuarios_roles", model
            .FindEntityType(typeof(UsuarioRolAutorizacion))!
            .GetTableName());
        Assert.Equal("roles_permisos", asignacionRolPermiso.GetTableName());
        Assert.Equal(
            4,
            funcionalidad.GetSeedData().Count());
        Assert.Equal(
            4,
            permiso.GetSeedData().Count());
        Assert.Equal(
            5,
            asignacionRolPermiso.GetSeedData().Count());
        Assert.Contains(
            asignacionRolPermiso.GetSeedData(),
            seed => Equals(seed[nameof(RolPermisoAutorizacion.RolId)], CatalogoAutorizacionIds.RolOperadorLogistica) &&
                Equals(seed[nameof(RolPermisoAutorizacion.PermisoId)], CatalogoAutorizacionIds.PermisoPedidos));
        Assert.DoesNotContain(
            asignacionRolPermiso.GetSeedData(),
            seed => Equals(seed[nameof(RolPermisoAutorizacion.RolId)], CatalogoAutorizacionIds.RolOperadorLogistica) &&
                Equals(seed[nameof(RolPermisoAutorizacion.PermisoId)], CatalogoAutorizacionIds.PermisoManufactura));
    }

    [Fact]
    public void ConsultaDelAgregado_OrdenaElHistorialPorSuIndicePersistido()
    {
        using var context = CrearContexto();

        var sql = context.PedidosConHistorialOrdenado.ToQueryString();

        var orderByIndex = sql.IndexOf("ORDER BY", StringComparison.OrdinalIgnoreCase);
        Assert.True(orderByIndex >= 0);
        Assert.Contains("orden", sql[orderByIndex..], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ConsultaDeDemoradas_FiltraFechaYEstadosTerminalesEnPostgres()
    {
        using var context = CrearContexto();

        var sql = context.PedidosCandidatosDemorados(DateTimeOffset.UtcNow).ToQueryString();

        var whereIndex = sql.IndexOf("WHERE", StringComparison.OrdinalIgnoreCase);
        var orderByIndex = sql.IndexOf("ORDER BY", StringComparison.OrdinalIgnoreCase);
        Assert.True(whereIndex >= 0);
        Assert.True(orderByIndex > whereIndex);
        Assert.Contains("FechaEstimadaEntrega", sql[whereIndex..orderByIndex]);
        Assert.Contains("Entregada", sql[whereIndex..orderByIndex]);
        Assert.Contains("Cancelada", sql[whereIndex..orderByIndex]);
    }

    [Fact]
    public void Guardar_AsignaAlHistorialIndicesSegunSuOrdenEnElDominio()
    {
        using var context = CrearContexto(new DetenerGuardadoInterceptor());
        var fechaCreacion = DateTimeOffset.UtcNow.AddDays(-2);
        var pedido = new Pedido(
            "PED-ORDEN",
            "Destinatario",
            "Dirección",
            fechaCreacion.AddDays(1),
            fechaCreacion);
        pedido.Entrega.CambiarEstado(EstadoEntrega.Asignada);
        pedido.Entrega.CambiarEstado(EstadoEntrega.EnTransito);
        pedido.Entrega.RegistrarEntrega(DateTimeOffset.UtcNow);
        context.Pedidos.Add(pedido);

        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());

        var ordenes = context.ChangeTracker
            .Entries<CambioEstadoEntrega>()
            .Select(entry => entry.Property<int>("Orden").CurrentValue)
            .ToArray();

        Assert.Equal(new[] { 0, 1, 2 }, ordenes);
    }

    private static LogisticaDbContext CrearContexto(params IInterceptor[] interceptores)
    {
        var opciones = new DbContextOptionsBuilder<LogisticaDbContext>()
            .UseNpgsql(
                "Host=localhost;Database=logistica;Username=unused;Password=unused",
                npgsql => npgsql.UseVector())
            .AddInterceptors(interceptores)
            .Options;

        return new LogisticaDbContext(opciones);
    }

    private sealed class DetenerGuardadoInterceptor : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result) =>
            throw new InvalidOperationException("Guardado detenido para probar el orden.");
    }
}
