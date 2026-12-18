using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Logistica.Agentes.Api.Endpoints;
using Logistica.Agentes.Dominio.Manufactura.Materiales;
using Logistica.Agentes.Dominio.Manufactura.OrdenesProduccion;
using Logistica.Agentes.Dominio.Manufactura.Productos;
using Logistica.Agentes.Dominio.Pedidos;
using Logistica.Agentes.Infraestructura.Persistencia;
using Logistica.Agentes.Rag;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Pgvector.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Logistica.Agentes.IntegrationTests;

[Collection("PostgreSQL integration")]
public sealed class AgentesEndToEndPostgreSqlTests : IAsyncLifetime
{
    private const string ModeloGeminiPredeterminado = "gemini-3.8-flash";
    private readonly string? _connectionString =
        Environment.GetEnvironmentVariable("LOGISTICA_TEST_CONNECTION");
    private readonly string? _geminiApiKey = ObtenerClaveGemini();
    private readonly string _schema = $"logistica_agent_e2e_{Guid.NewGuid():N}";
    private DbContextOptions<LogisticaDbContext> _options = null!;
    private string _schemaConnectionString = null!;

    public async Task InitializeAsync()
    {
        if (string.IsNullOrWhiteSpace(_connectionString) ||
            string.IsNullOrWhiteSpace(_geminiApiKey))
        {
            return;
        }

        await using (var context = CrearContexto(_connectionString))
        {
            await context.Database.OpenConnectionAsync();
            await using var command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = $"CREATE SCHEMA \"{_schema}\"";
            await command.ExecuteNonQueryAsync();
        }

        var connectionBuilder = new DbConnectionStringBuilder
        {
            ConnectionString = _connectionString
        };
        connectionBuilder["Search Path"] = $"{_schema},public";
        _schemaConnectionString = connectionBuilder.ConnectionString;
        _options = new DbContextOptionsBuilder<LogisticaDbContext>()
            .UseNpgsql(_schemaConnectionString, npgsql => npgsql.UseVector())
            .Options;

        await using var migrationContext = new LogisticaDbContext(_options);
        await migrationContext.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(_connectionString) ||
            string.IsNullOrWhiteSpace(_geminiApiKey))
        {
            return;
        }

