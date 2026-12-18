using Logistica.Agentes.Dominio.Entregas;

namespace Logistica.Agentes.Aplicacion.Pedidos;

public interface IPedidos
{
    Task<PedidoDto> CrearAsync(CrearPedidoCommand command, CancellationToken cancellationToken);

    Task<IReadOnlyList<PedidoDto>> ListarAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<EntregaDemoradaDto>> ListarEntregasDemoradasAsync(
        DateTimeOffset fechaReferencia,
        CancellationToken cancellationToken);

    Task<PedidoDto?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken);

    Task<PedidoDto?> CambiarEstadoEntregaAsync(
        Guid pedidoId,
        EstadoEntrega estado,
        DateTimeOffset? fechaCambio,
        CancellationToken cancellationToken);

    Task<PedidoDto?> RegistrarEntregaAsync(
        Guid pedidoId,
        DateTimeOffset fechaEntregaReal,
        CancellationToken cancellationToken);
}