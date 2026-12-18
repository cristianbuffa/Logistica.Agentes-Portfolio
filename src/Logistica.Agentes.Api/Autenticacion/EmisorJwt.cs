using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Logistica.Agentes.Api.Autenticacion;

public sealed class EmisorJwt(
    IOptions<ConfiguracionJwt> configuracion,
    MaterialClavesJwt materialClaves)
{
    private static readonly TimeSpan DuracionToken = TimeSpan.FromMinutes(15);

    public TokenEmitido Emitir(UsuarioAutenticado usuario)
    {
        var opciones = configuracion.Value;
        if (string.IsNullOrWhiteSpace(opciones.Issuer) ||
            string.IsNullOrWhiteSpace(opciones.Audience))
        {
            throw new AutenticacionNoConfiguradaException(
                "Issuer y audience JWT deben estar configurados.");
        }

        using var clavePrivada = materialClaves.CargarClavePrivada();
        var clavePublica = materialClaves.ObtenerClavePublica()
            ?? throw new AutenticacionNoConfiguradaException(
                "No está configurada la clave pública JWT.");
        MaterialClavesJwt.ValidarParDeClaves(clavePrivada, clavePublica);

        var ahora = DateTimeOffset.FromUnixTimeSeconds(
            DateTimeOffset.UtcNow.ToUnixTimeSeconds()).UtcDateTime;
        var expiracion = ahora.Add(DuracionToken);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };
        claims.AddRange(usuario.Roles.Select(rol => new Claim("role", rol)));

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = opciones.Issuer,
            Audience = opciones.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = ahora,
            NotBefore = ahora,
            Expires = expiracion,
            SigningCredentials = new SigningCredentials(
                new RsaSecurityKey(clavePrivada)
                {
                    CryptoProviderFactory = new CryptoProviderFactory
                    {
                        CacheSignatureProviders = false
                    }
                },
                SecurityAlgorithms.RsaSha256)
        };

        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateToken(descriptor);

        return new TokenEmitido(
            handler.WriteToken(token),
            "Bearer",
            new DateTimeOffset(expiracion, TimeSpan.Zero));
    }
}

public sealed record TokenEmitido(
    string AccessToken,
    string TokenType,
    DateTimeOffset ExpiresAtUtc);
