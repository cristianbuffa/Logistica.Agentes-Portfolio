namespace Logistica.Agentes.IA;

public interface IAgentRuntime
{
    Task<string> ResponderAsync(
        AgentRuntimeRequest solicitud,
        CancellationToken cancellationToken);
}

public sealed class AgentRuntimeNoConfiguradoException(string message) : Exception(message);

public enum AgentRuntimeRole
{
    User,
    Assistant
}

public sealed record AgentRuntimeMessage(AgentRuntimeRole Role, string Content);

public sealed record AgentRuntimeRequest(
    string Identidad,
    string InstruccionesSistema,
    string NombrePlugin,
    IReadOnlySet<string> HerramientasPermitidas,
    string Mensaje)
{
    public IReadOnlyList<AgentRuntimeMessage> Historial { get; init; } = [];

    public string? ContextoRecuperado { get; init; }
}
