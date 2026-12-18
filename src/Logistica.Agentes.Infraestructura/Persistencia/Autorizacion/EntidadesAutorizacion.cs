namespace Logistica.Agentes.Infraestructura.Persistencia.Autorizacion;

public static class RolesAutorizacion
{
    public const string Administrador = "Administrador";
    public const string OperadorLogistica = "OperadorLogistica";
}

public static class FuncionalidadesApi
{
    public const string Pedidos = "pedidos";
    public const string Agentes = "agentes";
    public const string Manufactura = "manufactura";
    public const string Rag = "rag";
}

public static class CatalogoAutorizacionIds
{
    public static readonly Guid FuncionalidadPedidos = Guid.Parse("41000000-0000-0000-0000-000000000001");
    public static readonly Guid FuncionalidadAgentes = Guid.Parse("41000000-0000-0000-0000-000000000002");
    public static readonly Guid FuncionalidadManufactura = Guid.Parse("41000000-0000-0000-0000-000000000003");
    public static readonly Guid FuncionalidadRag = Guid.Parse("41000000-0000-0000-0000-000000000004");
    public static readonly Guid RolAdministrador = Guid.Parse("42000000-0000-0000-0000-000000000001");
    public static readonly Guid RolOperadorLogistica = Guid.Parse("42000000-0000-0000-0000-000000000002");
    public static readonly Guid PermisoPedidos = Guid.Parse("43000000-0000-0000-0000-000000000001");
    public static readonly Guid PermisoAgentes = Guid.Parse("43000000-0000-0000-0000-000000000002");
    public static readonly Guid PermisoManufactura = Guid.Parse("43000000-0000-0000-0000-000000000003");
    public static readonly Guid PermisoRag = Guid.Parse("43000000-0000-0000-0000-000000000004");
}

public sealed class UsuarioAutorizacion
{
    public Guid Id { get; set; }

    public string NombreUsuario { get; set; } = string.Empty;

    public string HashContrasena { get; set; } = string.Empty;

    public bool Habilitado { get; set; }

    public ICollection<UsuarioRolAutorizacion> Roles { get; set; } = [];
}

public sealed class RolAutorizacion
{
    public Guid Id { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public ICollection<UsuarioRolAutorizacion> Usuarios { get; set; } = [];

    public ICollection<RolPermisoAutorizacion> Permisos { get; set; } = [];
}

public sealed class PermisoAutorizacion
{
    public Guid Id { get; set; }

    public string Clave { get; set; } = string.Empty;

    public string Nombre { get; set; } = string.Empty;

    public Guid FuncionalidadId { get; set; }

    public FuncionalidadAutorizacion Funcionalidad { get; set; } = null!;

    public ICollection<RolPermisoAutorizacion> Roles { get; set; } = [];
}

public sealed class FuncionalidadAutorizacion
{
    public Guid Id { get; set; }

    public string Clave { get; set; } = string.Empty;

    public string Nombre { get; set; } = string.Empty;

    public ICollection<PermisoAutorizacion> Permisos { get; set; } = [];
}

public sealed class UsuarioRolAutorizacion
{
    public Guid UsuarioId { get; set; }

    public UsuarioAutorizacion Usuario { get; set; } = null!;

    public Guid RolId { get; set; }

    public RolAutorizacion Rol { get; set; } = null!;
}

public sealed class RolPermisoAutorizacion
{
    public Guid RolId { get; set; }

    public RolAutorizacion Rol { get; set; } = null!;

    public Guid PermisoId { get; set; }

    public PermisoAutorizacion Permiso { get; set; } = null!;
}
