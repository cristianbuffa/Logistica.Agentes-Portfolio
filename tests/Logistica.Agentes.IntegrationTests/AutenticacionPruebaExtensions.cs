using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Logistica.Agentes.Api.Autenticacion;

namespace Logistica.Agentes.IntegrationTests;

internal static class AutenticacionPruebaExtensions
{
    public static void ConfigureIntegrationTestAuthentication(this IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IRepositorioAutorizacion>();
            services.AddSingleton<IRepositorioAutorizacion>(
                RepositorioAutorizacionPermisivoDePrueba.Instancia);
            services
                .AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = Handler.Esquema;
                    options.DefaultChallengeScheme = Handler.Esquema;
                    options.DefaultScheme = Handler.Esquema;
                })
                .AddScheme<AuthenticationSchemeOptions, Handler>(Handler.Esquema, _ => { });
        });
    }

    private sealed class Handler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Esquema = "IntegrationTest";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var identity = new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, "integration-test"),
                    new Claim(JwtRegisteredClaimNames.Sub, "11111111-1111-1111-1111-111111111111")
                ],
                Esquema);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, Esquema);

            return Task.FromResult(AuthenticateResult.Success(ticket));
        }

    }

    private sealed class RepositorioAutorizacionPermisivoDePrueba
        : IRepositorioAutorizacion
    {
        public static RepositorioAutorizacionPermisivoDePrueba Instancia { get; } = new();

        public Task<CredencialesUsuario?> ObtenerCredencialesAsync(
            string nombreUsuario,
            CancellationToken cancellationToken) =>
            Task.FromResult<CredencialesUsuario?>(null);

        public Task<bool> TieneAccesoAsync(
            Guid usuarioId,
            string? funcionalidad,
            CancellationToken cancellationToken) =>
            Task.FromResult(true);
    }
}
