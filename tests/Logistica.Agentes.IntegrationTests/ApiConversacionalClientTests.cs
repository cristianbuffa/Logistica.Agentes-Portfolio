extern alias BlazorClient;

using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using ApiConversacionalClient =
    BlazorClient::Logistica.Agentes.Blazor.Services.ApiConversacionalClient;

namespace Logistica.Agentes.IntegrationTests;

public sealed class ApiConversacionalClientTests
{
    [Fact]
    public async Task Cliente_ListaAgentesCreaConversacionYEnviaMensajes()
    {
        var conversacionId = Guid.NewGuid();
        var solicitudes = new List<(HttpMethod Metodo, string Ruta, string? Contenido)>();
        using var clienteHttp = new HttpClient(new Handler(async (request, cancellationToken) =>
        {
            var contenido = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            solicitudes.Add((request.Method, request.RequestUri!.PathAndQuery, contenido));

            var ruta = request.RequestUri.PathAndQuery;
            if (ruta == "/api/auth/token")
            {
                Assert.Null(request.Headers.Authorization);
                return JsonResponse(JsonSerializer.Serialize(new
                {
                    accessToken = "test-access-token",
                    tokenType = "Bearer",
                    expiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(15)
                }));
            }

            Assert.Equal("test-access-token", request.Headers.Authorization?.Parameter);
            if (ruta == "/api/agentes")
            {
                return JsonResponse(
                    """[{"id":"logistica","nombre":"Agente Logístico"},{"id":"manufactura","nombre":"Agente de Manufactura"}]""");
            }

            if (ruta == "/api/conversaciones")
            {
                return JsonResponse(
                    $$"""{"id":"{{conversacionId}}","agenteId":"manufactura","agente":"Agente de Manufactura"}""",
                    HttpStatusCode.Created);
            }

            if (ruta == $"/api/conversaciones/{conversacionId}/mensajes")
            {
                return JsonResponse("""{"respuesta":"La orden está Planificada."}""");
            }

            throw new InvalidOperationException($"Ruta inesperada: {ruta}");
        }))
        {
            BaseAddress = new Uri("http://api.test")
        };
        var api = new ApiConversacionalClient(clienteHttp, CrearConfiguracion());

        var agentes = await api.ListarAgentesAsync();
        var conversacion = await api.CrearConversacionAsync("manufactura");
        var respuesta = await api.EnviarMensajeAsync(conversacion.Id, "¿Cuál es su estado?");

        Assert.Equal(2, agentes.Count);
        Assert.Equal("manufactura", conversacion.AgenteId);
        Assert.Equal("La orden está Planificada.", respuesta.Respuesta);
        Assert.Equal(
            new[]
            {
                (HttpMethod.Post, "/api/auth/token"),
                (HttpMethod.Get, "/api/agentes"),
                (HttpMethod.Post, "/api/conversaciones"),
                (HttpMethod.Post, $"/api/conversaciones/{conversacionId}/mensajes")
            },
            solicitudes.Select(solicitud => (solicitud.Metodo, solicitud.Ruta)));
        Assert.Equal("""{"username":"test-user","password":"test-password"}""", solicitudes[0].Contenido);
        Assert.Null(solicitudes[1].Contenido);
        Assert.Equal("""{"agenteId":"manufactura"}""", solicitudes[2].Contenido);

        using var mensajeJson = JsonDocument.Parse(
            Assert.IsType<string>(solicitudes[3].Contenido));
        var raizMensaje = mensajeJson.RootElement;
        Assert.Equal(JsonValueKind.Object, raizMensaje.ValueKind);
        var propiedadMensaje = Assert.Single(raizMensaje.EnumerateObject());
        Assert.Equal("mensaje", propiedadMensaje.Name);
        Assert.Equal(JsonValueKind.String, propiedadMensaje.Value.ValueKind);
        Assert.Equal(
            "¿Cuál es su estado?",
            propiedadMensaje.Value.GetString());
    }

    [Fact]
    public async Task Cliente_PropagaErroresDeDisponibilidadDeLaApi()
    {
        using var clienteHttp = new HttpClient(new Handler((request, _) =>
            Task.FromResult(request.RequestUri!.AbsolutePath == "/api/auth/token"
                ? JsonResponse(JsonSerializer.Serialize(new
                {
                    accessToken = "test-access-token",
                    tokenType = "Bearer",
                    expiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(15)
                }))
                : JsonResponse(
                    """{"title":"Servicio no disponible","detail":"Gemini no está configurado."}""",
                    HttpStatusCode.ServiceUnavailable))))
        {
            BaseAddress = new Uri("http://api.test")
        };
        var api = new ApiConversacionalClient(clienteHttp, CrearConfiguracion());

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => api.ListarAgentesAsync());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
        Assert.Contains("Gemini no está configurado.", exception.Message);
    }

    [Fact]
    public async Task Cliente_RequiereCredencialesParaSolicitarToken()
    {
        var solicitudes = 0;
        using var clienteHttp = new HttpClient(new Handler((_, _) =>
        {
            solicitudes++;
            return Task.FromResult(JsonResponse("{}"));
        }))
        {
            BaseAddress = new Uri("http://api.test")
        };
        var configuracion = new ConfigurationBuilder().Build();
        var api = new ApiConversacionalClient(clienteHttp, configuracion);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => api.ListarAgentesAsync());

        Assert.Contains("Api:Username y Api:Password", exception.Message);
        Assert.Equal(0, solicitudes);
    }

    private static IConfiguration CrearConfiguracion() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Api:Username"] = "test-user",
                ["Api:Password"] = "test-password"
            })
            .Build();

    private static HttpResponseMessage JsonResponse(
        string json,
        HttpStatusCode statusCode = HttpStatusCode.OK) =>
        new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class Handler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }
}
