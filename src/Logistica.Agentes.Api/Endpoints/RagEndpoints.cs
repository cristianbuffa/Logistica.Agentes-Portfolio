using Logistica.Agentes.Rag;
using Logistica.Agentes.Api.Autenticacion;

namespace Logistica.Agentes.Api.Endpoints;

public static class RagEndpoints
{
    public static IEndpointRouteBuilder MapRagEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(
                "/api/rag/documentos",
                async (
                    SolicitudIngestaRag solicitud,
                    IIngestorDocumentosRag ingestor,
                    CancellationToken cancellationToken) =>
                {
                    var resultado = await ingestor.IngresarAsync(
                        solicitud.NombreArchivo,
                        solicitud.Contenido,
                        cancellationToken);
                    return Results.Ok(resultado);
                })
            .WithName("IngresarDocumentoRag")
            .WithTags("RAG")
            .Produces<ResultadoIngestaRag>()
            .ProducesValidationProblem()
            .RequireAuthorization(PoliticasAutorizacion.Rag);

        endpoints.MapPost(
                "/api/rag/buscar",
                async (
                    SolicitudBusquedaRag solicitud,
                    IBuscadorRag buscador,
                    CancellationToken cancellationToken) =>
                {
                    var resultados = await buscador.BuscarAsync(
                        solicitud.Consulta,
                        cancellationToken);
                    return Results.Ok(resultados);
                })
            .WithName("BuscarDocumentosRag")
            .WithTags("RAG")
            .Produces<IReadOnlyList<ResultadoBusquedaRag>>()
            .ProducesValidationProblem()
            .RequireAuthorization(PoliticasAutorizacion.Rag);

        return endpoints;
    }
}

public sealed record SolicitudIngestaRag(string NombreArchivo, string Contenido);

public sealed record SolicitudBusquedaRag(string Consulta);
