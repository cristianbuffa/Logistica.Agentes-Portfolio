using Logistica.Agentes.Dominio.Manufactura.OrdenesProduccion;
using Logistica.Agentes.Dominio.Manufactura.Productos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistica.Agentes.Infraestructura.Persistencia.Configuraciones;

internal sealed class OrdenProduccionConfiguration : IEntityTypeConfiguration<OrdenProduccion>
{
    public void Configure(EntityTypeBuilder<OrdenProduccion> builder)
    {
        builder.ToTable("ordenes_produccion");
        builder.HasKey(orden => orden.Id);
        builder.Property(orden => orden.Id).ValueGeneratedNever();
        builder.Property(orden => orden.Numero).IsRequired();
        builder.Property(orden => orden.ProductoId).IsRequired();
        builder.Property(orden => orden.Cantidad).IsRequired();
        builder.Property(orden => orden.Estado)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(orden => orden.FechaInicio).HasColumnType("date").IsRequired();
        builder.Property(orden => orden.FechaFinEstimada).HasColumnType("date");

        builder.HasOne<Producto>()
            .WithMany()
            .HasForeignKey(orden => orden.ProductoId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
