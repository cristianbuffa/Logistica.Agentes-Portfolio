using Logistica.Agentes.Infraestructura.Persistencia.Autorizacion;
using Microsoft.AspNetCore.Identity;

namespace Logistica.Agentes.Api.Autenticacion;

public sealed class AutenticadorUsuarios(
    IRepositorioAutorizacion repositorio,
    IPasswordHasher<UsuarioAutorizacion> passwordHasher)
{
    private const int MaximoCaracteresUsuario = 128;
    private const int MaximoCaracteresContrasena = 1024;
    private static readonly UsuarioAutorizacion UsuarioDesconocido = new();

    public async Task<UsuarioAutenticado?> AutenticarAsync(
        string? username,
        string? password,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrEmpty(password) ||
            username.Length > MaximoCaracteresUsuario ||
            password.Length > MaximoCaracteresContrasena)
        {
            return null;
        }

        var usuario = await repositorio.ObtenerCredencialesAsync(
            username.Trim().ToLowerInvariant(),
            cancellationToken);
        if (usuario is null)
        {
            passwordHasher.HashPassword(UsuarioDesconocido, password);
            return null;
        }

        var resultado = passwordHasher.VerifyHashedPassword(
            new UsuarioAutorizacion
            {
                Id = usuario.Id,
                NombreUsuario = usuario.NombreUsuario
            },
            usuario.HashContrasena,
            password);
        if (!usuario.Habilitado || resultado == PasswordVerificationResult.Failed)
        {
            return null;
        }

        return new UsuarioAutenticado(usuario.Id, usuario.NombreUsuario, usuario.Roles);
    }
}

public sealed record UsuarioAutenticado(
    Guid Id,
    string NombreUsuario,
    IReadOnlyList<string> Roles);

public sealed record CredencialesUsuario(
    Guid Id,
    string NombreUsuario,
    string HashContrasena,
    bool Habilitado,
    IReadOnlyList<string> Roles);

public interface IRepositorioAutorizacion
{
    Task<CredencialesUsuario?> ObtenerCredencialesAsync(
        string nombreUsuario,
        CancellationToken cancellationToken);

    Task<bool> TieneAccesoAsync(
        Guid usuarioId,
        string? funcionalidad,
        CancellationToken cancellationToken);
}
