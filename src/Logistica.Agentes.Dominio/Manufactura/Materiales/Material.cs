namespace Logistica.Agentes.Dominio.Manufactura.Materiales;

public sealed class Material
{
    public Guid Id { get; private set; }
    public string Codigo { get; private set; }
    public string Nombre { get; private set; }
    public string UnidadMedida { get; private set; }
    public decimal StockDisponible { get; private set; }

    public Material(
        Guid id,
        string codigo,
        string nombre,
        string unidadMedida,
        decimal stockDisponible)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            throw new ArgumentException("El código es obligatorio.", nameof(codigo));

        if (string.IsNullOrWhiteSpace(nombre))
            throw new ArgumentException("El nombre es obligatorio.", nameof(nombre));

        if (string.IsNullOrWhiteSpace(unidadMedida))
            throw new ArgumentException("La unidad de medida es obligatoria.", nameof(unidadMedida));

        if (stockDisponible < 0)
            throw new ArgumentOutOfRangeException(nameof(stockDisponible));

        Id = id;
        Codigo = codigo;
        Nombre = nombre;
        UnidadMedida = unidadMedida;
        StockDisponible = stockDisponible;
    }

    public void ActualizarStock(decimal stockDisponible)
    {
        if (stockDisponible < 0)
            throw new ArgumentOutOfRangeException(nameof(stockDisponible));

        StockDisponible = stockDisponible;
    }
}