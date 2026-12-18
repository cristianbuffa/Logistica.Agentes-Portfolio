using Logistica.Agentes.Api.Autenticacion;
using Microsoft.AspNetCore.RateLimiting;

namespace Logistica.Agentes.Api.Endpoints;

public static class AutenticacionEndpoints
{
    public const string PoliticaRateLimitLogin = "auth-token";

    public static IEndpointRouteBuilder MapAutenticacionEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/auth/token", async (
            SolicitudToken solicitud,
            AutenticadorUsuarios autenticador,
            EmisorJwt emisor,
            ILogger<AutenticadorUsuarios> logger,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var usuario = await autenticador.AutenticarAsync(
                    solicitud.Username,
                    solicitud.Password,
                    cancellationToken);
                if (usuario is null)
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status401Unauthorized,
                        title: "Credenciales inválidas",
                        detail: "El usuario o la contraseña no son válidos.");
                }

                return Results.Ok(emisor.Emitir(usuario));
            }
            catch (AutenticacionNoConfiguradaException exception)
            {
                logger.LogError(
                    exception,
                    "The API token authentication endpoint is not correctly configured.");
                return Results.Problem(
                    statusCode: StatusCodes.Status503ServiceUnavailable,
                    title: "Autenticación no disponible",
                    detail: "El servicio de autenticación no está configurado.");
            }
        })
            .AllowAnonymous()
            .RequireRateLimiting(PoliticaRateLimitLogin)
            .WithName("EmitirToken")
            .WithTags("Autenticación")
            .Produces<TokenEmitido>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return endpoints;
    }
}

public sealed record SolicitudToken(string? Username, string? Password);
