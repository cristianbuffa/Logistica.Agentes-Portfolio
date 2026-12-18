using Logistica.Agentes.Dominio.Manufactura.OrdenesProduccion;

namespace Logistica.Agentes.Aplicacion.Manufactura;

public interface IManufactura
{
    Task<MaterialDto> CrearMaterialAsync(
        CrearMaterialCommand command,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<MaterialDto>> ListarMaterialesAsync(CancellationToken cancellationToken);

    Task<MaterialDto?> ObtenerMaterialAsync(Guid id, CancellationToken cancellationToken);

    Task<MaterialDto?> ActualizarStockAsync(
        Guid id,
        decimal stockDisponible,
        CancellationToken cancellationToken);

    Task<ProductoDto> CrearProductoAsync(
        CrearProductoCommand command,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ProductoDto>> ListarProductosAsync(CancellationToken cancellationToken);

    Task<ProductoDto?> ObtenerProductoAsync(Guid id, CancellationToken cancellationToken);

    Task<OrdenProduccionDto> CrearOrdenAsync(
        CrearOrdenProduccionCommand command,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<OrdenProduccionDto>> ListarOrdenesAsync(CancellationToken cancellationToken);

    Task<OrdenProduccionDto?> ObtenerOrdenAsync(Guid id, CancellationToken cancellationToken);

    Task<OrdenProduccionDto?> CambiarEstadoOrdenAsync(
        Guid id,
        EstadoOrdenProduccion estado,
        CancellationToken cancellationToken);

    Task<DisponibilidadOrdenDto?> AnalizarDisponibilidadAsync(
        Guid id,
        CancellationToken cancellationToken);
}
