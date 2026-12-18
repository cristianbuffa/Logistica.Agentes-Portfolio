namespace Logistica.Agentes.IA;

public sealed class GeminiProviderException(
    string message,
    int? statusCode,
    bool isTransient,
    Exception innerException) : Exception(message, innerException)
{
    public int? StatusCode { get; } = statusCode;

    public bool IsTransient { get; } = isTransient;
}
