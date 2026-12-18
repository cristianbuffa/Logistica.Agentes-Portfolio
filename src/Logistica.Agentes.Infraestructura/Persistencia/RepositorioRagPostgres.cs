using Logistica.Agentes.Rag;
using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace Logistica.Agentes.Infraestructura.Persistencia;

public sealed class RepositorioRagPostgres(LogisticaDbContext dbContext) : IRepositorioRag
{
    public Task<bool> TieneDocumentosAsync(CancellationToken cancellationToken) =>
        dbContext.DocumentosRag.AnyAsync(cancellationToken);

    public Task<string?> ObtenerHashDocumentoAsync(
        string nombreArchivo,
        CancellationToken cancellationToken) =>
        dbContext.DocumentosRag
            .Where(documento => documento.NombreArchivo == nombreArchivo)
            .Select(documento => documento.HashContenido)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task ReemplazarDocumentoAsync(
        string nombreArchivo,
        string formato,
        string hashContenido,
        IReadOnlyList<FragmentoRagIndexado> fragmentos,
        CancellationToken cancellationToken)
    {
        await using var transaccion = await dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        var documento = await dbContext.DocumentosRag
            .SingleOrDefaultAsync(
                existente => existente.NombreArchivo == nombreArchivo,
                cancellationToken);

        if (documento is null)
        {
            documento = new DocumentoRag
            {
                Id = Guid.NewGuid(),
                NombreArchivo = nombreArchivo
            };
            dbContext.DocumentosRag.Add(documento);
        }
        else
        {
            await dbContext.FragmentosRag
                .Where(fragmento => fragmento.DocumentoId == documento.Id)
                .ExecuteDeleteAsync(cancellationToken);
        }

        documento.Formato = formato;
        documento.HashContenido = hashContenido;
        documento.FechaIndexacion = DateTimeOffset.UtcNow;

        dbContext.FragmentosRag.AddRange(fragmentos.Select(fragmento => new FragmentoRag
        {
            Id = Guid.NewGuid(),
            DocumentoId = documento.Id,
            Indice = fragmento.Indice,
            Contenido = fragmento.Contenido,
            Embedding = new Vector(fragmento.Embedding)
        }));

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ResultadoBusquedaRag>> BuscarAsync(
        float[] embeddingConsulta,
        int cantidad,
        CancellationToken cancellationToken)
    {
        var vectorConsulta = new Vector(embeddingConsulta);
        var resultados = await dbContext.FragmentosRag
            .OrderBy(fragmento => fragmento.Embedding.CosineDistance(vectorConsulta))
            .Take(cantidad)
            .Select(fragmento => new ResultadoBusquedaRag(
                fragmento.Documento.NombreArchivo,
                fragmento.Indice,
                fragmento.Contenido,
                fragmento.Embedding.CosineDistance(vectorConsulta)))
            .ToListAsync(cancellationToken);

        return resultados;
    }
}
