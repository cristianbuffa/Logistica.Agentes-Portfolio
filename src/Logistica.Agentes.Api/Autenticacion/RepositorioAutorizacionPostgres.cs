using Logistica.Agentes.Infraestructura.Persistencia;
using Logistica.Agentes.Infraestructura.Persistencia.Autorizacion;
using Microsoft.EntityFrameworkCore;

namespace Logistica.Agentes.Api.Autenticacion;

public sealed class RepositorioAutorizacionPostgres(LogisticaDbContext dbContext)
    : IRepositorioAutorizacion
{
    public async Task<CredencialesUsuario?> ObtenerCredencialesAsync(
        string nombreUsuario,
        CancellationToken cancellationToken)
    {
        var usuario = await dbContext.Usuarios
            .AsNoTracking()
            .Where(candidato => candidato.NombreUsuario == nombreUsuario)
            .Select(candidato => new
            {
                candidato.Id,
                candidato.NombreUsuario,
                candidato.HashContrasena,
                candidato.Habilitado,
                Roles = candidato.Roles
                    .Select(asignacion => asignacion.Rol.Nombre)
                    .ToArray()
            })
            .SingleOrDefaultAsync(cancellationToken);

        return usuario is null
            ? null
            : new CredencialesUsuario(
                usuario.Id,
                usuario.NombreUsuario,
                usuario.HashContrasena,
                usuario.Habilitado,
                usuario.Roles);
    }

    public Task<bool> TieneAccesoAsync(
        Guid usuarioId,
        string? funcionalidad,
        CancellationToken cancellationToken) =>
        dbContext.Usuarios
            .Where(usuario => usuario.Id == usuarioId && usuario.Habilitado)
            .SelectMany(usuario => usuario.Roles)
            .AnyAsync(asignacion =>
                asignacion.Rol.Nombre == RolesAutorizacion.Administrador ||
                (funcionalidad != null &&
                 asignacion.Rol.Permisos.Any(rolPermiso =>
                     rolPermiso.Permiso.Funcionalidad.Clave == funcionalidad)),
                cancellationToken);
}
