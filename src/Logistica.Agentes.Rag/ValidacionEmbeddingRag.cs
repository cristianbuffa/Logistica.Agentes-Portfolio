namespace Logistica.Agentes.Rag;

internal static class ValidacionEmbeddingRag
{
    public static void Validar(float[]? embedding, int dimensionesEsperadas)
    {
        if (embedding is null ||
            embedding.Length != dimensionesEsperadas ||
            embedding.Any(valor => !float.IsFinite(valor)))
        {
            throw new ErrorProveedorEmbeddingsRag(
                $"El proveedor de embeddings devolvió un vector inválido; se esperaban {dimensionesEsperadas} valores finitos.");
        }
    }
}
