using Logistica.Agentes.Dominio.Manufactura.Materiales;
using Logistica.Agentes.Dominio.Manufactura.OrdenesProduccion;
using Logistica.Agentes.Dominio.Manufactura.Productos;

namespace Logistica.Agentes.UnitTests.Dominio.Manufactura;

public sealed class ManufacturaTests
{
    [Fact]
    public void Material_RechazaStockNegativoYPermiteActualizarlo()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Material(Guid.NewGuid(), "MAT-1", "Acero", "kg", -1));

        var material = new Material(Guid.NewGuid(), "MAT-1", "Acero", "kg", 10);
        material.ActualizarStock(7.5m);

        Assert.Equal(7.5m, material.StockDisponible);
        Assert.Throws<ArgumentOutOfRangeException>(() => material.ActualizarStock(-1));
    }

    [Fact]
    public void Producto_ConservaSuComposicionYValidaCantidades()
    {
        var materialId = Guid.NewGuid();
        var requerido = new MaterialRequerido(materialId, 2.5m);
        var producto = new Producto(
            Guid.NewGuid(),
            "PROD-1",
            "Producto",
            "Descripción",
            [requerido]);

        Assert.Same(requerido, Assert.Single(producto.Materiales));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MaterialRequerido(materialId, 0));
        Assert.Throws<ArgumentException>(() =>
            new Producto(Guid.NewGuid(), "", "Producto", "Descripción"));
    }

    [Fact]
    public void OrdenProduccion_ValidaCantidadYSoloAceptaEstadosDeclarados()
    {
        var orden = new OrdenProduccion(
            Guid.NewGuid(),
            "OP-1",
            Guid.NewGuid(),
            3,
            EstadoOrdenProduccion.Planificada,
            new DateOnly(2026, 11, 26),
            null);

        orden.CambiarEstado(EstadoOrdenProduccion.EnProceso);

        Assert.Equal(EstadoOrdenProduccion.EnProceso, orden.Estado);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            orden.CambiarEstado((EstadoOrdenProduccion)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OrdenProduccion(
            Guid.NewGuid(),
            "OP-2",
            Guid.NewGuid(),
            0,
            EstadoOrdenProduccion.Planificada,
            new DateOnly(2026, 11, 26),
            null));
    }
}
