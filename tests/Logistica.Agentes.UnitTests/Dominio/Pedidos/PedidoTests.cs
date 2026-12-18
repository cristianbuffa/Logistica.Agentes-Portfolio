using Logistica.Agentes.Dominio.Entregas;
using Logistica.Agentes.Dominio.Pedidos;

namespace Logistica.Agentes.UnitTests.Dominio.Pedidos;

public sealed class PedidoTests
{
    [Fact]
    public void CrearPedido_AsociaUnaEntregaPendiente()
    {
        var fechaCreacion = DateTimeOffset.UtcNow.AddDays(-1);
        var fechaEstimada = fechaCreacion.AddDays(6);

        var pedido = new Pedido(
            "PED-2026-001",
            "Ana Pérez",
            "Av. Siempre Viva 123",
            fechaEstimada,
            fechaCreacion);

        Assert.NotEqual(Guid.Empty, pedido.Id);
        Assert.Equal("PED-2026-001", pedido.Numero);
        Assert.Equal(fechaCreacion, pedido.FechaCreacion);
        Assert.Equal("Ana Pérez", pedido.Destinatario);
        Assert.Equal("Av. Siempre Viva 123", pedido.DireccionDestino);
        Assert.NotNull(pedido.Entrega);
        Assert.Equal(EstadoEntrega.Pendiente, pedido.Entrega.Estado);
        Assert.Equal(fechaEstimada, pedido.Entrega.FechaEstimadaEntrega);
    }

    [Fact]
    public void CrearPedido_NormalizaFechasConDistintosOffsetsAUtc()
    {
        var fechaCreacionUtc = new DateTimeOffset(2026, 10, 14, 12, 0, 0, TimeSpan.Zero);
        var fechaEstimadaUtc = fechaCreacionUtc.AddHours(1);
        var fechaCreacionLocal = fechaCreacionUtc.ToOffset(TimeSpan.FromHours(-3));
        var fechaEstimadaLocal = fechaEstimadaUtc.ToOffset(TimeSpan.FromHours(5));

        var pedido = new Pedido(
            "PED-2026-002",
            "Ana Pérez",
            "Av. Siempre Viva 123",
            fechaEstimadaLocal,
            fechaCreacionLocal);

        Assert.Equal(fechaCreacionUtc, pedido.FechaCreacion);
        Assert.Equal(TimeSpan.Zero, pedido.FechaCreacion.Offset);
        Assert.Equal(fechaEstimadaUtc, pedido.Entrega.FechaEstimadaEntrega);
        Assert.Equal(TimeSpan.Zero, pedido.Entrega.FechaEstimadaEntrega.Offset);
    }

    [Fact]
    public void CrearPedido_FechaEstimadaIgualALaCreacion_AceptaElLimite()
    {
        var fechaCreacion = DateTimeOffset.UtcNow;

        var pedido = new Pedido(
            "PED-2026-004",
            "Ana Pérez",
            "Av. Siempre Viva 123",
            fechaCreacion,
            fechaCreacion);

        Assert.Equal(fechaCreacion, pedido.FechaCreacion);
        Assert.Equal(fechaCreacion, pedido.Entrega.FechaEstimadaEntrega);
    }

    [Fact]
    public void CrearPedido_FechaEstimadaAnteriorALaCreacion_LanzaExcepcionDeDominio()
    {
        var fechaCreacion = DateTimeOffset.UtcNow;

        var excepcion = Assert.Throws<Logistica.Agentes.Dominio.ExcepcionDominio>(
            () => new Pedido(
                "PED-2026-003",
                "Ana Pérez",
                "Av. Siempre Viva 123",
                fechaCreacion.AddTicks(-1),
                fechaCreacion));

        Assert.Contains("fecha estimada", excepcion.Message);
    }

    [Theory]
    [InlineData("", "Destinatario", "Dirección")]
    [InlineData("PED-1", " ", "Dirección")]
    [InlineData("PED-1", "Destinatario", "")]
    public void CrearPedido_SinDatosObligatorios_LanzaExcepcionDeDominio(
        string numero,
        string destinatario,
        string direccion)
    {
        Assert.Throws<Logistica.Agentes.Dominio.ExcepcionDominio>(
            () => new Pedido(
                numero,
                destinatario,
                direccion,
                DateTimeOffset.UtcNow));
    }
}
