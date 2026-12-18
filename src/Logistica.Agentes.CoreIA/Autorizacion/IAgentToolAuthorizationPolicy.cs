namespace Logistica.Agentes.IA.Autorizacion;

public interface IAgentToolAuthorizationPolicy
{
    ValueTask<AuthorizationDecision> EvaluateAsync(
        AgentAuthorizationContext? context,
        string? toolName,
        IReadOnlySet<string>? agentToolAllowlist,
        CancellationToken cancellationToken = default);
}
