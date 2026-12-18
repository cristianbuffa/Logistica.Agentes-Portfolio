using System.Net;
using System.Net.Http.Json;
using Logistica.Agentes.Api.Endpoints;
using Logistica.Agentes.IA;
using Logistica.Agentes.Rag;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Logistica.Agentes.IntegrationTests;

public sealed class AgenteEndpointsTests
{
    [Fact]
    public async Task Agentes_ListaLosAgentesConversacionalesDisponibles()
    {
        using var factory = CrearAplicacion();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/agentes");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var agentes = await response.Content.ReadFromJsonAsync<AgenteDisponible[]>();
        Assert.NotNull(agentes);
        Assert.Equal(
            [
                new AgenteDisponible("logistica", "Agente Logístico"),
                new AgenteDisponible("manufactura", "Agente de Manufactura")
            ],
            agentes);
    }

    [Fact]
    public async Task Conversacion_CreaSesionSeleccionaAgenteYPersisteHistorial()
    {
        var agenteLogistico = new AgenteDePrueba();
        var agenteManufactura = new AgenteManufacturaDePrueba();
        using var factory = CrearAplicacion(
            agenteLogistico,
            agenteManufactura: agenteManufactura);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/conversaciones",
            new { agenteId = "manufactura" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var conversacion = await response.Content.ReadFromJsonAsync<ConversacionCreada>();
        Assert.NotNull(conversacion);
        Assert.Equal("manufactura", conversacion.AgenteId);
        Assert.Equal("Agente de Manufactura", conversacion.Agente);

        using var primerMensaje = await client.PostAsJsonAsync(
            $"/api/conversaciones/{conversacion.Id}/mensajes",
            new { mensaje = "Dime el estado de la orden." });
        using var segundoMensaje = await client.PostAsJsonAsync(
            $"/api/conversaciones/{conversacion.Id}/mensajes",
            new { mensaje = "¿Y cuál es su estado?" });

        Assert.Equal(HttpStatusCode.OK, primerMensaje.StatusCode);
        Assert.Equal(HttpStatusCode.OK, segundoMensaje.StatusCode);
        Assert.Equal("Respuesta de manufactura de prueba",
            (await segundoMensaje.Content.ReadFromJsonAsync<RespuestaChatAgente>())?.Respuesta);
        Assert.Null(agenteLogistico.MensajeRecibido);
        Assert.Equal("¿Y cuál es su estado?", agenteManufactura.MensajeRecibido);
        Assert.Equal(
            [
                new AgentRuntimeMessage(AgentRuntimeRole.User, "Dime el estado de la orden."),
                new AgentRuntimeMessage(AgentRuntimeRole.Assistant, "Respuesta de manufactura de prueba")
            ],
            agenteManufactura.HistorialRecibido);
    }

    [Fact]
    public async Task Conversacion_RechazaAgenteNoDisponibleYMensajeSinSesion()
    {
        using var factory = CrearAplicacion(
            new AgenteDePrueba(),
            agenteManufactura: new AgenteManufacturaDePrueba());
        using var client = factory.CreateClient();

        using var agenteInvalido = await client.PostAsJsonAsync(
            "/api/conversaciones",
            new { agenteId = "desconocido" });
        using var sesionInexistente = await client.PostAsJsonAsync(
            $"/api/conversaciones/{Guid.NewGuid()}/mensajes",
            new { mensaje = "Consulta" });

        Assert.Equal(HttpStatusCode.BadRequest, agenteInvalido.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, sesionInexistente.StatusCode);
    }

    [Fact]
    public async Task Chat_DevuelveRespuestaDelAgente()
    {
        var agente = new AgenteDePrueba();
        using var factory = CrearAplicacion(agente);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/agente/chat",
            new { mensaje = "¿Qué pedidos están demorados?" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var resultado = await response.Content.ReadFromJsonAsync<RespuestaChatAgente>();
        Assert.Equal("Respuesta de prueba", resultado?.Respuesta);
        Assert.Equal("¿Qué pedidos están demorados?", agente.MensajeRecibido);
    }

    [Fact]
    public async Task ChatLogistica_DevuelveRespuestaDelAgente()
    {
        var agente = new AgenteDePrueba();
        using var factory = CrearAplicacion(agente);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/agentes/logistica/chat",
            new { mensaje = "¿Qué pedidos están demorados?" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var resultado = await response.Content.ReadFromJsonAsync<RespuestaChatAgente>();
        Assert.Equal("Respuesta de prueba", resultado?.Respuesta);
        Assert.Equal("¿Qué pedidos están demorados?", agente.MensajeRecibido);
    }

    [Fact]
    public async Task ChatManufactura_DevuelveRespuestaDelAgenteDeManufactura()
    {
        var agente = new AgenteManufacturaDePrueba();
        using var factory = CrearAplicacion(agenteManufactura: agente);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/agentes/manufactura/chat",
            new { mensaje = "¿Qué órdenes están pendientes?" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var resultado = await response.Content.ReadFromJsonAsync<RespuestaChatAgente>();
        Assert.Equal("Respuesta de manufactura de prueba", resultado?.Respuesta);
        Assert.Equal("¿Qué órdenes están pendientes?", agente.MensajeRecibido);
    }

    [Fact]
    public async Task RagBusqueda_SinDocumentosDevuelveListaVacia()
    {
        using var factory = CrearAplicacion();
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/rag/buscar",
            new { consulta = "¿Cómo se usa el sistema?" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await response.Content.ReadFromJsonAsync<ResultadoBusquedaRag[]>()
            ?? []);
    }

    [Fact]
    public async Task Chat_AzureOpenAiSinConfiguracionDevuelve503()
    {
        using var factory = CrearAplicacion(proveedor: "AzureOpenAI");
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/agente/chat",
            new { mensaje = "Consulta logística" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("EndpointAzureOpenAi", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Chat_OllamaSinConfiguracionDevuelve503()
    {
        using var factory = CrearAplicacion(proveedor: "Ollama");
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/agente/chat",
            new { mensaje = "Consulta logística" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("EndpointOllama", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Chat_GeminiSinClaveDevuelve503()
    {
        using var factory = CrearAplicacion(proveedor: "Gemini");
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/agente/chat",
            new { mensaje = "Consulta logística" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("GeminiApiKey", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Chat_GeminiConModeloInvalidoDevuelve503()
    {
        using var factory = CrearAplicacion(proveedor: "Gemini", modeloGemini: "modelo invalido");
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/agente/chat",
            new { mensaje = "Consulta logística" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("ModeloGemini", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Chat_ProveedorDesconocidoDevuelve503()
    {
        using var factory = CrearAplicacion(proveedor: "ProveedorInvalido");
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/agente/chat",
            new { mensaje = "Consulta logística" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Chat_RechazaMensajeVacioOExcesivo()
    {
        using var factory = CrearAplicacion(new AgenteDePrueba());
        using var client = factory.CreateClient();

        using var vacio = await client.PostAsJsonAsync(
            "/api/agente/chat",
            new { mensaje = " " });
        using var excesivo = await client.PostAsJsonAsync(
            "/api/agente/chat",
            new { mensaje = new string('x', 2001) });

        Assert.Equal(HttpStatusCode.BadRequest, vacio.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, excesivo.StatusCode);
    }

    [Fact]
    public async Task ChatRutasEspecificas_RechazanMensajeVacio()
    {
        using var factory = CrearAplicacion(
            new AgenteDePrueba(),
            agenteManufactura: new AgenteManufacturaDePrueba());
        using var client = factory.CreateClient();

        using var logistica = await client.PostAsJsonAsync(
            "/api/agentes/logistica/chat",
            new { mensaje = " " });
        using var manufactura = await client.PostAsJsonAsync(
            "/api/agentes/manufactura/chat",
            new { mensaje = " " });

        Assert.Equal(HttpStatusCode.BadRequest, logistica.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, manufactura.StatusCode);
    }

    private static WebApplicationFactory<Program> CrearAplicacion(
        IAgenteLogistico? agente = null,
        string? proveedor = null,
        string? modeloGemini = null,
        IAgenteManufactura? agenteManufactura = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureIntegrationTestAuthentication();
            builder.UseEnvironment("Testing");
            builder.UseSetting("AgenteLogistico:EndpointMcp", "http://localhost:5082/mcp");
            if (proveedor is not null)
            {
                builder.UseSetting("AgenteLogistico:Proveedor", proveedor);
            }
            if (string.Equals(proveedor, "Gemini", StringComparison.OrdinalIgnoreCase))
            {
                builder.UseSetting(
                    "AgenteLogistico:GeminiApiKey",
                    modeloGemini is null ? string.Empty : "synthetic-test-key");
            }
            if (modeloGemini is not null)
            {
                builder.UseSetting("AgenteLogistico:ModeloGemini", modeloGemini);
            }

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
                services.RemoveAll<IBuscadorRag>();
                services.AddSingleton<IBuscadorRag, BuscadorRagDePrueba>();
            });

            if (agente is not null)
            {
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IAgenteLogistico>();
                    services.AddSingleton<IAgenteLogistico>(agente);
                });
            }

            if (agenteManufactura is not null)
            {
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IAgenteManufactura>();
                    services.AddSingleton<IAgenteManufactura>(agenteManufactura);
                });
            }
        });

    private sealed class BuscadorRagDePrueba : IBuscadorRag
    {
        public Task<IReadOnlyList<ResultadoBusquedaRag>> BuscarAsync(
            string consulta,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ResultadoBusquedaRag>>([]);
    }

    private sealed class AgenteManufacturaDePrueba : IAgenteManufactura
    {
        public string? MensajeRecibido { get; private set; }

        public IReadOnlyList<AgentRuntimeMessage>? HistorialRecibido { get; private set; }

        public Task<string> ResponderAsync(
            string mensaje,
            CancellationToken cancellationToken) =>
            ResponderAsync(mensaje, [], cancellationToken);

        public Task<string> ResponderAsync(
            string mensaje,
            IReadOnlyList<AgentRuntimeMessage> historial,
            CancellationToken cancellationToken)
        {
            MensajeRecibido = mensaje;
            HistorialRecibido = historial;
            return Task.FromResult("Respuesta de manufactura de prueba");
        }
    }

    private sealed class AgenteDePrueba : IAgenteLogistico
    {
        public string? MensajeRecibido { get; private set; }

        public Task<string> ResponderAsync(
            string mensaje,
            CancellationToken cancellationToken) =>
            ResponderAsync(mensaje, [], cancellationToken);

        public Task<string> ResponderAsync(
            string mensaje,
            IReadOnlyList<AgentRuntimeMessage> historial,
            CancellationToken cancellationToken)
        {
            MensajeRecibido = mensaje;
            return Task.FromResult("Respuesta de prueba");
        }
    }
}
