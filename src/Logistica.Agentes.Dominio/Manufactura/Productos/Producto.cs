using Logistica.Agentes.Dominio.Manufactura.Materiales;
      

namespace Logistica.Agentes.Dominio.Manufactura.Productos;

public sealed class Producto
{
    public Guid Id { get; private set; }
    public string Codigo { get; private set; }
    public string Nombre { get; private set; }
    public string Descripcion { get; private set; }

    private readonly List<MaterialRequerido> _materiales = [];

    public IReadOnlyCollection<MaterialRequerido> Materiales => _materiales.AsReadOnly();

    private Producto()
    {
        Codigo = string.Empty;
        Nombre = string.Empty;
        Descripcion = string.Empty;
    }

    public Producto(
        Guid id,
        string codigo,
        string nombre,
        string descripcion,
        IEnumerable<MaterialRequerido>? materiales = null)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            throw new ArgumentException("El código es obligatorio.", nameof(codigo));

        if (string.IsNullOrWhiteSpace(nombre))
            throw new ArgumentException("El nombre es obligatorio.", nameof(nombre));

        Id = id;
        Codigo = codigo;
        Nombre = nombre;
        Descripcion = descripcion;

        if (materiales is not null)
            _materiales.AddRange(materiales);
    }
}