using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Logistica.Agentes.Aplicacion.Manufactura;
using Logistica.Agentes.Dominio.Manufactura.Materiales;
using Logistica.Agentes.Dominio.Manufactura.OrdenesProduccion;
using Logistica.Agentes.Dominio.Manufactura.Productos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Logistica.Agentes.IntegrationTests;

public sealed class ManufacturaEndpointsTests
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task Manufactura_PermiteRegistrarConsultarYAnalizarUnaOrden()
    {
        using var factory = CrearAplicacion();
        using var client = factory.CreateClient();

        using var materialResponse = await client.PostAsJsonAsync("/api/manufactura/materiales", new
        {
            codigo = "MAT-API-1",
            nombre = "Acero",
            unidadMedida = "kg",
            stockDisponible = 5m
        });
        Assert.Equal(HttpStatusCode.Created, materialResponse.StatusCode);
        var material = await materialResponse.Content.ReadFromJsonAsync<MaterialDto>(OpcionesJson);
        Assert.NotNull(material);

        using var productoResponse = await client.PostAsJsonAsync("/api/manufactura/productos", new
        {
            codigo = "PROD-API-1",
            nombre = "Soporte",
            descripcion = "Soporte metálico",
            materiales = new[] { new { materialId = material.Id, cantidad = 2m } }
        });
        Assert.Equal(HttpStatusCode.Created, productoResponse.StatusCode);
        var producto = await productoResponse.Content.ReadFromJsonAsync<ProductoDto>(OpcionesJson);
        Assert.NotNull(producto);
        Assert.Equal("Acero", Assert.Single(producto.Materiales).Nombre);

        using var ordenResponse = await client.PostAsJsonAsync(
            "/api/manufactura/ordenes-produccion",
            new
            {
                numero = "OP-API-1",
                productoId = producto.Id,
                cantidad = 3,
                fechaInicio = new DateOnly(2026, 11, 26)
            });
        Assert.Equal(HttpStatusCode.Created, ordenResponse.StatusCode);
        var orden = await ordenResponse.Content.ReadFromJsonAsync<OrdenProduccionDto>(OpcionesJson);
        Assert.NotNull(orden);
        Assert.Equal(EstadoOrdenProduccion.Planificada, orden.Estado);

        using var disponibilidadResponse = await client.GetAsync(
            $"/api/manufactura/ordenes-produccion/{orden.Id}/disponibilidad");
        disponibilidadResponse.EnsureSuccessStatusCode();
        var disponibilidad = await disponibilidadResponse.Content
            .ReadFromJsonAsync<DisponibilidadOrdenDto>(OpcionesJson);
        Assert.NotNull(disponibilidad);
        Assert.False(disponibilidad.Disponible);
        Assert.Equal(6m, Assert.Single(disponibilidad.Materiales).CantidadRequerida);
        Assert.Equal(1m, disponibilidad.Materiales[0].Faltante);

        using var stockResponse = await client.PutAsJsonAsync(
            $"/api/manufactura/materiales/{material.Id}/stock",
            new { stockDisponible = 8m });
        stockResponse.EnsureSuccessStatusCode();

        using var estadoResponse = await client.PutAsJsonAsync(
            $"/api/manufactura/ordenes-produccion/{orden.Id}/estado",
            new { estado = "EnProceso" });
        estadoResponse.EnsureSuccessStatusCode();
        var actualizada = await estadoResponse.Content.ReadFromJsonAsync<OrdenProduccionDto>(OpcionesJson);
        Assert.NotNull(actualizada);
        Assert.Equal(EstadoOrdenProduccion.EnProceso, actualizada.Estado);

        using var listadoResponse = await client.GetAsync("/api/manufactura/ordenes-produccion");
        listadoResponse.EnsureSuccessStatusCode();
        var ordenes = await listadoResponse.Content
            .ReadFromJsonAsync<IReadOnlyList<OrdenProduccionDto>>(OpcionesJson);
        Assert.Contains(ordenes!, item => item.Id == orden.Id);
    }

    [Fact]
    public async Task Manufactura_RechazaStockNegativoYReferenciasInexistentes()
    {
        using var factory = CrearAplicacion();
        using var client = factory.CreateClient();

        using var materialInvalido = await client.PostAsJsonAsync("/api/manufactura/materiales", new
        {
            codigo = "MAT-API-2",
            nombre = "Acero",
            unidadMedida = "kg",
            stockDisponible = -1m
        });
        Assert.Equal(HttpStatusCode.BadRequest, materialInvalido.StatusCode);

        using var productoInvalido = await client.PostAsJsonAsync("/api/manufactura/productos", new
        {
            codigo = "PROD-API-2",
            nombre = "Producto",
            descripcion = "",
            materiales = new[] { new { materialId = Guid.NewGuid(), cantidad = 1m } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, productoInvalido.StatusCode);
    }

    private static WebApplicationFactory<Program> CrearAplicacion() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureIntegrationTestAuthentication();
            builder.UseEnvironment("Testing");
            builder.UseSetting(
                "ConnectionStrings:LogisticaDb",
                "Host=localhost;Database=test;Username=test;Password=test");
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:LogisticaDb"] =
                        "Host=localhost;Database=test;Username=test;Password=test"
                }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IManufacturaRepositorio>();
                services.AddSingleton<IManufacturaRepositorio, RepositorioManufacturaEnMemoria>();
            });
        });

    private sealed class RepositorioManufacturaEnMemoria : IManufacturaRepositorio
    {
        private readonly Dictionary<Guid, Material> _materiales = [];
        private readonly Dictionary<Guid, Producto> _productos = [];
        private readonly Dictionary<Guid, OrdenProduccion> _ordenes = [];

        public Task AgregarAsync(Material material, CancellationToken cancellationToken)
        {
            _materiales.Add(material.Id, material);
            return Task.CompletedTask;
        }

        public Task AgregarAsync(Producto producto, CancellationToken cancellationToken)
        {
            _productos.Add(producto.Id, producto);
            return Task.CompletedTask;
        }

        public Task AgregarAsync(OrdenProduccion orden, CancellationToken cancellationToken)
        {
            _ordenes.Add(orden.Id, orden);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Material>> ListarMaterialesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Material>>(_materiales.Values.ToArray());

        public Task<Material?> ObtenerMaterialAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(_materiales.GetValueOrDefault(id));

        public Task<IReadOnlyList<Material>> ObtenerMaterialesAsync(
            IReadOnlyCollection<Guid> ids,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Material>>(
                ids.Where(_materiales.ContainsKey).Select(id => _materiales[id]).ToArray());

        public Task<IReadOnlyList<Producto>> ListarProductosAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Producto>>(_productos.Values.ToArray());

        public Task<Producto?> ObtenerProductoAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(_productos.GetValueOrDefault(id));

        public Task<IReadOnlyList<OrdenProduccion>> ListarOrdenesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<OrdenProduccion>>(_ordenes.Values.ToArray());

        public Task<OrdenProduccion?> ObtenerOrdenAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(_ordenes.GetValueOrDefault(id));

        public Task GuardarCambiosAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
