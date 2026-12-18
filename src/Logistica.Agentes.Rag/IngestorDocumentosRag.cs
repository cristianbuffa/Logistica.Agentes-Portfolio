using System.Security.Cryptography;
using System.Text;

namespace Logistica.Agentes.Rag;

public sealed class IngestorDocumentosRag(
    IRepositorioRag repositorio,
    IProveedorEmbeddingsRag proveedorEmbeddings,
    FragmentadorTextoRag fragmentador,
    ConfiguracionRag configuracion) : IIngestorDocumentosRag
{
    public async Task<ResultadoIngestaRag> IngresarAsync(
        string nombreArchivo,
        string contenido,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreArchivo);
        ArgumentException.ThrowIfNullOrWhiteSpace(contenido);

        nombreArchivo = NormalizarNombreArchivo(nombreArchivo);
        var extension = Path.GetExtension(nombreArchivo);
        if (!string.Equals(extension, ".txt", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(extension, ".md", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "Solo se admiten archivos TXT (.txt) y Markdown (.md).",
                nameof(nombreArchivo));
        }

        if (contenido.Length > configuracion.MaxCaracteresDocumento)
        {
            throw new ArgumentException(
                $"El documento supera el límite de {configuracion.MaxCaracteresDocumento} caracteres.",
                nameof(contenido));
        }

        var texto = contenido
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Trim();
        if (texto.Length == 0)
        {
            throw new ArgumentException("El documento no contiene texto.", nameof(contenido));
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
        var hashActual = await repositorio.ObtenerHashDocumentoAsync(
            nombreArchivo,
            cancellationToken);
        if (string.Equals(hash, hashActual, StringComparison.Ordinal))
        {
            return new ResultadoIngestaRag(nombreArchivo, 0, true);
        }

        var textosFragmentados = fragmentador.Fragmentar(
            texto,
            configuracion.MaxCaracteresFragmento,
            configuracion.CaracteresSolapamiento);
        var fragmentos = new List<FragmentoRagIndexado>(textosFragmentados.Count);
        for (var indice = 0; indice < textosFragmentados.Count; indice++)
        {
            var embedding = await proveedorEmbeddings.GenerarAsync(
                textosFragmentados[indice],
                PropositoEmbeddingRag.Documento,
                nombreArchivo,
                cancellationToken);
            ValidacionEmbeddingRag.Validar(embedding, configuracion.DimensionesEmbeddings);
            fragmentos.Add(new FragmentoRagIndexado(
                indice,
                textosFragmentados[indice],
                embedding));
        }

        await repositorio.ReemplazarDocumentoAsync(
            nombreArchivo,
            extension.ToLowerInvariant(),
            hash,
            fragmentos,
            cancellationToken);

        return new ResultadoIngestaRag(nombreArchivo, fragmentos.Count, false);
    }

    private static string NormalizarNombreArchivo(string nombreArchivo)
    {
        var nombreNormalizado = nombreArchivo.Replace('\\', '/');
        var separador = nombreNormalizado.LastIndexOf('/');
        if (separador >= 0)
        {
            nombreNormalizado = nombreNormalizado[(separador + 1)..];
        }

        if (string.IsNullOrWhiteSpace(nombreNormalizado) ||
            nombreNormalizado.Length > 255 ||
            nombreNormalizado.Any(char.IsControl))
        {
            throw new ArgumentException(
                "El nombre del documento debe tener entre 1 y 255 caracteres y no contener caracteres de control.",
                nameof(nombreArchivo));
        }

        return nombreNormalizado;
    }

}
