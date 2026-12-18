using Logistica.Agentes.Aplicacion.Manufactura;
using Logistica.Agentes.Dominio.Manufactura.Materiales;
using Logistica.Agentes.Dominio.Manufactura.OrdenesProduccion;
using Logistica.Agentes.Dominio.Manufactura.Productos;
using Microsoft.EntityFrameworkCore;

namespace Logistica.Agentes.Infraestructura.Persistencia;

internal sealed class ManufacturaRepositorio(LogisticaDbContext contexto) : IManufacturaRepositorio
{
    public async Task AgregarAsync(Material material, CancellationToken cancellationToken) =>
        await contexto.Materiales.AddAsync(material, cancellationToken);

    public async Task AgregarAsync(Producto producto, CancellationToken cancellationToken) =>
        await contexto.Productos.AddAsync(producto, cancellationToken);

    public async Task AgregarAsync(
        OrdenProduccion orden,
        CancellationToken cancellationToken) =>
        await contexto.OrdenesProduccion.AddAsync(orden, cancellationToken);

    public async Task<IReadOnlyList<Material>> ListarMaterialesAsync(
        CancellationToken cancellationToken) =>
        await contexto.Materiales
            .OrderBy(material => material.Codigo)
            .ToListAsync(cancellationToken);

    public Task<Material?> ObtenerMaterialAsync(Guid id, CancellationToken cancellationToken) =>
        contexto.Materiales.SingleOrDefaultAsync(material => material.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Material>> ObtenerMaterialesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await contexto.Materiales
            .Where(material => ids.Contains(material.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Producto>> ListarProductosAsync(
        CancellationToken cancellationToken) =>
        await contexto.Productos
            .Include(producto => producto.Materiales)
            .OrderBy(producto => producto.Codigo)
            .ToListAsync(cancellationToken);

    public Task<Producto?> ObtenerProductoAsync(Guid id, CancellationToken cancellationToken) =>
        contexto.Productos
            .Include(producto => producto.Materiales)
            .SingleOrDefaultAsync(producto => producto.Id == id, cancellationToken);

    public async Task<IReadOnlyList<OrdenProduccion>> ListarOrdenesAsync(
        CancellationToken cancellationToken) =>
        await contexto.OrdenesProduccion
            .OrderBy(orden => orden.Numero)
            .ToListAsync(cancellationToken);

    public Task<OrdenProduccion?> ObtenerOrdenAsync(Guid id, CancellationToken cancellationToken) =>
        contexto.OrdenesProduccion.SingleOrDefaultAsync(orden => orden.Id == id, cancellationToken);

    public Task GuardarCambiosAsync(CancellationToken cancellationToken) =>
        contexto.SaveChangesAsync(cancellationToken);
}
