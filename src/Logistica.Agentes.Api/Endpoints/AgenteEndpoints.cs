using Logistica.Agentes.Api.Conversaciones;
using Logistica.Agentes.Api.Autenticacion;
using Logistica.Agentes.IA;
using Logistica.Agentes.Rag;

namespace Logistica.Agentes.Api.Endpoints;

public static class AgenteEndpoints
{
    private const int MaximoCaracteresMensaje = 2000;
    private const int MaximoMensajesHistorial = 20;
    private static readonly IReadOnlyList<AgenteDisponible> AgentesDisponibles =
    [
        new("logistica", "Agente Logístico"),
        new("manufactura", "Agente de Manufactura")
    ];

    public static IEndpointRouteBuilder MapAgenteEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/agentes", () => Results.Ok(AgentesDisponibles))
            .WithName("ListarAgentesDisponibles")
            .WithTags("Agentes")
            .Produces<IReadOnlyList<AgenteDisponible>>()
            .RequireAuthorization(PoliticasAutorizacion.Agentes);

        endpoints.MapPost("/api/agente/chat", (
            SolicitudChatAgente solicitud,
            IAgenteLogistico agente,
            IBuscadorRag buscador,
            CancellationToken cancellationToken) =>
            ChatAsync(
                solicitud,
                (mensaje, contexto, token) =>
                    agente.ResponderAsync(mensaje, [], contexto, token),
                buscador,
                cancellationToken))
            .WithName("ConsultarAgenteLogistico")
            .WithTags("Agente")
            .Produces<RespuestaChatAgente>()
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesValidationProblem()
            .RequireAuthorization(PoliticasAutorizacion.Agentes);

        endpoints.MapPost("/api/conversaciones", (
            SolicitudCrearConversacion solicitud,
            ConversacionStore conversaciones) =>
            CrearConversacion(solicitud, conversaciones))
            .WithName("CrearConversacion")
            .WithTags("Agentes")
            .Produces<ConversacionCreada>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesValidationProblem()
            .RequireAuthorization(PoliticasAutorizacion.Agentes);

        endpoints.MapPost("/api/conversaciones/{conversacionId:guid}/mensajes", (
            Guid conversacionId,
            SolicitudMensajeConversacional solicitud,
            ConversacionStore conversaciones,
            IAgenteLogistico agenteLogistico,
            IAgenteManufactura agenteManufactura,
            IBuscadorRag buscador,
            CancellationToken cancellationToken) =>
            EnviarMensajeAsync(
                conversacionId,
                solicitud,
                conversaciones,
                agenteLogistico,
                agenteManufactura,
                buscador,
                cancellationToken))
            .WithName("EnviarMensajeConversacional")
            .WithTags("Agentes")
            .Produces<RespuestaChatAgente>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesValidationProblem()
            .RequireAuthorization(PoliticasAutorizacion.Agentes);

        endpoints.MapPost("/api/agentes/logistica/chat", (
            SolicitudChatAgente solicitud,
            IAgenteLogistico agente,
            IBuscadorRag buscador,
            CancellationToken cancellationToken) =>
            ChatAsync(
                solicitud,
                (mensaje, contexto, token) =>
                    agente.ResponderAsync(mensaje, [], contexto, token),
                buscador,
                cancellationToken))
            .WithName("ConsultarAgenteLogisticoPorRuta")
            .WithTags("Agentes")
            .Produces<RespuestaChatAgente>()
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesValidationProblem()
            .RequireAuthorization(PoliticasAutorizacion.Agentes);

        endpoints.MapPost("/api/agentes/manufactura/chat", (
            SolicitudChatAgente solicitud,
            IAgenteManufactura agente,
            IBuscadorRag buscador,
            CancellationToken cancellationToken) =>
            ChatAsync(
                solicitud,
                (mensaje, contexto, token) =>
                    agente.ResponderAsync(mensaje, [], contexto, token),
                buscador,
                cancellationToken))
            .WithName("ConsultarAgenteManufactura")
            .WithTags("Agentes")
            .Produces<RespuestaChatAgente>()
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesValidationProblem()
            .RequireAuthorization(PoliticasAutorizacion.Agentes);

