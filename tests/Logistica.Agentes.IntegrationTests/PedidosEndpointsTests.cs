using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Logistica.Agentes.Aplicacion.Pedidos;
using Logistica.Agentes.Dominio.Pedidos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Logistica.Agentes.IntegrationTests;

public sealed class PedidosEndpointsTests
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task Swagger_PublicaLasOperacionesDePedidosYEntregas()
    {
        using var factory = CrearAplicacion();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();
        using var documento = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var rutas = documento.RootElement.GetProperty("paths");

        Assert.True(rutas.TryGetProperty("/api/pedidos", out var pedidos));
        Assert.True(pedidos.TryGetProperty("get", out _));
        Assert.True(pedidos.TryGetProperty("post", out _));
        Assert.True(rutas.TryGetProperty("/api/pedidos/{id}", out _));
        Assert.True(rutas.TryGetProperty("/api/pedidos/{id}/entrega/estado", out _));
        Assert.True(rutas.TryGetProperty("/api/pedidos/{id}/entrega/registrar", out _));
        Assert.True(rutas.TryGetProperty("/api/entregas/demoradas", out var demoradas));
        Assert.True(demoradas.TryGetProperty("get", out _));
        Assert.True(rutas.TryGetProperty("/api/agente/chat", out var agente));
        Assert.True(agente.TryGetProperty("post", out _));
    }

    [Fact]
    public async Task Pedido_PuedeRecorrerElFlujoDeEntregaYConservarSuHistorial()
    {
        using var factory = CrearAplicacion();
        using var client = factory.CreateClient();
        var ahora = DateTimeOffset.UtcNow;

        using var crearResponse = await client.PostAsJsonAsync("/api/pedidos", new
        {
            numero = "PED-100",
            destinatario = "Cliente",
            direccionDestino = "Calle 123",
            fechaCreacion = ahora.AddDays(-1),
            fechaEstimadaEntrega = ahora.AddDays(1)
        });

        Assert.Equal(HttpStatusCode.Created, crearResponse.StatusCode);
        var creado = await crearResponse.Content.ReadFromJsonAsync<PedidoDto>(OpcionesJson);
        Assert.NotNull(creado);
        Assert.Equal("Pendiente", creado.Entrega.Estado.ToString());

        using var listaResponse = await client.GetAsync("/api/pedidos");
        listaResponse.EnsureSuccessStatusCode();
        var pedidos = await listaResponse.Content.ReadFromJsonAsync<IReadOnlyList<PedidoDto>>(OpcionesJson);
        Assert.NotNull(pedidos);
        Assert.Contains(pedidos, pedido => pedido.Id == creado.Id);

        using var inexistenteResponse = await client.GetAsync($"/api/pedidos/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, inexistenteResponse.StatusCode);

        using var asignarResponse = await client.PostAsJsonAsync(
            $"/api/pedidos/{creado.Id}/entrega/estado",
            new { estado = "Asignada" });
        asignarResponse.EnsureSuccessStatusCode();

        using var transitoResponse = await client.PostAsJsonAsync(
            $"/api/pedidos/{creado.Id}/entrega/estado",
            new { estado = "EnTransito" });
        transitoResponse.EnsureSuccessStatusCode();

        using var registrarResponse = await client.PostAsJsonAsync(
            $"/api/pedidos/{creado.Id}/entrega/registrar",
            new { fechaEntregaReal = DateTimeOffset.UtcNow });
        registrarResponse.EnsureSuccessStatusCode();
        var actualizado = await registrarResponse.Content.ReadFromJsonAsync<PedidoDto>(OpcionesJson);

        Assert.NotNull(actualizado);
        Assert.Equal("Entregada", actualizado.Entrega.Estado.ToString());
        Assert.NotNull(actualizado.Entrega.FechaEntregaReal);
        Assert.Equal(3, actualizado.Entrega.Historial.Count);

        using var consultaResponse = await client.GetAsync($"/api/pedidos/{creado.Id}");
        consultaResponse.EnsureSuccessStatusCode();
        var consultado = await consultaResponse.Content.ReadFromJsonAsync<PedidoDto>(OpcionesJson);
        Assert.NotNull(consultado);
        Assert.Equal("Entregada", consultado.Entrega.Estado.ToString());
        Assert.Equal(3, consultado.Entrega.Historial.Count);
    }

    [Fact]
    public async Task CambiarAEntregadaSinFechaReal_DevuelveProblemaDeDominio()
    {
        using var factory = CrearAplicacion();
        using var client = factory.CreateClient();
        var ahora = DateTimeOffset.UtcNow;
        using var crearResponse = await client.PostAsJsonAsync("/api/pedidos", new
        {
            numero = "PED-101",
            destinatario = "Cliente",
            direccionDestino = "Calle 456",
            fechaCreacion = ahora.AddDays(-1),
            fechaEstimadaEntrega = ahora.AddDays(1)
        });
        var creado = await crearResponse.Content.ReadFromJsonAsync<PedidoDto>(OpcionesJson);
        Assert.NotNull(creado);

        using var response = await client.PostAsJsonAsync(
            $"/api/pedidos/{creado.Id}/entrega/estado",
            new { estado = "Entregada" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problema = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Solicitud inválida", problema.GetProperty("title").GetString());
    }

    [Fact]
    public async Task ListarEntregasDemoradas_ExigeReferenciaYExcluyeCanceladasYEntregadas()
    {
        using var factory = CrearAplicacion();
        using var client = factory.CreateClient();
        var referencia = DateTimeOffset.UtcNow;

        var pendiente = await CrearPedido(client, "PED-DEM-1", referencia.AddDays(-2));
        var cancelado = await CrearPedido(client, "PED-DEM-2", referencia.AddDays(-2));
        using var cancelarResponse = await client.PostAsJsonAsync(
            $"/api/pedidos/{cancelado.Id}/entrega/estado",
            new { estado = "Cancelada" });
        cancelarResponse.EnsureSuccessStatusCode();

        var entregado = await CrearPedido(client, "PED-DEM-3", referencia.AddDays(-2));
        using var asignarResponse = await client.PostAsJsonAsync(
            $"/api/pedidos/{entregado.Id}/entrega/estado",
            new { estado = "Asignada" });
        asignarResponse.EnsureSuccessStatusCode();
        using var transitoResponse = await client.PostAsJsonAsync(
            $"/api/pedidos/{entregado.Id}/entrega/estado",
            new { estado = "EnTransito" });
        transitoResponse.EnsureSuccessStatusCode();
        using var entregarResponse = await client.PostAsJsonAsync(
            $"/api/pedidos/{entregado.Id}/entrega/registrar",
            new { fechaEntregaReal = referencia.AddMinutes(-1) });
        entregarResponse.EnsureSuccessStatusCode();

        using var sinReferencia = await client.GetAsync("/api/entregas/demoradas");
        Assert.Equal(HttpStatusCode.BadRequest, sinReferencia.StatusCode);

        var query = Uri.EscapeDataString(referencia.ToString("O"));
        using var response = await client.GetAsync($"/api/entregas/demoradas?fechaReferencia={query}");
        response.EnsureSuccessStatusCode();
        var demoradas = await response.Content.ReadFromJsonAsync<IReadOnlyList<EntregaDemoradaDto>>(
            OpcionesJson);

        var demorada = Assert.Single(demoradas!);
        Assert.Equal(pendiente.Id, demorada.PedidoId);
        Assert.Equal("Pendiente", demorada.Estado.ToString());
    }

    private static async Task<PedidoDto> CrearPedido(
        HttpClient client,
        string numero,
        DateTimeOffset fechaEstimada)
    {
        using var response = await client.PostAsJsonAsync("/api/pedidos", new
        {
            numero,
            destinatario = "Cliente",
            direccionDestino = "Calle 123",
            fechaCreacion = fechaEstimada.AddDays(-1),
            fechaEstimadaEntrega = fechaEstimada
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PedidoDto>(OpcionesJson))!;
    }

    private static WebApplicationFactory<Program> CrearAplicacion() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureIntegrationTestAuthentication();
            builder.UseEnvironment("Development");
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
                services.RemoveAll<IPedidosRepositorio>();
                services.AddSingleton<IPedidosRepositorio, RepositorioPedidosEnMemoria>();
            });
        });

    private sealed class RepositorioPedidosEnMemoria : IPedidosRepositorio
    {
        private readonly List<Pedido> _pedidos = [];

        public Task AgregarAsync(Pedido pedido, CancellationToken cancellationToken)
        {
            _pedidos.Add(pedido);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Pedido>> ListarAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Pedido>>(_pedidos.OrderBy(pedido => pedido.Numero).ToArray());

        public Task<IReadOnlyList<Pedido>> ListarCandidatosDemoradosAsync(
            DateTimeOffset fechaReferencia,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Pedido>>(_pedidos
                .Where(pedido => pedido.Entrega.FechaEstimadaEntrega <= fechaReferencia)
                .ToArray());

        public Task<Pedido?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(_pedidos.SingleOrDefault(pedido => pedido.Id == id));

        public Task GuardarCambiosAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}