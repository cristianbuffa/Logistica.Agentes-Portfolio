namespace Logistica.Agentes.Infraestructura.Persistencia;

public sealed class DocumentoRag
{
    public Guid Id { get; set; }

    public string NombreArchivo { get; set; } = string.Empty;

    public string Formato { get; set; } = string.Empty;

    public string HashContenido { get; set; } = string.Empty;

    public DateTimeOffset FechaIndexacion { get; set; }

    public ICollection<FragmentoRag> Fragmentos { get; set; } = [];
}
