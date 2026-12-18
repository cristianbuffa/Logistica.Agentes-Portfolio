using Logistica.Agentes.Aplicacion.Pedidos;
using Logistica.Agentes.Api.Autenticacion;
using Logistica.Agentes.Dominio.Entregas;

namespace Logistica.Agentes.Api.Endpoints;

public static class PedidosEndpoints
{
    public static IEndpointRouteBuilder MapLogisticaEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var pedidos = endpoints.MapGroup("/api/pedidos")
            .WithTags("Pedidos")
            .RequireAuthorization(PoliticasAutorizacion.Pedidos);

        pedidos.MapPost("", async (
            CrearPedidoRequest request,
            IPedidos servicio,
            CancellationToken cancellationToken) =>
        {
            var creado = await servicio.CrearAsync(
                new CrearPedidoCommand(
                    request.Numero,
                    request.Destinatario,
                    request.DireccionDestino,
                    request.FechaEstimadaEntrega,
                    request.FechaCreacion),
                cancellationToken);

            return Results.Created($"/api/pedidos/{creado.Id}", creado);
        })
            .WithName("CrearPedido")
            .Produces<PedidoDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        pedidos.MapGet("", async (IPedidos servicio, CancellationToken cancellationToken) =>
                Results.Ok(await servicio.ListarAsync(cancellationToken)))
            .WithName("ListarPedidos")
            .Produces<IReadOnlyList<PedidoDto>>();

        pedidos.MapGet("/{id:guid}", async (
            Guid id,
            IPedidos servicio,
            CancellationToken cancellationToken) =>
        {
            var pedido = await servicio.ObtenerPorIdAsync(id, cancellationToken);
            return pedido is null ? Results.NotFound() : Results.Ok(pedido);
        })
            .WithName("ObtenerPedido")
            .Produces<PedidoDto>()
            .Produces(StatusCodes.Status404NotFound);

        pedidos.MapPost("/{id:guid}/entrega/estado", async (
            Guid id,
            CambiarEstadoRequest request,
            IPedidos servicio,
            CancellationToken cancellationToken) =>
        {
            var actualizado = await servicio.CambiarEstadoEntregaAsync(
                id,
                request.Estado,
                request.FechaCambio,
                cancellationToken);

            return actualizado is null ? Results.NotFound() : Results.Ok(actualizado);
        })
            .WithName("CambiarEstadoEntrega")
            .Produces<PedidoDto>()
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        pedidos.MapPost("/{id:guid}/entrega/registrar", async (
            Guid id,
            RegistrarEntregaRequest request,
            IPedidos servicio,
            CancellationToken cancellationToken) =>
        {
            var actualizado = await servicio.RegistrarEntregaAsync(
                id,
                request.FechaEntregaReal,
                cancellationToken);

            return actualizado is null ? Results.NotFound() : Results.Ok(actualizado);
        })
            .WithName("RegistrarEntrega")
            .Produces<PedidoDto>()
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        endpoints.MapGet("/api/entregas/demoradas", async (
            DateTimeOffset fechaReferencia,
            IPedidos servicio,
            CancellationToken cancellationToken) =>
                Results.Ok(await servicio.ListarEntregasDemoradasAsync(
                    fechaReferencia,
                    cancellationToken)))
            .WithName("ListarEntregasDemoradas")
            .WithTags("Entregas")
            .Produces<IReadOnlyList<EntregaDemoradaDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PoliticasAutorizacion.Pedidos);

        return endpoints;
    }
}

public sealed record CrearPedidoRequest(
    string Numero,
    string Destinatario,
    string DireccionDestino,
    DateTimeOffset FechaEstimadaEntrega,
    DateTimeOffset? FechaCreacion = null);

public sealed record CambiarEstadoRequest(EstadoEntrega Estado, DateTimeOffset? FechaCambio = null);

public sealed record RegistrarEntregaRequest(DateTimeOffset FechaEntregaReal);