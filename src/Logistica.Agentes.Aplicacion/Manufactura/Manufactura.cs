using Logistica.Agentes.Dominio;
using Logistica.Agentes.Dominio.Manufactura.Materiales;
using Logistica.Agentes.Dominio.Manufactura.OrdenesProduccion;
using Logistica.Agentes.Dominio.Manufactura.Productos;

namespace Logistica.Agentes.Aplicacion.Manufactura;

public sealed class Manufactura(IManufacturaRepositorio repositorio) : IManufactura
{
    public async Task<MaterialDto> CrearMaterialAsync(
        CrearMaterialCommand command,
        CancellationToken cancellationToken)
    {
        var material = new Material(
            Guid.NewGuid(),
            command.Codigo,
            command.Nombre,
            command.UnidadMedida,
            command.StockDisponible);

        await repositorio.AgregarAsync(material, cancellationToken);
        await repositorio.GuardarCambiosAsync(cancellationToken);
        return Convertir(material);
    }

    public async Task<IReadOnlyList<MaterialDto>> ListarMaterialesAsync(
        CancellationToken cancellationToken) =>
        (await repositorio.ListarMaterialesAsync(cancellationToken))
            .Select(Convertir)
            .ToArray();

    public async Task<MaterialDto?> ObtenerMaterialAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var material = await repositorio.ObtenerMaterialAsync(id, cancellationToken);
        return material is null ? null : Convertir(material);
    }

    public async Task<MaterialDto?> ActualizarStockAsync(
        Guid id,
        decimal stockDisponible,
        CancellationToken cancellationToken)
    {
        var material = await repositorio.ObtenerMaterialAsync(id, cancellationToken);
        if (material is null)
        {
            return null;
        }

        material.ActualizarStock(stockDisponible);
        await repositorio.GuardarCambiosAsync(cancellationToken);
        return Convertir(material);
    }

    public async Task<ProductoDto> CrearProductoAsync(
        CrearProductoCommand command,
        CancellationToken cancellationToken)
    {
        var idsMateriales = command.Materiales.Select(item => item.MaterialId).ToArray();
        if (idsMateriales.Distinct().Count() != idsMateriales.Length)
        {
            throw new ExcepcionDominio("Un material no puede repetirse en la composición del producto.");
        }

        var materiales = await repositorio.ObtenerMaterialesAsync(
            idsMateriales.Distinct().ToArray(),
            cancellationToken);
        if (materiales.Count != idsMateriales.Distinct().Count())
        {
            throw new ExcepcionDominio("Uno o más materiales de la composición no existen.");
        }

        var producto = new Producto(
            Guid.NewGuid(),
            command.Codigo,
            command.Nombre,
            command.Descripcion,
            command.Materiales.Select(item => new MaterialRequerido(item.MaterialId, item.Cantidad)));

        await repositorio.AgregarAsync(producto, cancellationToken);
        await repositorio.GuardarCambiosAsync(cancellationToken);
        return Convertir(producto, materiales);
    }

    public async Task<IReadOnlyList<ProductoDto>> ListarProductosAsync(
        CancellationToken cancellationToken)
    {
        var productos = await repositorio.ListarProductosAsync(cancellationToken);
        var materiales = await ObtenerMaterialesDeProductosAsync(productos, cancellationToken);
        return productos.Select(producto => Convertir(producto, materiales)).ToArray();
    }

    public async Task<ProductoDto?> ObtenerProductoAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var producto = await repositorio.ObtenerProductoAsync(id, cancellationToken);
        if (producto is null)
        {
            return null;
        }

        var materiales = await ObtenerMaterialesDeProductosAsync([producto], cancellationToken);
        return Convertir(producto, materiales);
    }

    public async Task<OrdenProduccionDto> CrearOrdenAsync(
        CrearOrdenProduccionCommand command,
        CancellationToken cancellationToken)
    {
        if (await repositorio.ObtenerProductoAsync(command.ProductoId, cancellationToken) is null)
        {
            throw new ExcepcionDominio("El producto indicado no existe.");
        }

        var orden = new OrdenProduccion(
            Guid.NewGuid(),
            command.Numero,
            command.ProductoId,
            command.Cantidad,
            EstadoOrdenProduccion.Planificada,
            command.FechaInicio ?? DateOnly.FromDateTime(DateTime.UtcNow),
            command.FechaFinEstimada);

        await repositorio.AgregarAsync(orden, cancellationToken);
        await repositorio.GuardarCambiosAsync(cancellationToken);
        return Convertir(orden);
    }

    public async Task<IReadOnlyList<OrdenProduccionDto>> ListarOrdenesAsync(
        CancellationToken cancellationToken) =>
        (await repositorio.ListarOrdenesAsync(cancellationToken))
            .Select(Convertir)
            .ToArray();

    public async Task<OrdenProduccionDto?> ObtenerOrdenAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var orden = await repositorio.ObtenerOrdenAsync(id, cancellationToken);
        return orden is null ? null : Convertir(orden);
    }

    public async Task<OrdenProduccionDto?> CambiarEstadoOrdenAsync(
        Guid id,
        EstadoOrdenProduccion estado,
        CancellationToken cancellationToken)
    {
        var orden = await repositorio.ObtenerOrdenAsync(id, cancellationToken);
        if (orden is null)
        {
            return null;
        }

        orden.CambiarEstado(estado);
        await repositorio.GuardarCambiosAsync(cancellationToken);
        return Convertir(orden);
    }

    public async Task<DisponibilidadOrdenDto?> AnalizarDisponibilidadAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var orden = await repositorio.ObtenerOrdenAsync(id, cancellationToken);
        if (orden is null)
        {
            return null;
        }

        var producto = await repositorio.ObtenerProductoAsync(orden.ProductoId, cancellationToken)
            ?? throw new InvalidOperationException("La orden tiene un producto que no existe.");
        var materiales = await ObtenerMaterialesDeProductosAsync([producto], cancellationToken);
        var disponibilidad = producto.Materiales.Select(requerido =>
        {
            var material = materiales[requerido.MaterialId];
            var cantidadRequerida = requerido.Cantidad * orden.Cantidad;
            var faltante = Math.Max(0, cantidadRequerida - material.StockDisponible);
            return new MaterialDisponibilidadDto(
                material.Id,
                material.Codigo,
                material.Nombre,
                material.UnidadMedida,
                cantidadRequerida,
                material.StockDisponible,
                faltante);
        }).ToArray();

        return new DisponibilidadOrdenDto(
            orden.Id,
            orden.Numero,
            orden.Cantidad,
            disponibilidad,
            disponibilidad.All(material => material.Faltante == 0));
    }

    private async Task<IReadOnlyDictionary<Guid, MaterialDto>> ObtenerMaterialesDeProductosAsync(
        IReadOnlyList<Producto> productos,
        CancellationToken cancellationToken)
    {
        var ids = productos
            .SelectMany(producto => producto.Materiales)
            .Select(material => material.MaterialId)
            .Distinct()
            .ToArray();
        var materiales = await repositorio.ObtenerMaterialesAsync(ids, cancellationToken);
        return materiales.ToDictionary(material => material.Id, Convertir);
    }

    private static MaterialDto Convertir(Material material) => new(
        material.Id,
        material.Codigo,
        material.Nombre,
        material.UnidadMedida,
        material.StockDisponible);

    private static ProductoDto Convertir(
        Producto producto,
        IReadOnlyDictionary<Guid, MaterialDto> materiales) =>
        new(
            producto.Id,
            producto.Codigo,
            producto.Nombre,
            producto.Descripcion,
            producto.Materiales.Select(requerido =>
            {
                var material = materiales[requerido.MaterialId];
                return new MaterialRequeridoDto(
                    material.Id,
                    material.Codigo,
                    material.Nombre,
                    material.UnidadMedida,
                    requerido.Cantidad);
            }).ToArray());

    private static ProductoDto Convertir(
        Producto producto,
        IReadOnlyList<Material> materiales) =>
        Convertir(producto, materiales.ToDictionary(material => material.Id, Convertir));

    private static OrdenProduccionDto Convertir(OrdenProduccion orden) => new(
        orden.Id,
        orden.Numero,
        orden.ProductoId,
        orden.Cantidad,
        orden.Estado,
        orden.FechaInicio,
        orden.FechaFinEstimada);
}