        await using var context = CrearContexto(_connectionString);
        await context.Database.OpenConnectionAsync();
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = $"DROP SCHEMA IF EXISTS \"{_schema}\" CASCADE";
        await command.ExecuteNonQueryAsync();
    }

    [AgentesEndToEndFact]
    public async Task Api_EjecutaFlujosLogisticaYManufacturaConPostgreSqlYGemini()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var numeroPedido = $"PED-E2E-{suffix}";
        var numeroOrden = $"OP-E2E-{suffix}";
        var datosSembrados = await SembrarDatosAsync(numeroPedido, numeroOrden);

        using var servidorMcp = CrearServidorMcp();
        var eventosMcp = new CapturadorEventosMcp();
        using var api = CrearApi(servidorMcp, eventosMcp);
        using var client = api.CreateClient();
        client.Timeout = TimeSpan.FromMinutes(2);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(3));

        var nombreDocumentoRag = $"guia-e2e-{suffix}.txt";
        var marcadorRag = $"RAG-E2E-{suffix}";
        using var respuestaIngestaRag = await client.PostAsJsonAsync(
            "/api/rag/documentos",
            new
            {
                nombreArchivo = nombreDocumentoRag,
                contenido = $"Documento sintetico de prueba. Codigo de validacion: {marcadorRag}."
            },
            cancellation.Token);
        Assert.Equal(HttpStatusCode.OK, respuestaIngestaRag.StatusCode);
        var resultadoIngestaRag =
            await respuestaIngestaRag.Content.ReadFromJsonAsync<ResultadoIngestaRag>(
                cancellationToken: cancellation.Token);
        Assert.NotNull(resultadoIngestaRag);
        Assert.Equal(nombreDocumentoRag, resultadoIngestaRag.NombreArchivo);
        Assert.Equal(1, resultadoIngestaRag.CantidadFragmentos);

        using var respuestaBusquedaRag = await client.PostAsJsonAsync(
            "/api/rag/buscar",
            new { consulta = $"Busca el codigo de validacion {marcadorRag}." },
            cancellation.Token);
        Assert.Equal(HttpStatusCode.OK, respuestaBusquedaRag.StatusCode);
        var resultadosRag =
            await respuestaBusquedaRag.Content.ReadFromJsonAsync<ResultadoBusquedaRag[]>(
                cancellationToken: cancellation.Token);
        Assert.NotNull(resultadosRag);
        Assert.Contains(
            resultadosRag,
            resultado => resultado.NombreArchivo == nombreDocumentoRag &&
                         resultado.Contenido.Contains(marcadorRag, StringComparison.Ordinal));

        var marcaLogistica = eventosMcp.Marcar();
        using var respuestaLogistica = await client.PostAsJsonAsync(
            "/api/agentes/logistica/chat",
            new
            {
                mensaje = $"Consulta el pedido con identificador {datosSembrados.PedidoId} y dime su número y estado actual. Además, busca el código de validación {marcadorRag} en la guía de prueba."
            },
            cancellation.Token);
        var detalleLogistica = respuestaLogistica.StatusCode == HttpStatusCode.OK
            ? string.Empty
            : await respuestaLogistica.Content.ReadAsStringAsync(cancellation.Token);
        Assert.True(
            respuestaLogistica.StatusCode == HttpStatusCode.OK,
            $"La consulta logística falló: {detalleLogistica}");
        var resultadoLogistica =
            await respuestaLogistica.Content.ReadFromJsonAsync<RespuestaChatAgente>(
                cancellationToken: cancellation.Token);
        Assert.NotNull(resultadoLogistica);
        Assert.Contains(
            datosSembrados.NumeroPedido,
            resultadoLogistica.Respuesta,
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            datosSembrados.EstadoEntrega,
            resultadoLogistica.Respuesta,
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            marcadorRag,
            resultadoLogistica.Respuesta,
            StringComparison.OrdinalIgnoreCase);
        eventosMcp.AfirmarHerramientaCompletada(
            marcaLogistica,
            "Agente Logístico",
            "obtener_pedido");

        var marcaManufactura = eventosMcp.Marcar();
        using var respuestaManufactura = await client.PostAsJsonAsync(
            "/api/agentes/manufactura/chat",
            new
            {
                mensaje = $"Consulta la orden de producción con identificador {datosSembrados.OrdenId} y dime su número y estado exacto."
            },
            cancellation.Token);
        var detalleManufactura = respuestaManufactura.StatusCode == HttpStatusCode.OK
            ? string.Empty
            : await respuestaManufactura.Content.ReadAsStringAsync(cancellation.Token);
        Assert.True(
            respuestaManufactura.StatusCode == HttpStatusCode.OK,
            $"La consulta de Manufactura falló: {detalleManufactura}");
        var resultadoManufactura =
            await respuestaManufactura.Content.ReadFromJsonAsync<RespuestaChatAgente>(
                cancellationToken: cancellation.Token);
        Assert.NotNull(resultadoManufactura);
        Assert.Contains(
            datosSembrados.NumeroOrden,
            resultadoManufactura.Respuesta,
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Planificada", resultadoManufactura.Respuesta, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            datosSembrados.EstadoOrdenProduccion,
            resultadoManufactura.Respuesta,
            StringComparison.OrdinalIgnoreCase);
        eventosMcp.AfirmarHerramientaCompletada(
            marcaManufactura,
            "Agente de Manufactura",
            "obtener_orden_produccion");
    }

    private async Task<DatosSembrados> SembrarDatosAsync(string numeroPedido, string numeroOrden)
    {
        var material = new Material(
            Guid.NewGuid(),
            $"MAT-E2E-{Guid.NewGuid():N}",
            "Material sintético E2E",
            "unidad",
            10m);
        var producto = new Producto(
            Guid.NewGuid(),
            $"PROD-E2E-{Guid.NewGuid():N}",
            "Producto sintético E2E",
            "Registro sintético para prueba E2E",
            [new MaterialRequerido(material.Id, 1m)]);
        var orden = new OrdenProduccion(
            Guid.NewGuid(),
            numeroOrden,
            producto.Id,
            1,
            EstadoOrdenProduccion.Planificada,
            DateOnly.FromDateTime(DateTime.UtcNow),
            null);
        var pedido = new Pedido(
            numeroPedido,
            "Destinatario sintético E2E",
            "Dirección sintética E2E",
            DateTimeOffset.UtcNow.AddDays(1));

        await using var context = new LogisticaDbContext(_options);
        context.Materiales.Add(material);
        context.Productos.Add(producto);
        context.OrdenesProduccion.Add(orden);
        context.Pedidos.Add(pedido);
        await context.SaveChangesAsync();

        return new DatosSembrados(
            pedido.Id,
            pedido.Numero,
            pedido.Entrega.Estado.ToString(),
            orden.Id,
            orden.Numero,
            orden.Estado.ToString());
    }

    private sealed record DatosSembrados(
        Guid PedidoId,
        string NumeroPedido,
        string EstadoEntrega,
        Guid OrdenId,
        string NumeroOrden,
        string EstadoOrdenProduccion);

    private WebApplicationFactory<Logistica.Agentes.Mcp.Program> CrearServidorMcp() =>
        new WebApplicationFactory<Logistica.Agentes.Mcp.Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:LogisticaDb", _schemaConnectionString);
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:LogisticaDb"] = _schemaConnectionString
                }));
        });

    private WebApplicationFactory<Program> CrearApi(
        WebApplicationFactory<Logistica.Agentes.Mcp.Program> servidorMcp,
        CapturadorEventosMcp eventosMcp) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureIntegrationTestAuthentication();
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:LogisticaDb", _schemaConnectionString);
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:LogisticaDb"] = _schemaConnectionString,
                    ["AgentRuntime:Proveedor"] = "Gemini",
                    ["AgentRuntime:GeminiApiKey"] = _geminiApiKey,
                    ["AgentRuntime:ModeloGemini"] = ObtenerModeloGemini(),
                    ["AgentRuntime:EndpointMcp"] = "http://localhost/mcp"
                }));
            builder.ConfigureLogging(logging =>
            {
                logging.AddProvider(eventosMcp);
                logging.AddFilter(
                    "Logistica.Agentes.IA.AgentRuntime",
                    LogLevel.Information);
            });
            builder.ConfigureTestServices(services =>
                services.AddHttpClient("ServidorMcpLogistica")
                    .ConfigurePrimaryHttpMessageHandler(
                        () => servidorMcp.Server.CreateHandler()));
        });

    private static string? ObtenerClaveGemini() =>
        Environment.GetEnvironmentVariable("AgentRuntime__GeminiApiKey")
        ?? Environment.GetEnvironmentVariable("AgenteLogistico__GeminiApiKey")
        ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY");

    private static string ObtenerModeloGemini() =>
        Environment.GetEnvironmentVariable("AGENT_E2E_GEMINI_MODEL")
        ?? Environment.GetEnvironmentVariable("AgentRuntime__ModeloGemini")
        ?? Environment.GetEnvironmentVariable("AgenteLogistico__ModeloGemini")
        ?? ModeloGeminiPredeterminado;

    private static LogisticaDbContext CrearContexto(string connectionString)
    {
        var options = new DbContextOptionsBuilder<LogisticaDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.UseVector())
            .Options;
        return new LogisticaDbContext(options);
    }
}

