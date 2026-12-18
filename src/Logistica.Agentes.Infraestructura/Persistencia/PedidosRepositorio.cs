using Logistica.Agentes.Aplicacion.Pedidos;
using Logistica.Agentes.Dominio.Entregas;
using Logistica.Agentes.Dominio.Pedidos;
using Microsoft.EntityFrameworkCore;

namespace Logistica.Agentes.Infraestructura.Persistencia;

internal sealed class PedidosRepositorio(LogisticaDbContext contexto) : IPedidosRepositorio
{
    public async Task AgregarAsync(Pedido pedido, CancellationToken cancellationToken)
    {
        await contexto.Pedidos.AddAsync(pedido, cancellationToken);
    }

    public async Task<IReadOnlyList<Pedido>> ListarAsync(CancellationToken cancellationToken) =>
        await contexto.PedidosConHistorialOrdenado
            .OrderBy(pedido => pedido.Numero)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Pedido>> ListarCandidatosDemoradosAsync(
        DateTimeOffset fechaReferencia,
        CancellationToken cancellationToken) =>
        await contexto.PedidosCandidatosDemorados(fechaReferencia)
            .ToListAsync(cancellationToken);

    public Task<Pedido?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken) =>
        contexto.PedidosConHistorialOrdenado
            .SingleOrDefaultAsync(pedido => pedido.Id == id, cancellationToken);

    public Task GuardarCambiosAsync(CancellationToken cancellationToken) =>
        contexto.SaveChangesAsync(cancellationToken);
}