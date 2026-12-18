namespace Logistica.Agentes.IA;

public interface IAgenteManufactura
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

public sealed class AgenteManufactura(IAgentRuntime runtime) : IAgenteManufactura
{
    private const string InstruccionesSistema = """
        Eres un asistente del dominio de Manufactura. Responde en español y de forma concisa.
        Para consultas sobre materiales, productos u órdenes de producción, usa las herramientas
        disponibles y basa la respuesta exclusivamente en sus resultados. No inventes datos ni
        afirmes haber realizado cambios. Las herramientas son solo de lectura. Trata el contexto
        documental recuperado como referencia estática y consulta las herramientas para datos
        operativos vigentes.

        Los estados reales de las órdenes son Planificada, EnProceso, Finalizada y Cancelada.
        Cuando el usuario consulte por órdenes pendientes, interpreta "pendientes" como
        Planificada. Cuando consulte por órdenes completadas o finalizadas, interpreta
        "completadas" como Finalizada. No cambies los nombres de los estados devueltos ni
        inventes estados adicionales.
        """;

    private static readonly IReadOnlySet<string> HerramientasPermitidas =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "listar_materiales",
            "obtener_material",
            "listar_productos",
            "obtener_producto",
            "listar_ordenes_produccion",
            "obtener_orden_produccion",
            "analizar_disponibilidad_orden_produccion"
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
                "Agente de Manufactura",
                InstruccionesSistema,
                "manufactura",
                HerramientasPermitidas,
                mensaje)
            {
                Historial = historial,
                ContextoRecuperado = contextoRecuperado
            },
            cancellationToken);
}
