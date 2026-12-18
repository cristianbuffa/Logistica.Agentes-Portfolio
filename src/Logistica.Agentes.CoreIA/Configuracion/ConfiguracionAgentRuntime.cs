using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Logistica.Agentes.Rag;

namespace Logistica.Agentes.IA.Configuracion;

public sealed class ConfiguracionAgentRuntime
{
    public string Proveedor { get; set; } = "Gemini";

    public string GeminiApiKey { get; set; } = string.Empty;

    public string ModeloGemini { get; set; } = "gemini-3.8-flash";

    public string EndpointAzureOpenAi { get; set; } = string.Empty;

    public string NombreDespliegue { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public string EndpointOllama { get; set; } = string.Empty;

    public string ModeloOllama { get; set; } = string.Empty;

    public string EndpointMcp { get; set; } = string.Empty;
}

public static class RegistroAgentRuntime
{
    public static IServiceCollection AddAgentRuntime(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<ConfiguracionAgentRuntime>()
            .Configure(options => configuration.GetSection("AgenteLogistico").Bind(options))
            .Configure(options => configuration.GetSection("AgentRuntime").Bind(options));
        var configuracionRag = new ConfiguracionRag();
        configuration.GetSection("Rag").Bind(configuracionRag);
        if (!configuracionRag.ConfiguracionValida())
        {
            throw new InvalidOperationException(
                "La configuración Rag debe usar Gemini, gemini-embedding-2 y 768 dimensiones; revise también los límites de fragmentación y búsqueda.");
        }

        services.AddSingleton(configuracionRag);
        services.AddScoped<IProveedorEmbeddingsRag, GeminiEmbeddingProvider>();
        services.AddHttpClient("ServidorMcpLogistica");
        services.AddHttpClient("ProveedorModelo");
        services.AddScoped<IAgentRuntime, AgentRuntime>();

        return services;
    }
}
