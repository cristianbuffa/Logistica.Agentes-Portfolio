namespace Logistica.Agentes.Rag;

public sealed class ConfiguracionRag
{
    public const int DimensionesEmbeddingIniciales = 768;

    public string ProveedorEmbeddings { get; set; } = "Gemini";

    public string ModeloEmbeddings { get; set; } = "gemini-embedding-2";

    public int DimensionesEmbeddings { get; set; } = DimensionesEmbeddingIniciales;

    public int MaxCaracteresFragmento { get; set; } = 3000;

    public int CaracteresSolapamiento { get; set; } = 300;

    public int MaxResultados { get; set; } = 5;

    public int MaxCaracteresDocumento { get; set; } = 1_000_000;

    public bool ConfiguracionValida() =>
        string.Equals(ProveedorEmbeddings, "Gemini", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(ModeloEmbeddings, "gemini-embedding-2", StringComparison.Ordinal) &&
        DimensionesEmbeddings == DimensionesEmbeddingIniciales &&
        MaxCaracteresFragmento > 0 &&
        CaracteresSolapamiento >= 0 &&
        CaracteresSolapamiento < MaxCaracteresFragmento &&
        MaxResultados is > 0 and <= 20 &&
        MaxCaracteresDocumento > 0;
}

public enum PropositoEmbeddingRag
{
    Documento,
    Consulta
}

public sealed class ErrorProveedorEmbeddingsRag(string message) : Exception(message)
{
}

public sealed record FragmentoRagIndexado(
    int Indice,
    string Contenido,
    float[] Embedding);

public sealed record ResultadoBusquedaRag(
    string NombreArchivo,
    int IndiceFragmento,
    string Contenido,
    double DistanciaCoseno);

public sealed record ResultadoIngestaRag(
    string NombreArchivo,
    int CantidadFragmentos,
    bool SinCambios);

public interface IProveedorEmbeddingsRag
{
    Task<float[]> GenerarAsync(
        string contenido,
        PropositoEmbeddingRag proposito,
        string? titulo,
        CancellationToken cancellationToken);
}

public interface IIngestorDocumentosRag
{
    Task<ResultadoIngestaRag> IngresarAsync(
        string nombreArchivo,
        string contenido,
        CancellationToken cancellationToken = default);
}

public interface IBuscadorRag
{
    Task<IReadOnlyList<ResultadoBusquedaRag>> BuscarAsync(
        string consulta,
        CancellationToken cancellationToken = default);
}

public interface IRepositorioRag
{
    Task<bool> TieneDocumentosAsync(CancellationToken cancellationToken);

    Task<string?> ObtenerHashDocumentoAsync(
        string nombreArchivo,
        CancellationToken cancellationToken);

    Task ReemplazarDocumentoAsync(
        string nombreArchivo,
        string formato,
        string hashContenido,
        IReadOnlyList<FragmentoRagIndexado> fragmentos,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ResultadoBusquedaRag>> BuscarAsync(
        float[] embeddingConsulta,
        int cantidad,
        CancellationToken cancellationToken);
}
