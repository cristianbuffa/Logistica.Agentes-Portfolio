using System.Collections.Frozen;

namespace Logistica.Agentes.IA.Autorizacion;

/// <summary>
/// Permission identifiers used as MVP configuration candidates; they do not assign production roles.
/// </summary>
public static class MvpAgentToolPermissions
{
    public const string LogisticaUse = "mvp.agent.logistica.use";
    public const string ManufacturaUse = "mvp.agent.manufactura.use";

    public static bool IsCandidate(string permission) =>
        permission is LogisticaUse or ManufacturaUse;
}

public sealed class RbacAgentToolAuthorizationPolicy : IAgentToolAuthorizationPolicy
{
    public const string PolicyId = "rbac.agent-tool.mvp.v1";

    private static readonly FrozenDictionary<string, string> PermisosPorAgente =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["logistica"] = MvpAgentToolPermissions.LogisticaUse,
            ["manufactura"] = MvpAgentToolPermissions.ManufacturaUse
        }.ToFrozenDictionary(StringComparer.Ordinal);

    private readonly FrozenDictionary<string, FrozenSet<string>> _permisosPorRol;

    public RbacAgentToolAuthorizationPolicy(
        IReadOnlyDictionary<string, IReadOnlySet<string>>? permisosPorRol = null)
    {
        var configuracion = permisosPorRol
            ?? new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);
        if (configuracion.Any(entrada =>
                string.IsNullOrWhiteSpace(entrada.Key) ||
                entrada.Value is null ||
                entrada.Value.Any(permiso => !MvpAgentToolPermissions.IsCandidate(permiso))))
        {
            throw new ArgumentException(
                "La configuración RBAC contiene roles o permisos no válidos.",
                nameof(permisosPorRol));
        }

        _permisosPorRol = configuracion.ToFrozenDictionary(
            entrada => entrada.Key,
            entrada => entrada.Value.ToFrozenSet(StringComparer.Ordinal),
            StringComparer.Ordinal);
    }

    public ValueTask<AuthorizationDecision> EvaluateAsync(
        AgentAuthorizationContext? context,
        string? toolName,
        IReadOnlySet<string>? agentToolAllowlist,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (context is null || !context.IsValid)
        {
            return Denegar(AuthorizationReasonCodes.InvalidContext);
        }

        if (!context.IsAuthenticated)
        {
            return Denegar(AuthorizationReasonCodes.Unauthenticated);
        }

        if (string.IsNullOrWhiteSpace(toolName) || agentToolAllowlist is null)
        {
            return Denegar(AuthorizationReasonCodes.InvalidContext);
        }

        if (!agentToolAllowlist.Contains(toolName))
        {
            return Denegar(AuthorizationReasonCodes.ToolNotInAgentAllowlist);
        }

        if (!PermisosPorAgente.TryGetValue(context.AgentId!, out var permisoRequerido))
        {
            return Denegar(AuthorizationReasonCodes.UnknownAgent);
        }

        if (!MvpAgentToolPermissions.IsCandidate(permisoRequerido))
        {
            return Denegar(AuthorizationReasonCodes.UnknownPermission);
        }

        var permisoConcedidoPorRol = context.Roles.Any(rol =>
            _permisosPorRol.TryGetValue(rol, out var permisosDelRol) &&
            permisosDelRol.Contains(permisoRequerido));
        if (!context.Permissions.Contains(permisoRequerido) && !permisoConcedidoPorRol)
        {
            var motivo = context.Permissions.Any(
                permission => !MvpAgentToolPermissions.IsCandidate(permission))
                    ? AuthorizationReasonCodes.UnknownPermission
                    : AuthorizationReasonCodes.PermissionMissing;
            return Denegar(motivo);
        }

        return ValueTask.FromResult(
            new AuthorizationDecision(true, AuthorizationReasonCodes.Allowed, PolicyId));
    }

    private static ValueTask<AuthorizationDecision> Denegar(string reasonCode) =>
        ValueTask.FromResult(new AuthorizationDecision(false, reasonCode, PolicyId));
}
