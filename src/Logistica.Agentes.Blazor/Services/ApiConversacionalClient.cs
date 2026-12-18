using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace Logistica.Agentes.Blazor.Services;

public sealed class ApiConversacionalClient(
    HttpClient httpClient,
    IConfiguration configuration)
{
    private readonly string? _username = configuration["Api:Username"];
    private readonly string? _password = configuration["Api:Password"];
    private readonly SemaphoreSlim _candadoToken = new(1, 1);
    private string? _accessToken;
    private DateTimeOffset _expiracionTokenUtc;

    public async Task<IReadOnlyList<AgenteDisponible>> ListarAgentesAsync(
        CancellationToken cancellationToken = default)
    {
        using var response = await EnviarAutenticadoAsync(
            HttpMethod.Get,
            "/api/agentes",
            null,
            cancellationToken);
        await ValidarRespuestaAsync(response, cancellationToken);
        return await LeerJsonAsync<AgenteDisponible[]>(response, cancellationToken);
    }

    public async Task<ConversacionCreada> CrearConversacionAsync(
        string agenteId,
        CancellationToken cancellationToken = default)
    {
        using var response = await EnviarAutenticadoAsync(
            HttpMethod.Post,
            "/api/conversaciones",
            new SolicitudCrearConversacion(agenteId),
            cancellationToken);
        await ValidarRespuestaAsync(response, cancellationToken);
        return await LeerJsonAsync<ConversacionCreada>(response, cancellationToken);
    }

    public async Task<RespuestaChat> EnviarMensajeAsync(
        Guid conversacionId,
        string mensaje,
        CancellationToken cancellationToken = default)
    {
        using var response = await EnviarAutenticadoAsync(
            HttpMethod.Post,
            $"/api/conversaciones/{conversacionId}/mensajes",
            new SolicitudMensaje(mensaje),
            cancellationToken);
        await ValidarRespuestaAsync(response, cancellationToken);
        return await LeerJsonAsync<RespuestaChat>(response, cancellationToken);
    }

    private async Task<HttpResponseMessage> EnviarAutenticadoAsync(
        HttpMethod metodo,
        string ruta,
        object? contenido,
        CancellationToken cancellationToken)
    {
        var token = await ObtenerTokenAsync(cancellationToken);
        using var solicitud = new HttpRequestMessage(metodo, ruta)
        {
            Content = contenido is null ? null : JsonContent.Create(contenido)
        };
        solicitud.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            token);

        return await httpClient.SendAsync(solicitud, cancellationToken);
    }

    private async Task<string> ObtenerTokenAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_username) || string.IsNullOrEmpty(_password))
        {
            throw new InvalidOperationException(
                "Configure Api:Username y Api:Password para que Blazor pueda autenticarse con la API.");
        }

        await _candadoToken.WaitAsync(cancellationToken);
        try
        {
            if (TokenDisponible())
            {
                return _accessToken
                    ?? throw new InvalidOperationException("El token almacenado no está disponible.");
            }

            using var response = await httpClient.PostAsJsonAsync(
                "/api/auth/token",
                new SolicitudTokenApi(_username, _password),
                cancellationToken);
            await ValidarRespuestaAsync(response, cancellationToken);

            var token = await LeerJsonAsync<RespuestaTokenApi>(response, cancellationToken);
            if (string.IsNullOrWhiteSpace(token.AccessToken) ||
                !string.Equals(token.TokenType, "Bearer", StringComparison.OrdinalIgnoreCase) ||
                token.ExpiresAtUtc <= DateTimeOffset.UtcNow)
            {
                throw new HttpRequestException("La API devolvió un token inválido o vencido.");
            }

            _accessToken = token.AccessToken;
            _expiracionTokenUtc = token.ExpiresAtUtc;
            return token.AccessToken;
        }
        finally
        {
            _candadoToken.Release();
        }
    }

    private bool TokenDisponible() =>
        !string.IsNullOrWhiteSpace(_accessToken) &&
        _expiracionTokenUtc > DateTimeOffset.UtcNow.AddSeconds(30);

    private static async Task ValidarRespuestaAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var detalle = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new HttpRequestException(
            $"La API respondió HTTP {(int)response.StatusCode} ({response.ReasonPhrase}). {detalle}",
            null,
            response.StatusCode);
    }

    private static async Task<T> LeerJsonAsync<T>(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(
                    cancellationToken: cancellationToken)
                ?? throw new HttpRequestException("La API devolvió una respuesta vacía.");
        }
        catch (JsonException exception)
        {
            throw new HttpRequestException(
                "La API devolvió una respuesta JSON no válida.",
                exception);
        }
    }
}

public sealed record AgenteDisponible(string Id, string Nombre);

public sealed record ConversacionCreada(Guid Id, string AgenteId, string Agente);

public sealed record RespuestaChat(string Respuesta);

internal sealed record SolicitudCrearConversacion(string AgenteId);

internal sealed record SolicitudMensaje(string Mensaje);

internal sealed record SolicitudTokenApi(string Username, string Password);

internal sealed record RespuestaTokenApi(
    string AccessToken,
    string TokenType,
    DateTimeOffset ExpiresAtUtc);
