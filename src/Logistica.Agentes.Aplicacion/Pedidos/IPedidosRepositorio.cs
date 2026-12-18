using Logistica.Agentes.Dominio.Pedidos;

namespace Logistica.Agentes.Aplicacion.Pedidos;

public interface IPedidosRepositorio
{
    Task AgregarAsync(Pedido pedido, CancellationToken cancellationToken);

    Task<IReadOnlyList<Pedido>> ListarAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Pedido>> ListarCandidatosDemoradosAsync(
        DateTimeOffset fechaReferencia,
        CancellationToken cancellationToken);

    Task<Pedido?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken);

    Task GuardarCambiosAsync(CancellationToken cancellationToken);
}