internal sealed class CapturadorEventosMcp : ILoggerProvider
{
    private const string CategoriaRuntime = "Logistica.Agentes.IA.AgentRuntime";
    private const string FormatoSolicitud =
        "{AgentIdentity} requested MCP tool {ToolName} during tool cycle {ToolCycle}.";
    private const string FormatoFinalizacion =
        "MCP tool {ToolName} completed in {DurationMs} ms.";
    private readonly object _sync = new();
    private readonly List<EventoHerramientaMcp> _eventos = [];
    private long _secuencia;

    public ILogger CreateLogger(string categoryName) =>
        new Logger(this, categoryName);

    public void Dispose()
    {
    }

    public long Marcar()
    {
        lock (_sync)
        {
            return _secuencia;
        }
    }

    public void AfirmarHerramientaCompletada(
        long marca,
        string identidadAgente,
        string nombreHerramienta)
    {
        EventoHerramientaMcp[] eventos;
        lock (_sync)
        {
            eventos = _eventos.Where(evento => evento.Secuencia > marca).ToArray();
        }

        var solicitud = eventos.FirstOrDefault(evento =>
            evento.Tipo == TipoEventoHerramientaMcp.Solicitada &&
            evento.IdentidadAgente == identidadAgente &&
            evento.NombreHerramienta == nombreHerramienta);
        Assert.True(
            solicitud is not null,
            $"El agente {identidadAgente} no solicitó la herramienta MCP {nombreHerramienta} en esta solicitud.");

        var finalizacion = eventos.FirstOrDefault(evento =>
            evento.Tipo == TipoEventoHerramientaMcp.Completada &&
            evento.NombreHerramienta == nombreHerramienta);
        Assert.True(
            finalizacion is not null,
            $"La herramienta MCP {nombreHerramienta} no completó en esta solicitud.");
        Assert.True(
            solicitud!.Secuencia < finalizacion!.Secuencia,
            $"La herramienta MCP {nombreHerramienta} completó antes de que el agente solicitara su ejecución.");
    }

