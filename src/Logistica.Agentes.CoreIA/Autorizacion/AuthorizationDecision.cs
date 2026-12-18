namespace Logistica.Agentes.IA.Autorizacion;

public sealed record AuthorizationDecision(
    bool Allowed,
    string ReasonCode,
    string PolicyId);

public static class AuthorizationReasonCodes
{
    public const string Allowed = "authorization.allowed";
    public const string Unauthenticated = "authorization.unauthenticated";
    public const string InvalidContext = "authorization.invalid_context";
    public const string ToolNotInAgentAllowlist = "authorization.tool_not_in_agent_allowlist";
    public const string UnknownAgent = "authorization.unknown_agent";
    public const string UnknownPermission = "authorization.unknown_permission";
    public const string PermissionMissing = "authorization.permission_missing";
}
