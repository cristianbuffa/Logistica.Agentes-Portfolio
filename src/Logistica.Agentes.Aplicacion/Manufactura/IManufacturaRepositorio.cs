using Logistica.Agentes.Dominio.Manufactura.Materiales;
using Logistica.Agentes.Dominio.Manufactura.OrdenesProduccion;
using Logistica.Agentes.Dominio.Manufactura.Productos;

namespace Logistica.Agentes.Aplicacion.Manufactura;

public interface IManufacturaRepositorio
{
    Task AgregarAsync(Material material, CancellationToken cancellationToken);

    Task AgregarAsync(Producto producto, CancellationToken cancellationToken);

    Task AgregarAsync(OrdenProduccion orden, CancellationToken cancellationToken);

    Task<IReadOnlyList<Material>> ListarMaterialesAsync(CancellationToken cancellationToken);

    Task<Material?> ObtenerMaterialAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Material>> ObtenerMaterialesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Producto>> ListarProductosAsync(CancellationToken cancellationToken);

    Task<Producto?> ObtenerProductoAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<OrdenProduccion>> ListarOrdenesAsync(CancellationToken cancellationToken);

    Task<OrdenProduccion?> ObtenerOrdenAsync(Guid id, CancellationToken cancellationToken);

    Task GuardarCambiosAsync(CancellationToken cancellationToken);
}