public sealed record CrearMaterialCommand(
    string Codigo,
    string Nombre,
    string UnidadMedida,
    decimal StockDisponible);

public sealed record MaterialDto(
    Guid Id,
    string Codigo,
    string Nombre,
    string UnidadMedida,
    decimal StockDisponible);

public sealed record CrearMaterialRequeridoCommand(Guid MaterialId, decimal Cantidad);

public sealed record CrearProductoCommand(
    string Codigo,
    string Nombre,
    string Descripcion,
    IReadOnlyList<CrearMaterialRequeridoCommand> Materiales);

public sealed record MaterialRequeridoDto(
    Guid MaterialId,
    string Codigo,
    string Nombre,
    string UnidadMedida,
    decimal Cantidad);

public sealed record ProductoDto(
    Guid Id,
    string Codigo,
    string Nombre,
    string Descripcion,
    IReadOnlyList<MaterialRequeridoDto> Materiales);

public sealed record CrearOrdenProduccionCommand(
    string Numero,
    Guid ProductoId,
    int Cantidad,
    DateOnly? FechaInicio,
    DateOnly? FechaFinEstimada);

public sealed record OrdenProduccionDto(
    Guid Id,
    string Numero,
    Guid ProductoId,
    int Cantidad,
    EstadoOrdenProduccion Estado,
    DateOnly FechaInicio,
    DateOnly? FechaFinEstimada);

public sealed record MaterialDisponibilidadDto(
    Guid MaterialId,
    string Codigo,
    string Nombre,
    string UnidadMedida,
    decimal CantidadRequerida,
    decimal StockDisponible,
    decimal Faltante);

public sealed record DisponibilidadOrdenDto(
    Guid OrdenId,
    string NumeroOrden,
    int Cantidad,
    IReadOnlyList<MaterialDisponibilidadDto> Materiales,
    bool Disponible);
