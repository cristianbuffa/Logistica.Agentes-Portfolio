using Logistica.Agentes.Dominio.Entregas;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistica.Agentes.Infraestructura.Persistencia.Configuraciones;

internal sealed class EntregaConfiguration : IEntityTypeConfiguration<Entrega>
{
    public void Configure(EntityTypeBuilder<Entrega> builder)
    {
        builder.ToTable("entregas");
        builder.HasKey(entrega => entrega.Id);
        builder.Property(entrega => entrega.Id).ValueGeneratedNever();
        builder.Property(entrega => entrega.Estado)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(entrega => entrega.FechaEstimadaEntrega)
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(entrega => entrega.FechaEntregaReal)
            .HasColumnType("timestamp with time zone");
        builder.Property<DateTimeOffset>("FechaCreacion")
            .HasColumnName("fecha_creacion")
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property<Guid>("PedidoId")
            .HasColumnName("pedido_id")
            .IsRequired();

        builder.OwnsMany(entrega => entrega.Historial, historial =>
        {
            historial.ToTable("entregas_historial");
            historial.WithOwner().HasForeignKey("EntregaId");
            historial.Property<Guid>("EntregaId").HasColumnName("entrega_id");
            historial.Property<Guid>("Id").ValueGeneratedOnAdd();
            historial.Property<int>("Orden")
                .HasColumnName("orden")
                .ValueGeneratedNever();
            historial.HasKey("EntregaId", "Id");
            historial.HasIndex("EntregaId", "Orden").IsUnique();
            historial.Property(cambio => cambio.EstadoAnterior)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();
            historial.Property(cambio => cambio.EstadoNuevo)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();
            historial.Property(cambio => cambio.FechaCambio)
                .HasColumnType("timestamp with time zone")
                .IsRequired();
        });

        builder.Navigation(entrega => entrega.Historial)
            .HasField("_historial")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
