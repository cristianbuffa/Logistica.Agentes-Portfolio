namespace Logistica.Agentes.Dominio.Manufactura.Materiales;

public sealed class MaterialRequerido
{
    public Guid MaterialId { get; }
    public decimal Cantidad { get; }

    public MaterialRequerido(Guid materialId, decimal cantidad)
    {
        if (cantidad <= 0)
            throw new ArgumentOutOfRangeException(nameof(cantidad));

        MaterialId = materialId;
        Cantidad = cantidad;
    }
}