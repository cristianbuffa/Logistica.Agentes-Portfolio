namespace Logistica.Agentes.Rag;

public sealed class BuscadorSemanticoRag(
    IRepositorioRag repositorio,
    IProveedorEmbeddingsRag proveedorEmbeddings,
    ConfiguracionRag configuracion) : IBuscadorRag
{
    public async Task<IReadOnlyList<ResultadoBusquedaRag>> BuscarAsync(
        string consulta,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(consulta);
        if (consulta.Length > 2000)
        {
            throw new ArgumentException(
                "La consulta no puede superar los 2000 caracteres.",
                nameof(consulta));
        }

        if (!await repositorio.TieneDocumentosAsync(cancellationToken))
        {
            return [];
        }

        var embedding = await proveedorEmbeddings.GenerarAsync(
            consulta.Trim(),
            PropositoEmbeddingRag.Consulta,
            null,
            cancellationToken);
        ValidacionEmbeddingRag.Validar(embedding, configuracion.DimensionesEmbeddings);

        return await repositorio.BuscarAsync(
            embedding,
            configuracion.MaxResultados,
            cancellationToken);
    }
}

public static class FormateadorContextoRag
{
    public static string? Formatear(IReadOnlyList<ResultadoBusquedaRag> resultados)
    {
        ArgumentNullException.ThrowIfNull(resultados);
        if (resultados.Count == 0)
        {
            return null;
        }

        var contexto = new System.Text.StringBuilder("Fragmentos documentales recuperados:");
        foreach (var resultado in resultados)
        {
            contexto.AppendLine();
            contexto.AppendLine();
            contexto.Append("[Fuente: ")
                .Append(resultado.NombreArchivo)
                .Append(", fragmento ")
                .Append(resultado.IndiceFragmento + 1)
                .AppendLine("]");
            contexto.Append(resultado.Contenido);
        }

        return contexto.ToString();
    }
}
