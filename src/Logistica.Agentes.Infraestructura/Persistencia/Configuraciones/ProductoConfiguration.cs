using Logistica.Agentes.Dominio.Manufactura.Materiales;
using Logistica.Agentes.Dominio.Manufactura.Productos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistica.Agentes.Infraestructura.Persistencia.Configuraciones;

internal sealed class ProductoConfiguration : IEntityTypeConfiguration<Producto>
{
    public void Configure(EntityTypeBuilder<Producto> builder)
    {
        builder.ToTable("productos");
        builder.HasKey(producto => producto.Id);
        builder.Property(producto => producto.Id).ValueGeneratedNever();
        builder.Property(producto => producto.Codigo).IsRequired();
        builder.Property(producto => producto.Nombre).IsRequired();
        builder.Property(producto => producto.Descripcion).IsRequired();

        builder.OwnsMany(producto => producto.Materiales, materiales =>
        {
            materiales.ToTable("productos_materiales");
            materiales.WithOwner().HasForeignKey("ProductoId");
            materiales.Property<Guid>("ProductoId").IsRequired();
            materiales.HasKey("ProductoId", nameof(MaterialRequerido.MaterialId));
            materiales.Property(requerido => requerido.MaterialId).ValueGeneratedNever();
            materiales.Property(requerido => requerido.Cantidad).IsRequired();
            materiales.HasOne<Material>()
                .WithMany()
                .HasForeignKey(requerido => requerido.MaterialId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Navigation(producto => producto.Materiales)
            .HasField("_materiales")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
