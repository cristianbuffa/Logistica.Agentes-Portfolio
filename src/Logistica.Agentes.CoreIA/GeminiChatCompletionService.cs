using System.Diagnostics;
using System.Net;
using System.Text.Json.Nodes;
using Google.GenAI;
using Google.GenAI.Types;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using ModelContextProtocol.Client;
using GeminiContent = Google.GenAI.Types.Content;
using GeminiFunctionCall = Google.GenAI.Types.FunctionCall;
using GeminiFunctionDeclaration = Google.GenAI.Types.FunctionDeclaration;
using GeminiFunctionResponse = Google.GenAI.Types.FunctionResponse;
using GeminiPart = Google.GenAI.Types.Part;
using GeminiTool = Google.GenAI.Types.Tool;

namespace Logistica.Agentes.IA;

internal sealed class GeminiChatCompletionService(
    Client client,
    string modelId,
    IEnumerable<McpClientTool> tools,
    ILogger<GeminiChatCompletionService> logger,
    string pluginName = "logistica") : IChatCompletionService
{
    private const int MaximoIntentos = 3;
    private const int DemoraInicialMs = 250;
    private const int JitterMaximoMs = 250;
    private const string ThoughtSignatureMetadataKey = "Google.GenAI.ThoughtSignature";

    public IReadOnlyDictionary<string, object?> Attributes { get; } =
        new Dictionary<string, object?> { ["ModelId"] = modelId };

    public async Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsAsync(
        ChatHistory chatHistory,
        PromptExecutionSettings? executionSettings = null,
        Kernel? kernel = null,
        CancellationToken cancellationToken = default)
    {
        var (systemInstruction, contents) = ConvertHistory(chatHistory, pluginName);
        var generateConfig = new GenerateContentConfig
        {
            SystemInstruction = systemInstruction is null
                ? null
                : new GeminiContent { Parts = [new GeminiPart { Text = systemInstruction }] },
            Tools =
            [
                new GeminiTool
                {
                    FunctionDeclarations = tools.Select(ConvertTool).ToList()
                }
            ]
        };
        var response = await GenerateWithRetriesAsync(contents, generateConfig, cancellationToken);

        var candidate = response.Candidates?.FirstOrDefault()
            ?? throw new InvalidOperationException("Gemini no devolvió una respuesta candidata.");
        var message = new ChatMessageContent(
            AuthorRole.Assistant,
            response.Text,
            modelId,
            response);

        foreach (var part in candidate.Content?.Parts?
                     .Where(part => part.FunctionCall is not null) ?? [])
        {
            message.Items.Add(ConvertFunctionCall(
                part.FunctionCall!,
                part.ThoughtSignature,
                pluginName));
        }

        if (message.Content is null && !message.Items.OfType<FunctionCallContent>().Any())
        {
            throw new InvalidOperationException("Gemini devolvió una respuesta sin texto ni llamadas a herramientas.");
        }

        return [message];
    }

    private async Task<GenerateContentResponse> GenerateWithRetriesAsync(
        List<GeminiContent> contents,
        GenerateContentConfig generateConfig,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= MaximoIntentos; attempt++)
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                var response = await client.Models.GenerateContentAsync(
                    modelId,
                    contents,
                    generateConfig,
                    cancellationToken);
                logger.LogInformation(
                    "Gemini request completed for model {ModelId} in {DurationMs} ms on attempt {Attempt}.",
                    modelId,
                    stopwatch.ElapsedMilliseconds,
                    attempt);
                return response;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (ApiException exception)
            {
                var isTransient = IsTransientStatusCode(exception.StatusCode);
                if (isTransient && attempt < MaximoIntentos)
                {
                    await LogAndWaitBeforeRetryAsync(
                        exception.StatusCode,
                        attempt,
                        stopwatch.ElapsedMilliseconds,
                        cancellationToken);
                    continue;
                }

                logger.LogError(
                    "Gemini request failed for model {ModelId} with HTTP status {StatusCode} after {Attempt} attempts.",
                    modelId,
                    exception.StatusCode,
                    attempt);
                throw CreateProviderException(exception.StatusCode, isTransient, exception);
            }
            catch (HttpRequestException exception)
            {
                if (attempt < MaximoIntentos)
                {
                    await LogAndWaitBeforeRetryAsync(
                        (int?)exception.StatusCode,
                        attempt,
                        stopwatch.ElapsedMilliseconds,
                        cancellationToken);
                    continue;
                }

                logger.LogError(
                    "Gemini request failed for model {ModelId} due to a transport error after {Attempt} attempts.",
                    modelId,
                    attempt);
                throw CreateProviderException((int?)exception.StatusCode, isTransient: true, exception);
            }
        }

        throw new InvalidOperationException("Gemini retry loop ended unexpectedly.");
    }

    private async Task LogAndWaitBeforeRetryAsync(
        int? statusCode,
        int attempt,
        long durationMs,
        CancellationToken cancellationToken)
    {
        var delay = CalculateRetryDelay(attempt);
        logger.LogWarning(
            "Gemini request for model {ModelId} returned status {StatusCode} after {DurationMs} ms; retry {RetryAttempt} of {MaxAttempts} in {DelayMs} ms.",
            modelId,
            statusCode,
            durationMs,
            attempt + 1,
            MaximoIntentos,
            delay.TotalMilliseconds);
        await Task.Delay(delay, cancellationToken);
    }

    private static TimeSpan CalculateRetryDelay(int attempt)
    {
        var exponentialDelay = DemoraInicialMs * Math.Pow(2, attempt - 1);
        var delayMs = Math.Min(2000, exponentialDelay + Random.Shared.Next(0, JitterMaximoMs + 1));
        return TimeSpan.FromMilliseconds(delayMs);
    }

    private static bool IsTransientStatusCode(int statusCode) =>
        statusCode == (int)HttpStatusCode.RequestTimeout ||
        statusCode == (int)HttpStatusCode.TooManyRequests ||
        statusCode is >= 500 and <= 599;

    private GeminiProviderException CreateProviderException(
        int? statusCode,
        bool isTransient,
        Exception innerException)
    {
        var message = statusCode switch
        {
            401 or 403 => "Gemini rechazó la autenticación o el acceso. Verifique la clave y los permisos configurados.",
            404 => $"Gemini no reconoce o no permite acceder al modelo '{modelId}'. Verifique su identificador y disponibilidad.",
            400 => $"Gemini rechazó la solicitud para el modelo '{modelId}'. Verifique la configuración y los esquemas de herramientas.",
            (int)HttpStatusCode.TooManyRequests =>
                $"Gemini alcanzó un límite de uso para el modelo '{modelId}' y se agotaron los reintentos.",
            >= 500 and <= 599 =>
                $"Gemini está temporalmente indisponible para el modelo '{modelId}' después de los reintentos.",
            null =>
                $"No se pudo conectar con Gemini para el modelo '{modelId}' después de los reintentos.",
            _ => $"Gemini respondió con HTTP {statusCode} para el modelo '{modelId}'."
        };

        return new GeminiProviderException(message, statusCode, isTransient, innerException);
    }

    public IAsyncEnumerable<StreamingChatMessageContent> GetStreamingChatMessageContentsAsync(
        ChatHistory chatHistory,
        PromptExecutionSettings? executionSettings = null,
        Kernel? kernel = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("El conector de Gemini no admite respuestas en streaming.");

    private static GeminiFunctionDeclaration ConvertTool(McpClientTool tool) =>
        new()
        {
            Name = tool.Name,
            Description = tool.Description,
            ParametersJsonSchema = JsonNode.Parse(tool.JsonSchema.GetRawText())
        };

    private static FunctionCallContent ConvertFunctionCall(
        GeminiFunctionCall call,
        byte[]? thoughtSignature,
        string pluginName)
    {
        if (string.IsNullOrWhiteSpace(call.Name))
        {
            throw new InvalidOperationException("Gemini devolvió una llamada sin nombre de herramienta.");
        }

        var arguments = new KernelArguments();
        if (call.Args is not null)
        {
            foreach (var (name, value) in call.Args)
            {
                arguments[name] = value;
            }
        }

        var content = new FunctionCallContent(call.Name, pluginName, call.Id, arguments);
        if (thoughtSignature is { Length: > 0 })
        {
            content.Metadata = new Dictionary<string, object?>
            {
                [ThoughtSignatureMetadataKey] = thoughtSignature
            };
        }

        return content;
    }

    private static (string? SystemInstruction, List<GeminiContent> Contents) ConvertHistory(
        ChatHistory chatHistory,
        string pluginName)
    {
        var instructions = chatHistory
            .Where(message => message.Role == AuthorRole.System)
            .Select(message => message.Content)
            .Where(content => !string.IsNullOrWhiteSpace(content))
            .ToArray();
        var contents = new List<GeminiContent>();

        foreach (var message in chatHistory)
        {
            if (message.Role == AuthorRole.User)
            {
                contents.Add(new GeminiContent
                {
                    Role = "user",
                    Parts = [new GeminiPart { Text = message.Content ?? string.Empty }]
                });
            }
            else if (message.Role == AuthorRole.Assistant)
            {
                var parts = new List<GeminiPart>();
                if (!string.IsNullOrEmpty(message.Content))
                {
                    parts.Add(new GeminiPart { Text = message.Content });
                }

                parts.AddRange(message.Items
                    .OfType<FunctionCallContent>()
                    .Select(ConvertFunctionCallContent));
                contents.Add(new GeminiContent { Role = "model", Parts = parts });
            }
            else if (message.Role == AuthorRole.Tool)
            {
                var responses = message.Items
                    .OfType<FunctionResultContent>()
                    .Select(ConvertFunctionResult)
                    .ToList();
                if (responses.Count > 0)
                {
                    contents.Add(new GeminiContent
                    {
                        Role = "user",
                        Parts = responses
                    });
                }
            }
        }

        return (instructions.Length == 0 ? null : string.Join(System.Environment.NewLine, instructions), contents);
    }

    private static GeminiPart ConvertFunctionCallContent(FunctionCallContent call)
    {
        var arguments = new Dictionary<string, object>();
        if (call.Arguments is not null)
        {
            foreach (var (name, value) in call.Arguments)
            {
                arguments[name] = value!;
            }
        }

        return new GeminiPart
        {
            ThoughtSignature = call.Metadata?.TryGetValue(ThoughtSignatureMetadataKey, out var signature) == true
                ? signature as byte[]
                : null,
            FunctionCall = new GeminiFunctionCall
            {
                Name = call.FunctionName,
                Id = call.Id,
                Args = arguments
            }
        };
    }

    private static GeminiPart ConvertFunctionResult(FunctionResultContent result)
    {
        if (string.IsNullOrWhiteSpace(result.FunctionName))
        {
            throw new InvalidOperationException("El resultado de una herramienta no contiene su nombre.");
        }

        return new GeminiPart
        {
            FunctionResponse = new GeminiFunctionResponse
            {
                Name = result.FunctionName,
                Id = result.CallId,
                Response = new Dictionary<string, object>
                {
                    ["output"] = result.Result ?? string.Empty
                }
            }
        };
    }
}
