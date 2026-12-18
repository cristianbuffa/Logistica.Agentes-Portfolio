using System.IdentityModel.Tokens.Jwt;
using Logistica.Agentes.Infraestructura.Persistencia.Autorizacion;
using Microsoft.AspNetCore.Authorization;

namespace Logistica.Agentes.Api.Autenticacion;

public sealed record AccesoFuncionalidadRequirement(string? Funcionalidad)
    : IAuthorizationRequirement;

public sealed class AccesoFuncionalidadHandler(IRepositorioAutorizacion repositorio)
    : AuthorizationHandler<AccesoFuncionalidadRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AccesoFuncionalidadRequirement requirement)
    {
        var claimId = context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (!Guid.TryParse(claimId, out var usuarioId))
        {
            return;
        }

        var cancellationToken = context.Resource is HttpContext httpContext
            ? httpContext.RequestAborted
            : CancellationToken.None;
        if (await repositorio.TieneAccesoAsync(
                usuarioId,
                requirement.Funcionalidad,
                cancellationToken))
        {
            context.Succeed(requirement);
        }
    }
}

public static class PoliticasAutorizacion
{
    public const string Pedidos = "AccesoPedidos";
    public const string Agentes = "AccesoAgentes";
    public const string Manufactura = "AccesoManufactura";
    public const string Rag = "AccesoRag";
}
