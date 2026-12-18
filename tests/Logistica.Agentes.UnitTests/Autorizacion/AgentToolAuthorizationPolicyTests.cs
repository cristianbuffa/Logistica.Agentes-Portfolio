using Logistica.Agentes.IA.Autorizacion;

namespace Logistica.Agentes.UnitTests.Autorizacion;

public sealed class AgentToolAuthorizationPolicyTests
{
    private const string HerramientaPedidos = "listar_pedidos";
    private static readonly IReadOnlySet<string> AllowlistLogistica =
        new HashSet<string>(StringComparer.Ordinal) { HerramientaPedidos };

    private readonly RbacAgentToolAuthorizationPolicy _policy = new();

    [Fact]
    public async Task EvaluateAsync_DeniegaContextoNoAutenticado()
    {
        var context = CrearContexto(isAuthenticated: false);

        var decision = await EvaluarAsync(context);

        Assert.False(decision.Allowed);
        Assert.Equal(AuthorizationReasonCodes.Unauthenticated, decision.ReasonCode);
    }

    [Fact]
    public async Task EvaluateAsync_DeniegaContextoAusente()
    {
        var decision = await _policy.EvaluateAsync(null, HerramientaPedidos, AllowlistLogistica);

        Assert.False(decision.Allowed);
        Assert.Equal(AuthorizationReasonCodes.InvalidContext, decision.ReasonCode);
    }

    [Fact]
    public async Task EvaluateAsync_DeniegaUsuarioSinPermiso()
    {
        var context = CrearContexto(permissions: []);

        var decision = await EvaluarAsync(context);

        Assert.False(decision.Allowed);
        Assert.Equal(AuthorizationReasonCodes.PermissionMissing, decision.ReasonCode);
    }

    [Fact]
    public async Task EvaluateAsync_PermiteUsuarioConPermisoYHerramientaEnAllowlist()
    {
        var context = CrearContexto(permissions: [MvpAgentToolPermissions.LogisticaUse]);

        var decision = await EvaluarAsync(context);

        Assert.True(decision.Allowed);
        Assert.Equal(AuthorizationReasonCodes.Allowed, decision.ReasonCode);
        Assert.Equal(RbacAgentToolAuthorizationPolicy.PolicyId, decision.PolicyId);
    }

    [Fact]
    public async Task EvaluateAsync_PermitePermisoConcedidoPorUnRolConfigurado()
    {
        var policy = new RbacAgentToolAuthorizationPolicy(
            new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
            {
                ["role-for-test"] = new HashSet<string>(StringComparer.Ordinal)
                {
                    MvpAgentToolPermissions.LogisticaUse
                }
            });
        var context = CrearContexto(permissions: []);

        var decision = await policy.EvaluateAsync(context, HerramientaPedidos, AllowlistLogistica);

        Assert.True(decision.Allowed);
        Assert.Equal(AuthorizationReasonCodes.Allowed, decision.ReasonCode);
    }

    [Fact]
    public async Task EvaluateAsync_DeniegaHerramientaFueraDeAllowlistAunqueTengaPermiso()
    {
        var context = CrearContexto(permissions: [MvpAgentToolPermissions.LogisticaUse]);

        var decision = await _policy.EvaluateAsync(
            context,
            "crear_pedido",
            AllowlistLogistica);

        Assert.False(decision.Allowed);
        Assert.Equal(AuthorizationReasonCodes.ToolNotInAgentAllowlist, decision.ReasonCode);
    }

    [Fact]
    public async Task EvaluateAsync_DeniegaPermisoDesconocido()
    {
        var context = CrearContexto(permissions: ["mvp.permission.unknown"]);

        var decision = await EvaluarAsync(context);

        Assert.False(decision.Allowed);
        Assert.Equal(AuthorizationReasonCodes.UnknownPermission, decision.ReasonCode);
    }

    [Fact]
    public async Task EvaluateAsync_DeniegaContextoInvalido()
    {
        var context = CrearContexto(userId: " ");

        var decision = await EvaluarAsync(context);

        Assert.False(decision.Allowed);
        Assert.Equal(AuthorizationReasonCodes.InvalidContext, decision.ReasonCode);
    }

    [Fact]
    public async Task Contexto_CopiaColeccionesYNoExponeColeccionesMutables()
    {
        var roles = new HashSet<string>(StringComparer.Ordinal) { "role-for-test" };
        var permissions = new HashSet<string>(StringComparer.Ordinal)
        {
            MvpAgentToolPermissions.LogisticaUse
        };
        var context = CrearContexto(roles: roles, permissions: permissions);

        roles.Add("role-added-later");
        permissions.Clear();

        Assert.Contains("role-for-test", context.Roles);
        Assert.DoesNotContain("role-added-later", context.Roles);
        Assert.Contains(MvpAgentToolPermissions.LogisticaUse, context.Permissions);
        Assert.Throws<NotSupportedException>(
            () => ((ISet<string>)context.Roles).Add("role-added-through-context"));
        Assert.Throws<NotSupportedException>(
            () => ((ISet<string>)context.Permissions).Clear());

        var decision = await EvaluarAsync(context);
        Assert.True(decision.Allowed);
    }

    [Fact]
    public async Task ContextosDeUsuariosDiferentes_NoCompartenEstado()
    {
        var permisosUsuarioA = new HashSet<string>(StringComparer.Ordinal)
        {
            MvpAgentToolPermissions.LogisticaUse
        };
        var usuarioA = CrearContexto(
            userId: "usuario-a",
            permissions: permisosUsuarioA);
        var usuarioB = CrearContexto(
            userId: "usuario-b",
            permissions: []);

        permisosUsuarioA.Clear();

        var decisionA = await EvaluarAsync(usuarioA);
        var decisionB = await EvaluarAsync(usuarioB);

        Assert.True(decisionA.Allowed);
        Assert.False(decisionB.Allowed);
        Assert.Equal("usuario-a", usuarioA.UserId);
        Assert.Equal("usuario-b", usuarioB.UserId);
    }

    private Task<AuthorizationDecision> EvaluarAsync(AgentAuthorizationContext context) =>
        _policy.EvaluateAsync(context, HerramientaPedidos, AllowlistLogistica).AsTask();

    private static AgentAuthorizationContext CrearContexto(
        bool isAuthenticated = true,
        string? userId = "usuario-prueba",
        IEnumerable<string>? roles = null,
        IEnumerable<string>? permissions = null) =>
        new(
            isAuthenticated,
            userId,
            roles ?? ["role-for-test"],
            permissions ?? [MvpAgentToolPermissions.LogisticaUse],
            "logistica",
            null,
            "correlation-test");
}
