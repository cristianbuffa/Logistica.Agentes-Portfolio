namespace Logistica.Agentes.Dominio.Entregas;

public sealed record CambioEstadoEntrega(
    EstadoEntrega EstadoAnterior,
    EstadoEntrega EstadoNuevo,
    DateTimeOffset FechaCambio);
