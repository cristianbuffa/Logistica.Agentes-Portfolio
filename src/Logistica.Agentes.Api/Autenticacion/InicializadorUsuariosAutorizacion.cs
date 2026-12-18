using Logistica.Agentes.Infraestructura.Persistencia;
using Logistica.Agentes.Infraestructura.Persistencia.Autorizacion;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Logistica.Agentes.Api.Autenticacion;

public sealed class InicializadorUsuariosAutorizacion(
    IServiceScopeFactory scopeFactory,
    IOptions<ConfiguracionBootstrapAutorizacion> configuracion,
    ILogger<InicializadorUsuariosAutorizacion> logger) : IHostedService
{
    private const int MinimoCaracteresContrasena = 12;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var opciones = configuracion.Value;
        if (!opciones.Enabled)
        {
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<LogisticaDbContext>();
        var passwordHasher = scope.ServiceProvider
            .GetRequiredService<IPasswordHasher<UsuarioAutorizacion>>();

        await using var transaccion = await dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        var usuariosExistentes = await dbContext.Usuarios
            .Where(usuario =>
                usuario.NombreUsuario == "usuario_administrador" ||
                usuario.NombreUsuario == "usuario_logistica")
            .Select(usuario => usuario.NombreUsuario)
            .ToListAsync(cancellationToken);

        if (usuariosExistentes.Count == 2)
        {
            await transaccion.CommitAsync(cancellationToken);
            return;
        }

        ValidarContrasenaInicial(
            opciones.AdministratorPassword,
            "AUTH_BOOTSTRAP_ADMINISTRATOR_PASSWORD",
            usuariosExistentes.Contains("usuario_administrador"));
        ValidarContrasenaInicial(
            opciones.LogisticsPassword,
            "AUTH_BOOTSTRAP_LOGISTICS_PASSWORD",
            usuariosExistentes.Contains("usuario_logistica"));

        var roles = await dbContext.Roles
            .Where(rol =>
                rol.Nombre == RolesAutorizacion.Administrador ||
                rol.Nombre == RolesAutorizacion.OperadorLogistica)
            .ToDictionaryAsync(rol => rol.Nombre, cancellationToken);
        if (roles.Count != 2)
        {
            throw new InvalidOperationException(
                "Faltan los roles de autorización. Aplique primero las migraciones de PostgreSQL.");
        }

        AgregarUsuarioSiFalta(
            dbContext,
            passwordHasher,
            usuariosExistentes,
            "usuario_administrador",
            opciones.AdministratorPassword,
            roles[RolesAutorizacion.Administrador]);
        AgregarUsuarioSiFalta(
            dbContext,
            passwordHasher,
            usuariosExistentes,
            "usuario_logistica",
            opciones.LogisticsPassword,
            roles[RolesAutorizacion.OperadorLogistica]);

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
        logger.LogInformation("Se inicializaron las cuentas de autorización configuradas.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static void ValidarContrasenaInicial(
        string? password,
        string variableConfiguracion,
        bool usuarioYaExiste)
    {
        if (usuarioYaExiste)
        {
            return;
        }

        if (string.IsNullOrEmpty(password) || password.Length < MinimoCaracteresContrasena)
        {
            throw new InvalidOperationException(
                $"Configure {variableConfiguracion} con al menos {MinimoCaracteresContrasena} caracteres para inicializar las cuentas.");
        }
    }

    private static void AgregarUsuarioSiFalta(
        LogisticaDbContext dbContext,
        IPasswordHasher<UsuarioAutorizacion> passwordHasher,
        IReadOnlyCollection<string> usuariosExistentes,
        string nombreUsuario,
        string? password,
        RolAutorizacion rol)
    {
        if (usuariosExistentes.Contains(nombreUsuario))
        {
            return;
        }

        var usuario = new UsuarioAutorizacion
        {
            Id = Guid.NewGuid(),
            NombreUsuario = nombreUsuario,
            Habilitado = true
        };
        usuario.HashContrasena = passwordHasher.HashPassword(
            usuario,
            password ?? throw new InvalidOperationException(
                $"Falta la contraseña inicial para {nombreUsuario}."));
        usuario.Roles.Add(new UsuarioRolAutorizacion
        {
            Usuario = usuario,
            Rol = rol
        });
        dbContext.Usuarios.Add(usuario);
    }
}
