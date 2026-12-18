using Logistica.Agentes.Dominio.Manufactura.Materiales;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistica.Agentes.Infraestructura.Persistencia.Configuraciones;

internal sealed class MaterialConfiguration : IEntityTypeConfiguration<Material>
{
    public void Configure(EntityTypeBuilder<Material> builder)
    {
        builder.ToTable("materiales");
        builder.HasKey(material => material.Id);
        builder.Property(material => material.Id).ValueGeneratedNever();
        builder.Property(material => material.Codigo).IsRequired();
        builder.Property(material => material.Nombre).IsRequired();
        builder.Property(material => material.UnidadMedida).IsRequired();
        builder.Property(material => material.StockDisponible).IsRequired();
    }
}
