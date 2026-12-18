using Logistica.Agentes.Dominio.Entregas;
using Logistica.Agentes.Dominio.Pedidos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistica.Agentes.Infraestructura.Persistencia.Configuraciones;

internal sealed class PedidoConfiguration : IEntityTypeConfiguration<Pedido>
{
    public void Configure(EntityTypeBuilder<Pedido> builder)
    {
        builder.ToTable("pedidos");
        builder.HasKey(pedido => pedido.Id);
        builder.Property(pedido => pedido.Id).ValueGeneratedNever();
        builder.Property(pedido => pedido.Numero).IsRequired();
        builder.Property(pedido => pedido.Destinatario).IsRequired();
        builder.Property(pedido => pedido.DireccionDestino).IsRequired();
        builder.Ignore(pedido => pedido.FechaCreacion);

        builder.HasOne(pedido => pedido.Entrega)
            .WithOne()
            .HasForeignKey<Entrega>("PedidoId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(pedido => pedido.Entrega)
            .HasField("_entrega")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