    private bool IsEnabled(string categoryName, LogLevel logLevel) =>
        categoryName == CategoriaRuntime && logLevel == LogLevel.Information;

    private void Registrar(EventoHerramientaMcp evento)
    {
        lock (_sync)
        {
            _eventos.Add(evento with { Secuencia = ++_secuencia });
        }
    }

    private sealed class Logger(
        CapturadorEventosMcp capturador,
        string categoryName) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull =>
            null;

        public bool IsEnabled(LogLevel logLevel) =>
            capturador.IsEnabled(categoryName, logLevel);

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel) ||
                state is not IEnumerable<KeyValuePair<string, object?>> campos)
            {
                return;
            }

            var valores = campos.ToDictionary(campo => campo.Key, campo => campo.Value);
            if (!valores.TryGetValue("{OriginalFormat}", out var formato))
            {
                return;
            }

            if (string.Equals(formato as string, FormatoSolicitud, StringComparison.Ordinal) &&
                valores.TryGetValue("AgentIdentity", out var identidad) &&
                valores.TryGetValue("ToolName", out var herramientaSolicitada))
            {
                capturador.Registrar(new EventoHerramientaMcp(
                    0,
                    TipoEventoHerramientaMcp.Solicitada,
                    identidad as string,
                    herramientaSolicitada as string));
            }
            else if (string.Equals(formato as string, FormatoFinalizacion, StringComparison.Ordinal) &&
                     valores.TryGetValue("ToolName", out var herramientaCompletada))
            {
                capturador.Registrar(new EventoHerramientaMcp(
                    0,
                    TipoEventoHerramientaMcp.Completada,
                    null,
                    herramientaCompletada as string));
            }
        }
    }

    private sealed record EventoHerramientaMcp(
        long Secuencia,
        TipoEventoHerramientaMcp Tipo,
        string? IdentidadAgente,
        string? NombreHerramienta);

    private enum TipoEventoHerramientaMcp
    {
        Solicitada,
        Completada
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class AgentesEndToEndFactAttribute : FactAttribute
{
    public AgentesEndToEndFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LOGISTICA_TEST_CONNECTION")))
        {
            Skip = "Configure LOGISTICA_TEST_CONNECTION para ejecutar la prueba E2E con PostgreSQL.";
        }
        else if (string.IsNullOrWhiteSpace(
                     Environment.GetEnvironmentVariable("AgentRuntime__GeminiApiKey") ??
                     Environment.GetEnvironmentVariable("AgenteLogistico__GeminiApiKey") ??
                     Environment.GetEnvironmentVariable("GEMINI_API_KEY")))
        {
            Skip = "Configure una clave Gemini de prueba para ejecutar la prueba E2E.";
        }
    }
}
