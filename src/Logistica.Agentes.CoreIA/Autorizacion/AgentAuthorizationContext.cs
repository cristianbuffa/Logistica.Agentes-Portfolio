using System.Collections.Frozen;

namespace Logistica.Agentes.IA.Autorizacion;

public sealed class AgentAuthorizationContext
{
    public AgentAuthorizationContext(
        bool isAuthenticated,
        string? userId,
        IEnumerable<string>? roles,
        IEnumerable<string>? permissions,
        string? agentId,
        Guid? conversationId,
        string? correlationId)
    {
        var rolesSnapshot = roles?.ToArray();
        var permissionsSnapshot = permissions?.ToArray();

        IsAuthenticated = isAuthenticated;
        UserId = userId;
        Roles = (rolesSnapshot ?? [])
            .Where(role => !string.IsNullOrWhiteSpace(role))
            .ToFrozenSet(StringComparer.Ordinal);
        Permissions = (permissionsSnapshot ?? [])
            .Where(permission => !string.IsNullOrWhiteSpace(permission))
            .ToFrozenSet(StringComparer.Ordinal);
        AgentId = agentId;
        ConversationId = conversationId;
        CorrelationId = correlationId;
        IsValid =
            rolesSnapshot is not null &&
            permissionsSnapshot is not null &&
            rolesSnapshot.All(role => !string.IsNullOrWhiteSpace(role)) &&
            permissionsSnapshot.All(permission => !string.IsNullOrWhiteSpace(permission)) &&
            !string.IsNullOrWhiteSpace(userId) &&
            !string.IsNullOrWhiteSpace(agentId) &&
            !string.IsNullOrWhiteSpace(correlationId) &&
            conversationId != Guid.Empty;
    }

    public bool IsAuthenticated { get; }

    public string? UserId { get; }

    public IReadOnlySet<string> Roles { get; }

    public IReadOnlySet<string> Permissions { get; }

    public string? AgentId { get; }

    public Guid? ConversationId { get; }

    public string? CorrelationId { get; }

    public bool IsValid { get; }
}
