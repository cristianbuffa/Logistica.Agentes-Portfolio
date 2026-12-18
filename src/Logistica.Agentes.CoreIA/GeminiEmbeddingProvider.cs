using Google.GenAI;
using Google.GenAI.Types;
using Logistica.Agentes.Rag;
using Logistica.Agentes.IA.Configuracion;
using System.Net;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace Logistica.Agentes.IA;

public sealed class GeminiEmbeddingProvider(
    IOptions<ConfiguracionAgentRuntime> configuracionRuntime,
    ConfiguracionRag configuracionRag,
    ILogger<GeminiEmbeddingProvider> logger) : IProveedorEmbeddingsRag, IAsyncDisposable
{
    private Client? cliente;

    public async Task<float[]> GenerarAsync(
        string contenido,
        PropositoEmbeddingRag proposito,
        string? titulo,
        CancellationToken cancellationToken)
    {
        var apiKey = configuracionRuntime.Value.GeminiApiKey;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new AgentRuntimeNoConfiguradoException(
                "Configure AgenteLogistico:GeminiApiKey para generar embeddings.");
        }

        var texto = proposito switch
        {
            PropositoEmbeddingRag.Documento =>
                $"title: {titulo ?? "Documento"} | text: {contenido}",
            PropositoEmbeddingRag.Consulta =>
                $"task: search result | query: {contenido}",
            _ => throw new ArgumentOutOfRangeException(nameof(proposito), proposito, null)
        };

        cliente ??= new Client(
            apiKey: apiKey,
            httpOptions: new HttpOptions
            {
                RetryOptions = new HttpRetryOptions { Attempts = 1 }
            });

        EmbedContentResponse respuesta;
        try
        {
            respuesta = await cliente.Models.EmbedContentAsync(
                model: configuracionRag.ModeloEmbeddings,
                contents: texto,
                config: new EmbedContentConfig
                {
                    OutputDimensionality = configuracionRag.DimensionesEmbeddings
                },
                cancellationToken: cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (ApiException exception)
        {
            var isTransient = IsTransientStatusCode(exception.StatusCode);
            logger.LogError(
                "Gemini embedding request failed with HTTP status {StatusCode}.",
                exception.StatusCode);
            throw CrearExcepcionProveedor(exception.StatusCode, isTransient, exception);
        }
        catch (HttpRequestException exception)
        {
            var statusCode = (int?)exception.StatusCode;
            logger.LogError(
                "Gemini embedding request failed due to a transport error with HTTP status {StatusCode}.",
                statusCode);
            throw CrearExcepcionProveedor(statusCode, isTransient: true, exception);
        }

        var valores = respuesta.Embeddings?.FirstOrDefault()?.Values;
        if (valores is null || valores.Count == 0)
        {
            throw new GeminiProviderException(
                "Gemini devolvió una respuesta de embedding vacía.",
                null,
                false,
                new InvalidOperationException("La respuesta no contiene valores de embedding."));
        }

        return valores.Select(valor => (float)valor).ToArray();
    }

    private GeminiProviderException CrearExcepcionProveedor(
        int? statusCode,
        bool isTransient,
        Exception innerException)
    {
        var message = statusCode switch
        {
            401 or 403 =>
                "Gemini rechazó la autenticación para generar embeddings. Verifique la clave y los permisos configurados.",
            404 =>
                $"Gemini no reconoce o no permite acceder al modelo de embeddings '{configuracionRag.ModeloEmbeddings}'.",
            400 =>
                $"Gemini rechazó la solicitud de embeddings para el modelo '{configuracionRag.ModeloEmbeddings}'.",
            (int)HttpStatusCode.TooManyRequests =>
                "Gemini alcanzó un límite de uso al generar embeddings.",
            >= 500 and <= 599 =>
                "Gemini está temporalmente indisponible para generar embeddings.",
            null =>
                "No se pudo conectar con Gemini para generar embeddings.",
            _ => $"Gemini respondió con HTTP {statusCode} al generar embeddings."
        };

        return new GeminiProviderException(message, statusCode, isTransient, innerException);
    }

    private static bool IsTransientStatusCode(int statusCode) =>
        statusCode == (int)HttpStatusCode.RequestTimeout ||
        statusCode == (int)HttpStatusCode.TooManyRequests ||
        statusCode is >= 500 and <= 599;

    public async ValueTask DisposeAsync()
    {
        if (cliente is not null)
        {
            await cliente.DisposeAsync();
        }
    }
}
