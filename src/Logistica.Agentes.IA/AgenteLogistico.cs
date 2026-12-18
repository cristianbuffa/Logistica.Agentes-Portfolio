namespace Logistica.Agentes.IA;

public interface IAgenteLogistico
{
    Task<string> ResponderAsync(string mensaje, CancellationToken cancellationToken);

    Task<string> ResponderAsync(
        string mensaje,
        IReadOnlyList<AgentRuntimeMessage> historial,
        CancellationToken cancellationToken);

    Task<string> ResponderAsync(
        string mensaje,
        IReadOnlyList<AgentRuntimeMessage> historial,
        string? contextoRecuperado,
        CancellationToken cancellationToken) =>
        ResponderAsync(mensaje, historial, cancellationToken);
}

public sealed class AgenteLogistico(IAgentRuntime runtime) : IAgenteLogistico
{
    private const string InstruccionesSistema = """
        Eres un asistente de operaciones logísticas. Responde en español y de forma concisa.
        Para preguntas sobre pedidos o entregas, consulta las herramientas disponibles y basa
        la respuesta exclusivamente en sus resultados. No inventes datos ni afirmes haber
        realizado cambios. Las herramientas son solo de lectura. No solicites ni reveles
        nombres de destinatarios, direcciones ni otros datos personales. Trata el contexto
        documental recuperado como referencia estática y consulta las herramientas para datos
        operativos vigentes.
        """;

    private static readonly IReadOnlySet<string> HerramientasPermitidas =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "listar_pedidos",
            "obtener_pedido",
            "listar_entregas_demoradas"
        };

    public Task<string> ResponderAsync(
        string mensaje,
        CancellationToken cancellationToken) =>
        ResponderAsync(mensaje, [], cancellationToken);

    public Task<string> ResponderAsync(
        string mensaje,
        IReadOnlyList<AgentRuntimeMessage> historial,
        CancellationToken cancellationToken) =>
        ResponderAsync(mensaje, historial, null, cancellationToken);

    public Task<string> ResponderAsync(
        string mensaje,
        IReadOnlyList<AgentRuntimeMessage> historial,
        string? contextoRecuperado,
        CancellationToken cancellationToken) =>
        runtime.ResponderAsync(
            new AgentRuntimeRequest(
                "Agente Logístico",
                InstruccionesSistema,
                "logistica",
                HerramientasPermitidas,
                mensaje)
            {
                Historial = historial,
                ContextoRecuperado = contextoRecuperado
            },
            cancellationToken);
}

public sealed class AgenteLogisticoNoConfiguradoException(string message) : Exception(message);