        return endpoints;
    }

    private static IResult CrearConversacion(
        SolicitudCrearConversacion solicitud,
        ConversacionStore conversaciones)
    {
        if (solicitud.AgenteId is not ("logistica" or "manufactura"))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["agenteId"] = ["Seleccione un agente disponible."]
            });
        }

        var conversacion = conversaciones.Crear(solicitud.AgenteId);
        if (conversacion is null)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Conversaciones no disponibles",
                detail: "Se alcanzó el límite de conversaciones activas. Intente más tarde.");
        }

        var nombreAgente = AgentesDisponibles
            .Single(agente => agente.Id == conversacion.AgenteId)
            .Nombre;
        return Results.Created(
            $"/api/conversaciones/{conversacion.Id}/mensajes",
            new ConversacionCreada(conversacion.Id, conversacion.AgenteId, nombreAgente));
    }

    private static async Task<IResult> EnviarMensajeAsync(
        Guid conversacionId,
        SolicitudMensajeConversacional solicitud,
        ConversacionStore conversaciones,
        IAgenteLogistico agenteLogistico,
        IAgenteManufactura agenteManufactura,
        IBuscadorRag buscador,
        CancellationToken cancellationToken)
    {
        var mensaje = solicitud.Mensaje;
        if (string.IsNullOrWhiteSpace(mensaje) ||
            mensaje.Length > MaximoCaracteresMensaje)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["mensaje"] = ["El mensaje es obligatorio y no puede superar los 2000 caracteres."]
            });
        }

        var conversacion = conversaciones.Obtener(conversacionId);
        if (conversacion is null)
        {
            return Results.NotFound();
        }

        await conversacion.Candado.WaitAsync(cancellationToken);
        try
        {
            Func<
                string,
                IReadOnlyList<AgentRuntimeMessage>,
                string?,
                CancellationToken,
                Task<string>> responder =
                conversacion.AgenteId switch
                {
                    "logistica" => agenteLogistico.ResponderAsync,
                    "manufactura" => agenteManufactura.ResponderAsync,
                    _ => throw new InvalidOperationException("La conversación contiene un agente no disponible.")
                };
            var historial = conversacion.Historial.ToArray();
            var resultados = await buscador.BuscarAsync(mensaje, cancellationToken);
            var contexto = FormateadorContextoRag.Formatear(resultados);
            var respuesta = await responder(mensaje, historial, contexto, cancellationToken);
            conversacion.Historial.Add(new AgentRuntimeMessage(AgentRuntimeRole.User, mensaje));
            conversacion.Historial.Add(new AgentRuntimeMessage(AgentRuntimeRole.Assistant, respuesta));
            if (conversacion.Historial.Count > MaximoMensajesHistorial)
            {
                conversacion.Historial.RemoveRange(
                    0,
                    conversacion.Historial.Count - MaximoMensajesHistorial);
            }

            return Results.Ok(new RespuestaChatAgente(respuesta));
        }
        finally
        {
            conversacion.Candado.Release();
        }
    }

    private static async Task<IResult> ChatAsync(
        SolicitudChatAgente solicitud,
        Func<string, string?, CancellationToken, Task<string>> responder,
        IBuscadorRag buscador,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(solicitud.Mensaje) || solicitud.Mensaje.Length > MaximoCaracteresMensaje)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["mensaje"] = ["El mensaje es obligatorio y no puede superar los 2000 caracteres."]
            });
        }

        var resultados = await buscador.BuscarAsync(solicitud.Mensaje, cancellationToken);
        var contexto = FormateadorContextoRag.Formatear(resultados);
        var respuesta = await responder(solicitud.Mensaje, contexto, cancellationToken);
        return Results.Ok(new RespuestaChatAgente(respuesta));
    }
}

public sealed record SolicitudChatAgente(string Mensaje);

public sealed record SolicitudCrearConversacion(string? AgenteId);

public sealed record SolicitudMensajeConversacional(string? Mensaje);

public sealed record AgenteDisponible(string Id, string Nombre);

public sealed record ConversacionCreada(Guid Id, string AgenteId, string Agente);

public sealed record RespuestaChatAgente(string Respuesta);
