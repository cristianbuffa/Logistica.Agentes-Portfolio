using Logistica.Agentes.Aplicacion.Manufactura;
using Logistica.Agentes.Api.Autenticacion;
using Logistica.Agentes.Dominio.Manufactura.OrdenesProduccion;

namespace Logistica.Agentes.Api.Endpoints;

public static class ManufacturaEndpoints
{
    public static IEndpointRouteBuilder MapManufacturaEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var materiales = endpoints.MapGroup("/api/manufactura/materiales")
            .WithTags("Manufactura - Materiales")
            .RequireAuthorization(PoliticasAutorizacion.Manufactura);

        materiales.MapPost("", async (
            CrearMaterialRequest request,
            IManufactura manufactura,
            CancellationToken cancellationToken) =>
        {
            var creado = await manufactura.CrearMaterialAsync(
                new CrearMaterialCommand(
                    request.Codigo,
                    request.Nombre,
                    request.UnidadMedida,
                    request.StockDisponible),
                cancellationToken);
            return Results.Created($"/api/manufactura/materiales/{creado.Id}", creado);
        })
            .WithName("CrearMaterial")
            .Produces<MaterialDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        materiales.MapGet("", async (IManufactura manufactura, CancellationToken cancellationToken) =>
                Results.Ok(await manufactura.ListarMaterialesAsync(cancellationToken)))
            .WithName("ListarMateriales")
            .Produces<IReadOnlyList<MaterialDto>>();

        materiales.MapGet("/{id:guid}", async (
            Guid id,
            IManufactura manufactura,
            CancellationToken cancellationToken) =>
        {
            var material = await manufactura.ObtenerMaterialAsync(id, cancellationToken);
            return material is null ? Results.NotFound() : Results.Ok(material);
        })
            .WithName("ObtenerMaterial")
            .Produces<MaterialDto>()
            .Produces(StatusCodes.Status404NotFound);

        materiales.MapPut("/{id:guid}/stock", async (
            Guid id,
            ActualizarStockRequest request,
            IManufactura manufactura,
            CancellationToken cancellationToken) =>
        {
            var actualizado = await manufactura.ActualizarStockAsync(
                id,
                request.StockDisponible,
                cancellationToken);
            return actualizado is null ? Results.NotFound() : Results.Ok(actualizado);
        })
            .WithName("ActualizarStockMaterial")
            .Produces<MaterialDto>()
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        var productos = endpoints.MapGroup("/api/manufactura/productos")
            .WithTags("Manufactura - Productos")
            .RequireAuthorization(PoliticasAutorizacion.Manufactura);

        productos.MapPost("", async (
            CrearProductoRequest request,
            IManufactura manufactura,
            CancellationToken cancellationToken) =>
        {
            var creado = await manufactura.CrearProductoAsync(
                new CrearProductoCommand(
                    request.Codigo,
                    request.Nombre,
                    request.Descripcion ?? string.Empty,
                    request.Materiales?.Select(material =>
                        new CrearMaterialRequeridoCommand(material.MaterialId, material.Cantidad)).ToArray()
                        ?? []),
                cancellationToken);
            return Results.Created($"/api/manufactura/productos/{creado.Id}", creado);
        })
            .WithName("CrearProducto")
            .Produces<ProductoDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        productos.MapGet("", async (IManufactura manufactura, CancellationToken cancellationToken) =>
                Results.Ok(await manufactura.ListarProductosAsync(cancellationToken)))
            .WithName("ListarProductos")
            .Produces<IReadOnlyList<ProductoDto>>();

        productos.MapGet("/{id:guid}", async (
            Guid id,
            IManufactura manufactura,
            CancellationToken cancellationToken) =>
        {
            var producto = await manufactura.ObtenerProductoAsync(id, cancellationToken);
            return producto is null ? Results.NotFound() : Results.Ok(producto);
        })
            .WithName("ObtenerProducto")
            .Produces<ProductoDto>()
            .Produces(StatusCodes.Status404NotFound);

        var ordenes = endpoints.MapGroup("/api/manufactura/ordenes-produccion")
            .WithTags("Manufactura - Órdenes de producción")
            .RequireAuthorization(PoliticasAutorizacion.Manufactura);

        ordenes.MapPost("", async (
            CrearOrdenProduccionRequest request,
            IManufactura manufactura,
            CancellationToken cancellationToken) =>
        {
            var creado = await manufactura.CrearOrdenAsync(
                new CrearOrdenProduccionCommand(
                    request.Numero,
                    request.ProductoId,
                    request.Cantidad,
                    request.FechaInicio,
                    request.FechaFinEstimada),
                cancellationToken);
            return Results.Created($"/api/manufactura/ordenes-produccion/{creado.Id}", creado);
        })
            .WithName("CrearOrdenProduccion")
            .Produces<OrdenProduccionDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        ordenes.MapGet("", async (IManufactura manufactura, CancellationToken cancellationToken) =>
                Results.Ok(await manufactura.ListarOrdenesAsync(cancellationToken)))
            .WithName("ListarOrdenesProduccion")
            .Produces<IReadOnlyList<OrdenProduccionDto>>();

        ordenes.MapGet("/{id:guid}", async (
            Guid id,
            IManufactura manufactura,
            CancellationToken cancellationToken) =>
        {
            var orden = await manufactura.ObtenerOrdenAsync(id, cancellationToken);
            return orden is null ? Results.NotFound() : Results.Ok(orden);
        })
            .WithName("ObtenerOrdenProduccion")
            .Produces<OrdenProduccionDto>()
            .Produces(StatusCodes.Status404NotFound);

        ordenes.MapPut("/{id:guid}/estado", async (
            Guid id,
            CambiarEstadoOrdenRequest request,
            IManufactura manufactura,
            CancellationToken cancellationToken) =>
        {
            var actualizada = await manufactura.CambiarEstadoOrdenAsync(
                id,
                request.Estado,
                cancellationToken);
            return actualizada is null ? Results.NotFound() : Results.Ok(actualizada);
        })
            .WithName("CambiarEstadoOrdenProduccion")
            .Produces<OrdenProduccionDto>()
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        ordenes.MapGet("/{id:guid}/disponibilidad", async (
            Guid id,
            IManufactura manufactura,
            CancellationToken cancellationToken) =>
        {
            var disponibilidad = await manufactura.AnalizarDisponibilidadAsync(id, cancellationToken);
            return disponibilidad is null ? Results.NotFound() : Results.Ok(disponibilidad);
        })
            .WithName("AnalizarDisponibilidadOrdenProduccion")
            .Produces<DisponibilidadOrdenDto>()
            .Produces(StatusCodes.Status404NotFound);

        return endpoints;
    }
}

public sealed record CrearMaterialRequest(
    string Codigo,
    string Nombre,
    string UnidadMedida,
    decimal StockDisponible);

public sealed record ActualizarStockRequest(decimal StockDisponible);

public sealed record CrearMaterialRequeridoRequest(Guid MaterialId, decimal Cantidad);

public sealed record CrearProductoRequest(
    string Codigo,
    string Nombre,
    string? Descripcion = null,
    IReadOnlyList<CrearMaterialRequeridoRequest>? Materiales = null);

public sealed record CrearOrdenProduccionRequest(
    string Numero,
    Guid ProductoId,
    int Cantidad,
    DateOnly? FechaInicio = null,
    DateOnly? FechaFinEstimada = null);

public sealed record CambiarEstadoOrdenRequest(EstadoOrdenProduccion Estado);
