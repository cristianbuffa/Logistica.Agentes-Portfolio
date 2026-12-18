namespace Logistica.Agentes.Dominio.Entregas;

public sealed class Entrega
{
    private readonly List<CambioEstadoEntrega> _historial = [];

    public Entrega(DateTimeOffset fechaCreacion, DateTimeOffset fechaEstimadaEntrega)
    {
        FechaCreacion = fechaCreacion.ToUniversalTime();
        FechaEstimadaEntrega = fechaEstimadaEntrega.ToUniversalTime();

        if (FechaEstimadaEntrega < FechaCreacion)
        {
            throw new ExcepcionDominio(
                "La fecha estimada de entrega no puede ser anterior a la fecha de creación del pedido.");
        }

        Id = Guid.NewGuid();
        Estado = EstadoEntrega.Pendiente;
    }

    public Guid Id { get; private set; }

    public EstadoEntrega Estado { get; private set; }

    public DateTimeOffset FechaEstimadaEntrega { get; private set; }

    public DateTimeOffset? FechaEntregaReal { get; private set; }

    internal DateTimeOffset FechaCreacion { get; private set; }

    public IReadOnlyList<CambioEstadoEntrega> Historial => _historial.AsReadOnly();

    public bool EstaDemorada(DateTimeOffset fechaReferencia)
    {
        var estadoElegible = Estado is
            EstadoEntrega.Pendiente or
            EstadoEntrega.Asignada or
            EstadoEntrega.EnTransito;

        return estadoElegible &&
            FechaEstimadaEntrega <= fechaReferencia.ToUniversalTime();
    }

    public void CambiarEstado(EstadoEntrega nuevoEstado, DateTimeOffset? fechaCambio = null)
    {
        if (!Enum.IsDefined(nuevoEstado))
        {
            throw new ExcepcionDominio($"El estado de entrega '{nuevoEstado}' no es válido.");
        }

        if (nuevoEstado == EstadoEntrega.Entregada)
        {
            throw new ExcepcionDominio(
                "Para registrar una entrega efectiva, utilice RegistrarEntrega con su fecha real.");
        }

        if (!EsTransicionPermitida(Estado, nuevoEstado))
        {
            throw new ExcepcionDominio(
                $"La transición de '{Estado}' a '{nuevoEstado}' no está permitida.");
        }

        var fechaDelCambio = (fechaCambio ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var estadoAnterior = Estado;

        _historial.Add(new CambioEstadoEntrega(estadoAnterior, nuevoEstado, fechaDelCambio));
        Estado = nuevoEstado;
    }

    public void RegistrarEntrega(DateTimeOffset fechaEntregaReal)
    {
        if (Estado != EstadoEntrega.EnTransito)
        {
            throw new ExcepcionDominio(
                $"No se puede registrar la entrega efectiva desde el estado '{Estado}'.");
        }

        if (FechaEntregaReal.HasValue)
        {
            throw new ExcepcionDominio("La fecha real de entrega ya fue registrada.");
        }

        var instanteActual = DateTimeOffset.UtcNow;
        var fechaRealUtc = fechaEntregaReal.ToUniversalTime();

        if (fechaRealUtc < FechaCreacion)
        {
            throw new ExcepcionDominio(
                "La fecha real de entrega no puede ser anterior a la fecha de creación del pedido.");
        }

        if (fechaRealUtc > instanteActual)
        {
            throw new ExcepcionDominio(
                "La fecha real de entrega no puede ser posterior al instante actual.");
        }

        var estadoAnterior = Estado;
        _historial.Add(new CambioEstadoEntrega(
            estadoAnterior,
            EstadoEntrega.Entregada,
            instanteActual));
        Estado = EstadoEntrega.Entregada;
        FechaEntregaReal = fechaRealUtc;
    }

    private static bool EsTransicionPermitida(EstadoEntrega estadoActual, EstadoEntrega nuevoEstado) =>
        (estadoActual, nuevoEstado) switch
        {
            (EstadoEntrega.Pendiente, EstadoEntrega.Asignada or EstadoEntrega.Cancelada) => true,
            (EstadoEntrega.Asignada, EstadoEntrega.EnTransito or EstadoEntrega.Cancelada) => true,
            _ => false
        };
}
