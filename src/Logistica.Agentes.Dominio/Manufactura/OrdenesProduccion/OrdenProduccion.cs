namespace Logistica.Agentes.Dominio.Manufactura.OrdenesProduccion;

public sealed class OrdenProduccion
{
    public Guid Id { get; private set; }
    public string Numero { get; private set; }
    public Guid ProductoId { get; private set; }
    public int Cantidad { get; private set; }
    public EstadoOrdenProduccion Estado { get; private set; }
    public DateOnly FechaInicio { get; private set; }
    public DateOnly? FechaFinEstimada { get; private set; }

    public OrdenProduccion(
        Guid id,
        string numero,
        Guid productoId,
        int cantidad,
        EstadoOrdenProduccion estado,
        DateOnly fechaInicio,
        DateOnly? fechaFinEstimada)
    {
        if (string.IsNullOrWhiteSpace(numero))
            throw new ArgumentException("El número es obligatorio.", nameof(numero));

        if (cantidad <= 0)
            throw new ArgumentOutOfRangeException(nameof(cantidad));

        if (!Enum.IsDefined(estado))
            throw new ArgumentOutOfRangeException(nameof(estado));

        Id = id;
        Numero = numero;
        ProductoId = productoId;
        Cantidad = cantidad;
        Estado = estado;
        FechaInicio = fechaInicio;
        FechaFinEstimada = fechaFinEstimada;
    }

    public void CambiarEstado(EstadoOrdenProduccion estado)
    {
        if (!Enum.IsDefined(estado))
            throw new ArgumentOutOfRangeException(nameof(estado));

        Estado = estado;
    }
}