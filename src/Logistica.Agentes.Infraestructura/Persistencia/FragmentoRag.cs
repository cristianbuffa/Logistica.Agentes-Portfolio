using Pgvector;

namespace Logistica.Agentes.Infraestructura.Persistencia;

public sealed class FragmentoRag
{
    public Guid Id { get; set; }

    public Guid DocumentoId { get; set; }

    public int Indice { get; set; }

    public string Contenido { get; set; } = string.Empty;

    public Vector Embedding { get; set; } = new(Array.Empty<float>());

    public DocumentoRag Documento { get; set; } = null!;
}
