using System.Net;
using System.Text;
using Google.GenAI;
using Google.GenAI.Types;
using Logistica.Agentes.IA;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.SemanticKernel.ChatCompletion;
using ModelContextProtocol.Client;

namespace Logistica.Agentes.IntegrationTests;

public sealed class GeminiChatCompletionServiceTests
{
    [Fact]
    public async Task Solicitud_ReintentaErrorTemporalYDevuelveRespuesta()
    {
        var intentos = 0;
        using var handler = new RespuestasHttpHandler(_ =>
        {
            intentos++;
            return Task.FromResult(intentos == 1
                ? CrearRespuesta(HttpStatusCode.ServiceUnavailable, "{\"error\":{\"message\":\"busy\"}}")
                : CrearRespuesta(HttpStatusCode.OK, RespuestaTexto));
        });
        await using var client = CrearCliente(handler);
        var servicio = CrearServicio(client);
        var historial = CrearHistorial();

        var respuestas = await servicio.GetChatMessageContentsAsync(historial);

        Assert.Equal(2, intentos);
        Assert.Equal("respuesta simulada", Assert.Single(respuestas).Content);
    }

    [Fact]
    public async Task Solicitud_NoReintentaErrorDeAutenticacion()
    {
        var intentos = 0;
        using var handler = new RespuestasHttpHandler(_ =>
        {
            intentos++;
            return Task.FromResult(CrearRespuesta(
                HttpStatusCode.Unauthorized,
                "{\"error\":{\"message\":\"unauthorized\"}}"));
        });
        await using var client = CrearCliente(handler);
        var servicio = CrearServicio(client);

        var exception = await Assert.ThrowsAsync<GeminiProviderException>(
            () => servicio.GetChatMessageContentsAsync(CrearHistorial()));

        Assert.Equal(1, intentos);
        Assert.Equal((int)HttpStatusCode.Unauthorized, exception.StatusCode);
        Assert.False(exception.IsTransient);
        Assert.Contains("autenticación", exception.Message);
    }

    [Fact]
    public async Task Solicitud_CanceladaDuranteLaEsperaDeReintentoNoVuelveAIntentar()
    {
        var intentos = 0;
        using var handler = new RespuestasHttpHandler(_ =>
        {
            intentos++;
            return Task.FromResult(CrearRespuesta(
                HttpStatusCode.ServiceUnavailable,
                "{\"error\":{\"message\":\"busy\"}}"));
        });
        await using var client = CrearCliente(handler);
        var servicio = CrearServicio(client);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => servicio.GetChatMessageContentsAsync(CrearHistorial(), cancellationToken: cancellation.Token));

        Assert.Equal(1, intentos);
    }

    private static GeminiChatCompletionService CrearServicio(Client client) =>
        new(client, "gemini-3.8-flash", Array.Empty<McpClientTool>(),
            NullLogger<GeminiChatCompletionService>.Instance);

    private static Client CrearCliente(HttpMessageHandler handler) =>
        new(
            apiKey: "test-key-not-valid",
            httpOptions: new HttpOptions
            {
                RetryOptions = new HttpRetryOptions { Attempts = 1 }
            },
            clientOptions: new ClientOptions
            {
                HttpClientFactory = () => new HttpClient(handler)
            });

    private static ChatHistory CrearHistorial()
    {
        var historial = new ChatHistory();
        historial.AddUserMessage("consulta de prueba");
        return historial;
    }

    private static HttpResponseMessage CrearRespuesta(HttpStatusCode statusCode, string body) =>
        new(statusCode)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

    private const string RespuestaTexto =
        "{\"candidates\":[{\"content\":{\"role\":\"model\",\"parts\":[{\"text\":\"respuesta simulada\"}]}}]}";

    private sealed class RespuestasHttpHandler(
        Func<CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => responder(cancellationToken);
    }
}
