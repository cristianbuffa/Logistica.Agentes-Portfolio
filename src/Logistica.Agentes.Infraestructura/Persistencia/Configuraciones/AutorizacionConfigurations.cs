using Logistica.Agentes.Infraestructura.Persistencia.Autorizacion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistica.Agentes.Infraestructura.Persistencia.Configuraciones;

public sealed class UsuarioAutorizacionConfiguration : IEntityTypeConfiguration<UsuarioAutorizacion>
{
    public void Configure(EntityTypeBuilder<UsuarioAutorizacion> builder)
    {
        builder.ToTable("usuarios");
        builder.HasKey(usuario => usuario.Id);
        builder.Property(usuario => usuario.Id).HasColumnName("id");
        builder.Property(usuario => usuario.NombreUsuario)
            .HasColumnName("nombre_usuario")
            .HasMaxLength(128)
            .IsRequired();
        builder.Property(usuario => usuario.HashContrasena)
            .HasColumnName("hash_contrasena")
            .IsRequired();
        builder.Property(usuario => usuario.Habilitado)
            .HasColumnName("habilitado")
            .IsRequired();
        builder.HasIndex(usuario => usuario.NombreUsuario).IsUnique();
        builder.HasMany(usuario => usuario.Roles)
            .WithOne(asignacion => asignacion.Usuario)
            .HasForeignKey(asignacion => asignacion.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class RolAutorizacionConfiguration : IEntityTypeConfiguration<RolAutorizacion>
{
    public void Configure(EntityTypeBuilder<RolAutorizacion> builder)
    {
        builder.ToTable("roles");
        builder.HasKey(rol => rol.Id);
        builder.Property(rol => rol.Id).HasColumnName("id");
        builder.Property(rol => rol.Nombre)
            .HasColumnName("nombre")
            .HasMaxLength(100)
            .IsRequired();
        builder.HasIndex(rol => rol.Nombre).IsUnique();
        builder.HasMany(rol => rol.Usuarios)
            .WithOne(asignacion => asignacion.Rol)
            .HasForeignKey(asignacion => asignacion.RolId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(rol => rol.Permisos)
            .WithOne(asignacion => asignacion.Rol)
            .HasForeignKey(asignacion => asignacion.RolId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasData(
            new RolAutorizacion
            {
                Id = CatalogoAutorizacionIds.RolAdministrador,
                Nombre = RolesAutorizacion.Administrador
            },
            new RolAutorizacion
            {
                Id = CatalogoAutorizacionIds.RolOperadorLogistica,
                Nombre = RolesAutorizacion.OperadorLogistica
            });
    }
}

public sealed class FuncionalidadAutorizacionConfiguration
    : IEntityTypeConfiguration<FuncionalidadAutorizacion>
{
    public void Configure(EntityTypeBuilder<FuncionalidadAutorizacion> builder)
    {
        builder.ToTable("funcionalidades");
        builder.HasKey(funcionalidad => funcionalidad.Id);
        builder.Property(funcionalidad => funcionalidad.Id).HasColumnName("id");
        builder.Property(funcionalidad => funcionalidad.Clave)
            .HasColumnName("clave")
            .HasMaxLength(100)
            .IsRequired();
        builder.Property(funcionalidad => funcionalidad.Nombre)
            .HasColumnName("nombre")
            .HasMaxLength(150)
            .IsRequired();
        builder.HasIndex(funcionalidad => funcionalidad.Clave).IsUnique();
        builder.HasData(
            new FuncionalidadAutorizacion
            {
                Id = CatalogoAutorizacionIds.FuncionalidadPedidos,
                Clave = FuncionalidadesApi.Pedidos,
                Nombre = "Pedidos y entregas"
            },
            new FuncionalidadAutorizacion
            {
                Id = CatalogoAutorizacionIds.FuncionalidadAgentes,
                Clave = FuncionalidadesApi.Agentes,
                Nombre = "Agentes conversacionales"
            },
            new FuncionalidadAutorizacion
            {
                Id = CatalogoAutorizacionIds.FuncionalidadManufactura,
                Clave = FuncionalidadesApi.Manufactura,
                Nombre = "Manufactura"
            },
            new FuncionalidadAutorizacion
            {
                Id = CatalogoAutorizacionIds.FuncionalidadRag,
                Clave = FuncionalidadesApi.Rag,
                Nombre = "Documentos RAG"
            });
    }
}

public sealed class PermisoAutorizacionConfiguration : IEntityTypeConfiguration<PermisoAutorizacion>
{
    public void Configure(EntityTypeBuilder<PermisoAutorizacion> builder)
    {
        builder.ToTable("permisos");
        builder.HasKey(permiso => permiso.Id);
        builder.Property(permiso => permiso.Id).HasColumnName("id");
        builder.Property(permiso => permiso.Clave)
            .HasColumnName("clave")
            .HasMaxLength(120)
            .IsRequired();
        builder.Property(permiso => permiso.Nombre)
            .HasColumnName("nombre")
            .HasMaxLength(150)
            .IsRequired();
        builder.Property(permiso => permiso.FuncionalidadId)
            .HasColumnName("funcionalidad_id");
        builder.HasIndex(permiso => permiso.Clave).IsUnique();
        builder.HasOne(permiso => permiso.Funcionalidad)
            .WithMany(funcionalidad => funcionalidad.Permisos)
            .HasForeignKey(permiso => permiso.FuncionalidadId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasData(
            new PermisoAutorizacion
            {
                Id = CatalogoAutorizacionIds.PermisoPedidos,
                Clave = "pedidos.acceder",
                Nombre = "Acceder a pedidos y entregas",
                FuncionalidadId = CatalogoAutorizacionIds.FuncionalidadPedidos
            },
            new PermisoAutorizacion
            {
                Id = CatalogoAutorizacionIds.PermisoAgentes,
                Clave = "agentes.acceder",
                Nombre = "Acceder a agentes conversacionales",
                FuncionalidadId = CatalogoAutorizacionIds.FuncionalidadAgentes
            },
            new PermisoAutorizacion
            {
                Id = CatalogoAutorizacionIds.PermisoManufactura,
                Clave = "manufactura.acceder",
                Nombre = "Acceder a manufactura",
                FuncionalidadId = CatalogoAutorizacionIds.FuncionalidadManufactura
            },
            new PermisoAutorizacion
            {
                Id = CatalogoAutorizacionIds.PermisoRag,
                Clave = "rag.acceder",
                Nombre = "Acceder a documentos RAG",
                FuncionalidadId = CatalogoAutorizacionIds.FuncionalidadRag
            });
    }
}

public sealed class UsuarioRolAutorizacionConfiguration : IEntityTypeConfiguration<UsuarioRolAutorizacion>
{
    public void Configure(EntityTypeBuilder<UsuarioRolAutorizacion> builder)
    {
        builder.ToTable("usuarios_roles");
        builder.HasKey(asignacion => new { asignacion.UsuarioId, asignacion.RolId });
        builder.Property(asignacion => asignacion.UsuarioId).HasColumnName("usuario_id");
        builder.Property(asignacion => asignacion.RolId).HasColumnName("rol_id");
    }
}

public sealed class RolPermisoAutorizacionConfiguration : IEntityTypeConfiguration<RolPermisoAutorizacion>
{
    public void Configure(EntityTypeBuilder<RolPermisoAutorizacion> builder)
    {
        builder.ToTable("roles_permisos");
        builder.HasKey(asignacion => new { asignacion.RolId, asignacion.PermisoId });
        builder.Property(asignacion => asignacion.RolId).HasColumnName("rol_id");
        builder.Property(asignacion => asignacion.PermisoId).HasColumnName("permiso_id");
        builder.HasData(
            new RolPermisoAutorizacion
            {
                RolId = CatalogoAutorizacionIds.RolAdministrador,
                PermisoId = CatalogoAutorizacionIds.PermisoPedidos
            },
            new RolPermisoAutorizacion
            {
                RolId = CatalogoAutorizacionIds.RolAdministrador,
                PermisoId = CatalogoAutorizacionIds.PermisoAgentes
            },
            new RolPermisoAutorizacion
            {
                RolId = CatalogoAutorizacionIds.RolAdministrador,
                PermisoId = CatalogoAutorizacionIds.PermisoManufactura
            },
            new RolPermisoAutorizacion
            {
                RolId = CatalogoAutorizacionIds.RolAdministrador,
                PermisoId = CatalogoAutorizacionIds.PermisoRag
            },
            new RolPermisoAutorizacion
            {
                RolId = CatalogoAutorizacionIds.RolOperadorLogistica,
                PermisoId = CatalogoAutorizacionIds.PermisoPedidos
            });
    }
}
