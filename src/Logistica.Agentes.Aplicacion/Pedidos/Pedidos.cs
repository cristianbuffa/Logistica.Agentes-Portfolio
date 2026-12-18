using Logistica.Agentes.Dominio.Entregas;
using Logistica.Agentes.Dominio.Pedidos;

namespace Logistica.Agentes.Aplicacion.Pedidos;

public sealed class Pedidos(IPedidosRepositorio repositorio) : IPedidos
{
    public async Task<PedidoDto> CrearAsync(
        CrearPedidoCommand command,
        CancellationToken cancellationToken)
    {
        var pedido = new Pedido(
            command.Numero,
            command.Destinatario,
            command.DireccionDestino,
            command.FechaEstimadaEntrega,
            command.FechaCreacion);

        await repositorio.AgregarAsync(pedido, cancellationToken);
        await repositorio.GuardarCambiosAsync(cancellationToken);
        return Convertir(pedido);
    }

    public async Task<IReadOnlyList<PedidoDto>> ListarAsync(CancellationToken cancellationToken)
    {
        var pedidos = await repositorio.ListarAsync(cancellationToken);
        return pedidos.Select(Convertir).ToArray();
    }

    public async Task<IReadOnlyList<EntregaDemoradaDto>> ListarEntregasDemoradasAsync(
        DateTimeOffset fechaReferencia,
        CancellationToken cancellationToken)
    {
        var referenciaUtc = fechaReferencia.ToUniversalTime();
        var candidatos = await repositorio.ListarCandidatosDemoradosAsync(
            referenciaUtc,
            cancellationToken);

        return candidatos
            .Where(pedido => pedido.Entrega.EstaDemorada(referenciaUtc))
            .Select(pedido => new EntregaDemoradaDto(
                pedido.Id,
                pedido.Numero,
                pedido.Entrega.Id,
                pedido.Entrega.Estado,
                pedido.Entrega.FechaEstimadaEntrega,
                pedido.Entrega.Historial
                    .Select(cambio => new CambioEstadoEntregaDto(
                        cambio.EstadoAnterior,
                        cambio.EstadoNuevo,
                        cambio.FechaCambio))
                    .ToArray()))
            .ToArray();
    }

    public async Task<PedidoDto?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var pedido = await repositorio.ObtenerPorIdAsync(id, cancellationToken);
        return pedido is null ? null : Convertir(pedido);
    }

    public async Task<PedidoDto?> CambiarEstadoEntregaAsync(
        Guid pedidoId,
        EstadoEntrega estado,
        DateTimeOffset? fechaCambio,
        CancellationToken cancellationToken)
    {
        var pedido = await repositorio.ObtenerPorIdAsync(pedidoId, cancellationToken);
        if (pedido is null)
        {
            return null;
        }

        pedido.Entrega.CambiarEstado(estado, fechaCambio);
        await repositorio.GuardarCambiosAsync(cancellationToken);
        return Convertir(pedido);
    }

    public async Task<PedidoDto?> RegistrarEntregaAsync(
        Guid pedidoId,
        DateTimeOffset fechaEntregaReal,
        CancellationToken cancellationToken)
    {
        var pedido = await repositorio.ObtenerPorIdAsync(pedidoId, cancellationToken);
        if (pedido is null)
        {
            return null;
        }

        pedido.Entrega.RegistrarEntrega(fechaEntregaReal);
        await repositorio.GuardarCambiosAsync(cancellationToken);
        return Convertir(pedido);
    }

    private static PedidoDto Convertir(Pedido pedido) => new(
        pedido.Id,
        pedido.Numero,
        pedido.Destinatario,
        pedido.DireccionDestino,
        pedido.FechaCreacion,
        new EntregaDto(
            pedido.Entrega.Id,
            pedido.Entrega.Estado,
            pedido.Entrega.FechaEstimadaEntrega,
            pedido.Entrega.FechaEntregaReal,
            pedido.Entrega.Historial
                .Select(cambio => new CambioEstadoEntregaDto(
                    cambio.EstadoAnterior,
                    cambio.EstadoNuevo,
                    cambio.FechaCambio))
                .ToArray()));
}

public sealed record CrearPedidoCommand(
    string Numero,
    string Destinatario,
    string DireccionDestino,
    DateTimeOffset FechaEstimadaEntrega,
    DateTimeOffset? FechaCreacion = null);

public sealed record PedidoDto(
    Guid Id,
    string Numero,
    string Destinatario,
    string DireccionDestino,
    DateTimeOffset FechaCreacion,
    EntregaDto Entrega);

public sealed record EntregaDemoradaDto(
    Guid PedidoId,
    string NumeroPedido,
    Guid EntregaId,
    EstadoEntrega Estado,
    DateTimeOffset FechaEstimadaEntrega,
    IReadOnlyList<CambioEstadoEntregaDto> Historial);

public sealed record EntregaDto(
    Guid Id,
    EstadoEntrega Estado,
    DateTimeOffset FechaEstimadaEntrega,
    DateTimeOffset? FechaEntregaReal,
    IReadOnlyList<CambioEstadoEntregaDto> Historial);

public sealed record CambioEstadoEntregaDto(
    EstadoEntrega EstadoAnterior,
    EstadoEntrega EstadoNuevo,
    DateTimeOffset FechaCambio);