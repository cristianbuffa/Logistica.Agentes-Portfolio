using Logistica.Agentes.Dominio.Entregas;

namespace Logistica.Agentes.Dominio.Pedidos;

public sealed class Pedido
{
    private Entrega _entrega = null!;

    private Pedido()
    {
    }

    public Pedido(
        string numero,
        string destinatario,
        string direccionDestino,
        DateTimeOffset fechaEstimadaEntrega,
        DateTimeOffset? fechaCreacion = null)
    {
        if (string.IsNullOrWhiteSpace(numero))
        {
            throw new ExcepcionDominio("El número de pedido es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(destinatario))
        {
            throw new ExcepcionDominio("El destinatario es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(direccionDestino))
        {
            throw new ExcepcionDominio("La dirección de destino es obligatoria.");
        }

        Id = Guid.NewGuid();
        Numero = numero;
        Destinatario = destinatario;
        DireccionDestino = direccionDestino;
        _entrega = new Entrega(
            (fechaCreacion ?? DateTimeOffset.UtcNow).ToUniversalTime(),
            fechaEstimadaEntrega);
    }

    public Guid Id { get; private set; }

    public string Numero { get; private set; } = null!;

    public DateTimeOffset FechaCreacion => Entrega.FechaCreacion;

    public string Destinatario { get; private set; } = null!;

    public string DireccionDestino { get; private set; } = null!;

    public Entrega Entrega => _entrega;
}
