using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Logistica.Agentes.Aplicacion.Pedidos;
using Logistica.Agentes.Aplicacion.Manufactura;
using Logistica.Agentes.Dominio.Manufactura.OrdenesProduccion;
using Logistica.Agentes.Dominio.Entregas;
using Logistica.Agentes.IA;
using Logistica.Agentes.IA.Configuracion;
using Logistica.Agentes.Mcp.Herramientas;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Google.GenAI;
using Google.GenAI.Types;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Logistica.Agentes.IntegrationTests;

public sealed class HerramientasMcpTests
{
    [Fact]
    public async Task Servidor_PublicaUnicamenteHerramientasDeConsulta()
    {
        using var factory = CrearAplicacion(new PedidosDePrueba());
        using var httpClient = factory.CreateClient();
        await using var client = await CrearClienteMcp(httpClient);

        var herramientas = await client.ListToolsAsync();

        Assert.Equal(
            [
                "analizar_disponibilidad_orden_produccion",
                "listar_entregas_demoradas",
                "listar_materiales",
                "listar_ordenes_produccion",
                "listar_pedidos",
                "listar_productos",
                "obtener_material",
                "obtener_orden_produccion",
                "obtener_pedido",
                "obtener_producto"
            ],
            herramientas.Select(herramienta => herramienta.Name).Order().ToArray());
        Assert.All(
            herramientas,
            herramienta =>
            {
                Assert.True(herramienta.ProtocolTool.Annotations?.ReadOnlyHint);
                Assert.False(herramienta.ProtocolTool.Annotations?.DestructiveHint);
            });
    }

    [Fact]
    public async Task Herramientas_DeleganConsultasAlCasoDeUsoDePedidos()
    {
        var pedidos = new PedidosDePrueba();
        using var factory = CrearAplicacion(pedidos);
        using var httpClient = factory.CreateClient();
        await using var client = await CrearClienteMcp(httpClient);
        var pedidoId = pedidos.PedidoId;
        var fechaReferencia = new DateTimeOffset(2026, 10, 24, 21, 0, 0, TimeSpan.Zero);

        var pedidoResult = await client.CallToolAsync(
            "obtener_pedido",
            new Dictionary<string, object?> { ["pedidoId"] = pedidoId.ToString() });
        var demoradasResult = await client.CallToolAsync(
            "listar_entregas_demoradas",
            new Dictionary<string, object?> { ["fechaReferencia"] = fechaReferencia });

        Assert.Equal(pedidoId, pedidos.UltimoPedidoConsultado);
        Assert.Equal(fechaReferencia, pedidos.UltimaReferenciaDemora);
        Assert.Contains(pedidoId.ToString(), Assert.IsType<TextContentBlock>(
            Assert.Single(pedidoResult.Content)).Text);
        Assert.Contains("Pendiente", Assert.IsType<TextContentBlock>(
            Assert.Single(demoradasResult.Content)).Text);
    }

    [Fact]
    public async Task Herramientas_NoExponenDestinatarioNiDireccion()
    {
        using var factory = CrearAplicacion(new PedidosDePrueba());
        using var httpClient = factory.CreateClient();
        await using var client = await CrearClienteMcp(httpClient);

        var result = await client.CallToolAsync(
            "listar_pedidos",
            new Dictionary<string, object?>());
        var contenido = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;

        Assert.Contains("PED-MCP-1", contenido);
        Assert.DoesNotContain("Cliente", contenido);
        Assert.DoesNotContain("Calle 123", contenido);
    }

    [Fact]
    public async Task HerramientasManufactura_DeleganConsultasAlCasoDeUso()
    {
        var manufactura = new ManufacturaDePrueba();
        using var factory = CrearAplicacion(new PedidosDePrueba(), manufactura);
        using var httpClient = factory.CreateClient();
        await using var client = await CrearClienteMcp(httpClient);

        var materiales = await client.CallToolAsync("listar_materiales", new Dictionary<string, object?>());
        var productos = await client.CallToolAsync("listar_productos", new Dictionary<string, object?>());
        var disponibilidad = await client.CallToolAsync(
            "analizar_disponibilidad_orden_produccion",
            new Dictionary<string, object?> { ["ordenId"] = manufactura.OrdenId.ToString() });

        Assert.Equal(3, manufactura.Consultas);
        Assert.Contains("MAT-MCP-1", Assert.IsType<TextContentBlock>(
            Assert.Single(materiales.Content)).Text);
        Assert.Contains("PROD-MCP-1", Assert.IsType<TextContentBlock>(
            Assert.Single(productos.Content)).Text);
        Assert.Contains("OP-MCP-1", Assert.IsType<TextContentBlock>(
            Assert.Single(disponibilidad.Content)).Text);
    }

    [Fact]
    public async Task Gemini_UsaHerramientasMcpDescubiertasYConservaElResultadoEnElHistorial()
    {
        var pedidos = new PedidosDePrueba();
        using var factory = CrearAplicacion(pedidos);
        using var httpClientMcp = factory.CreateClient();
        await using var clienteMcp = await CrearClienteMcp(httpClientMcp);
        var herramientas = await clienteMcp.ListToolsAsync();
        var solicitudesGemini = new List<string>();
        using var handler = new RespuestasGeminiHandler(async (request, cancellationToken) =>
        {
            solicitudesGemini.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            return solicitudesGemini.Count == 1
                ? new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"candidates":[{"content":{"role":"model","parts":[{"thoughtSignature":"dGhvdWdodA==","functionCall":{"id":"llamada-1","name":"obtener_pedido","args":{"pedidoId":"PEDIDO_ID"}}}]}}]}""".Replace(
                            "PEDIDO_ID",
                            pedidos.PedidoId.ToString(),
                            StringComparison.Ordinal),
                        Encoding.UTF8,
                        "application/json")
                }
                : new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"candidates":[{"content":{"role":"model","parts":[{"text":"Pedido consultado"}]}}]}""",
                        Encoding.UTF8,
                        "application/json")
                };
        });
        await using var clienteGemini = new Client(
            apiKey: "test-key-not-valid",
            httpOptions: new HttpOptions
            {
                RetryOptions = new HttpRetryOptions { Attempts = 1 }
            },
            clientOptions: new ClientOptions
            {
                HttpClientFactory = () => new HttpClient(handler)
            });
        var servicioGemini = new GeminiChatCompletionService(
            clienteGemini,
            "gemini-3.8-flash",
            herramientas,
            NullLogger<GeminiChatCompletionService>.Instance);
        var historial = new ChatHistory();
        historial.AddUserMessage("Consulta el pedido de prueba.");

        var respuestaConLlamada = Assert.Single(
            await servicioGemini.GetChatMessageContentsAsync(historial));
        historial.Add(respuestaConLlamada);
        var llamada = Assert.Single(FunctionCallContent.GetFunctionCalls(respuestaConLlamada));
        Assert.Equal("obtener_pedido", llamada.FunctionName);
        Assert.Equal(pedidos.PedidoId.ToString(), llamada.Arguments?["pedidoId"]?.ToString());

        var kernelBuilder = Kernel.CreateBuilder();
        kernelBuilder.Plugins.Add(KernelPluginFactory.CreateFromFunctions(
            "logistica",
            herramientas.Select(herramienta => herramienta.AsKernelFunction())));
        var resultado = await llamada.InvokeAsync(kernelBuilder.Build());
        historial.Add(resultado.ToChatMessage());

        var respuestaFinal = Assert.Single(await servicioGemini.GetChatMessageContentsAsync(historial));
        Assert.Equal("Pedido consultado", respuestaFinal.Content);
        Assert.Equal(pedidos.PedidoId, pedidos.UltimoPedidoConsultado);

        using var primeraSolicitud = JsonDocument.Parse(solicitudesGemini[0]);
        var declaraciones = primeraSolicitud.RootElement.GetProperty("tools")[0]
            .GetProperty("functionDeclarations");
        Assert.Contains(
            declaraciones.EnumerateArray(),
            declaration => declaration.GetProperty("name").GetString() == "obtener_pedido");
        Assert.Contains("pedidoId", solicitudesGemini[0]);
        Assert.Contains("\"functionResponse\"", solicitudesGemini[1]);
        Assert.Contains("llamada-1", solicitudesGemini[1]);
        Assert.Contains("\"thoughtSignature\":\"dGhvdWdodA==\"", solicitudesGemini[1]);
    }

    [Fact]
    public async Task AgentRuntime_EjecucionesConcurrentesAislanHistorialYHerramientas()
    {
        var pedidos = new PedidosDePrueba();
        var manufactura = new ManufacturaDePrueba();
        using var factory = CrearAplicacion(pedidos, manufactura);
        using var proveedorModelo = new RespuestasOpenAiConcurrentesHandler();
        var runtime = new AgentRuntime(
            Options.Create(new ConfiguracionAgentRuntime
            {
                Proveedor = "Ollama",
                EndpointMcp = "http://localhost/mcp",
                EndpointOllama = "http://localhost:11434/v1",
                ModeloOllama = "modelo-de-prueba"
            }),
            new ClienteRuntimeFactory(factory, proveedorModelo),
            NullLogger<AgentRuntime>.Instance,
            NullLoggerFactory.Instance);

        var respuestaLogisticaTask = runtime.ResponderAsync(
            new AgentRuntimeRequest(
                "Agente Logístico",
                "instrucciones-logistica",
                "logistica",
                new HashSet<string>(StringComparer.Ordinal) { "listar_pedidos" },
                "consulta-logistica"),
            CancellationToken.None);
        var respuestaManufacturaTask = runtime.ResponderAsync(
            new AgentRuntimeRequest(
                "Agente de Manufactura",
                "instrucciones-manufactura",
                "manufactura",
                new HashSet<string>(StringComparer.Ordinal) { "listar_materiales" },
                "consulta-manufactura"),
            CancellationToken.None);

        var respuestas = await Task.WhenAll(respuestaLogisticaTask, respuestaManufacturaTask);

        Assert.Equal("respuesta-logistica", respuestas[0]);
        Assert.Equal("respuesta-manufactura", respuestas[1]);
        Assert.Equal(2, proveedorModelo.Solicitudes.Count);
        Assert.True(proveedorModelo.SolicitudesSeSolaparon);

        VerificarConversacionAislada(
            proveedorModelo.Solicitudes["instrucciones-logistica"],
            "instrucciones-logistica",
            "logistica",
            "consulta-logistica",
            "listar_pedidos",
            "PED-MCP-1",
            "MAT-MCP-1");
        VerificarConversacionAislada(
            proveedorModelo.Solicitudes["instrucciones-manufactura"],
            "instrucciones-manufactura",
            "manufactura",
            "consulta-manufactura",
            "listar_materiales",
            "MAT-MCP-1",
            "PED-MCP-1");
    }

    private static void VerificarConversacionAislada(
        IEnumerable<string> solicitudes,
        string instrucciones,
        string nombrePlugin,
        string consulta,
        string herramientaEsperada,
        string resultadoEsperado,
        string resultadoAjeno)
    {
        var mensajes = solicitudes
            .Select(contenido =>
            {
                using var documento = JsonDocument.Parse(contenido);
                return documento.RootElement.Clone();
            })
            .ToArray();
        Assert.Equal(2, mensajes.Length);

        foreach (var solicitud in mensajes)
        {
            var nombresHerramientas = solicitud.GetProperty("tools")
                .EnumerateArray()
                .Select(tool => tool.GetProperty("function").GetProperty("name").GetString() ?? string.Empty)
                .ToArray();
            Assert.Single(nombresHerramientas);
            Assert.Equal($"{nombrePlugin}-{herramientaEsperada}", nombresHerramientas[0]);
            Assert.Contains(
                solicitud.GetProperty("messages").EnumerateArray(),
                message => message.GetProperty("role").GetString() == "system" &&
                           message.GetProperty("content").GetString() == instrucciones);
            Assert.Contains(
                solicitud.GetProperty("messages").EnumerateArray(),
                message => message.GetProperty("role").GetString() == "user" &&
                           message.GetProperty("content").GetString() == consulta);
        }

        var historialFinal = mensajes[1].GetProperty("messages").GetRawText();
        Assert.Contains(herramientaEsperada, historialFinal);
        Assert.Contains(resultadoEsperado, historialFinal);
        Assert.DoesNotContain(resultadoAjeno, historialFinal);
    }

    private sealed class ClienteRuntimeFactory(
        WebApplicationFactory<HerramientasLogisticas> servidorMcp,
        HttpMessageHandler proveedorModelo) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            name switch
            {
                "ServidorMcpLogistica" => new HttpClient(servidorMcp.Server.CreateHandler()),
                "ProveedorModelo" => new HttpClient(proveedorModelo, disposeHandler: false),
                _ => throw new InvalidOperationException($"Cliente HTTP no configurado: {name}.")
            };
    }

    private sealed class RespuestasOpenAiConcurrentesHandler : HttpMessageHandler
    {
        private readonly ConcurrentDictionary<string, int> _intentos = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string, ConcurrentQueue<string>> _solicitudes =
            new(StringComparer.Ordinal);
        private int _solicitudesActivas;
        private int _solicitudesSeSolaparon;

        public IReadOnlyDictionary<string, ConcurrentQueue<string>> Solicitudes => _solicitudes;

        public bool SolicitudesSeSolaparon => Volatile.Read(ref _solicitudesSeSolaparon) == 1;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var contenido = await request.Content!.ReadAsStringAsync(cancellationToken);
            using var documento = JsonDocument.Parse(contenido);
            var raiz = documento.RootElement;
            var mensajes = raiz.GetProperty("messages");
            var instrucciones = mensajes[0].GetProperty("content").GetString()!;
            var solicitudesDeAgente = _solicitudes.GetOrAdd(
                instrucciones,
                _ => new ConcurrentQueue<string>());
            solicitudesDeAgente.Enqueue(contenido);

            if (Interlocked.Increment(ref _solicitudesActivas) > 1)
            {
                Interlocked.Exchange(ref _solicitudesSeSolaparon, 1);
            }

            try
            {
                await Task.Delay(25, cancellationToken);

                var intento = _intentos.AddOrUpdate(instrucciones, 1, (_, actual) => actual + 1);
                if (intento == 1)
                {
                    var herramienta = raiz.GetProperty("tools")[0]
                        .GetProperty("function")
                        .GetProperty("name")
                        .GetString()!;
                    return CrearRespuesta(new
                    {
                        id = $"call-{herramienta}",
                        choices = new[]
                        {
                            new
                            {
                                index = 0,
                                message = new
                                {
                                    role = "assistant",
                                    content = (string?)null,
                                    tool_calls = new[]
                                    {
                                        new
                                        {
                                            id = $"call-{herramienta}",
                                            type = "function",
                                            function = new { name = herramienta, arguments = "{}" }
                                        }
                                    }
                                },
                                finish_reason = "tool_calls"
                            }
                        }
                    });
                }

                var respuesta = instrucciones == "instrucciones-logistica"
                    ? "respuesta-logistica"
                    : "respuesta-manufactura";
                return CrearRespuesta(new
                {
                    id = $"final-{respuesta}",
                    choices = new[]
                    {
                        new
                        {
                            index = 0,
                            message = new { role = "assistant", content = respuesta },
                            finish_reason = "stop"
                        }
                    }
                });
            }
            finally
            {
                Interlocked.Decrement(ref _solicitudesActivas);
            }
        }

        private static HttpResponseMessage CrearRespuesta(object contenido) =>
            new(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(contenido),
                    Encoding.UTF8,
                    "application/json")
            };
    }

    private static WebApplicationFactory<HerramientasLogisticas> CrearAplicacion(
        PedidosDePrueba pedidos,
        ManufacturaDePrueba? manufactura = null) =>
        new WebApplicationFactory<HerramientasLogisticas>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting(
                "ConnectionStrings:LogisticaDb",
                "Host=localhost;Database=test;Username=test;Password=test");
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:LogisticaDb"] =
                        "Host=localhost;Database=test;Username=test;Password=test"
                }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPedidos>();
                services.AddSingleton<IPedidos>(pedidos);
                services.RemoveAll<IManufactura>();
                services.AddSingleton<IManufactura>(manufactura ?? new ManufacturaDePrueba());
            });
        });

    private static async Task<McpClient> CrearClienteMcp(HttpClient httpClient)
    {
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(httpClient.BaseAddress!, "/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp
            },
            httpClient);

        return await McpClient.CreateAsync(transport);
    }

    private sealed class RespuestasGeminiHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }

    private sealed class PedidosDePrueba : IPedidos
    {
        private readonly PedidoDto _pedido = new(
            Guid.NewGuid(),
            "PED-MCP-1",
            "Cliente",
            "Calle 123",
            new DateTimeOffset(2026, 10, 23, 10, 0, 0, TimeSpan.Zero),
            new EntregaDto(
                Guid.NewGuid(),
                EstadoEntrega.Pendiente,
                new DateTimeOffset(2026, 10, 24, 10, 0, 0, TimeSpan.Zero),
                null,
                []));

        public Guid? UltimoPedidoConsultado { get; private set; }

        public DateTimeOffset? UltimaReferenciaDemora { get; private set; }

        public Guid PedidoId => _pedido.Id;

        public Task<IReadOnlyList<PedidoDto>> ListarAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PedidoDto>>([_pedido]);

        public Task<IReadOnlyList<EntregaDemoradaDto>> ListarEntregasDemoradasAsync(
            DateTimeOffset fechaReferencia,
            CancellationToken cancellationToken)
        {
            UltimaReferenciaDemora = fechaReferencia;
            return Task.FromResult<IReadOnlyList<EntregaDemoradaDto>>(
            [
                new EntregaDemoradaDto(
                    _pedido.Id,
                    _pedido.Numero,
                    _pedido.Entrega.Id,
                    _pedido.Entrega.Estado,
                    _pedido.Entrega.FechaEstimadaEntrega,
                    _pedido.Entrega.Historial)
            ]);
        }

        public Task<PedidoDto?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken)
        {
            UltimoPedidoConsultado = id;
            return Task.FromResult(id == _pedido.Id ? _pedido : null);
        }

        public Task<PedidoDto> CrearAsync(
            CrearPedidoCommand command,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<PedidoDto?> CambiarEstadoEntregaAsync(
            Guid pedidoId,
            EstadoEntrega estado,
            DateTimeOffset? fechaCambio,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<PedidoDto?> RegistrarEntregaAsync(
            Guid pedidoId,
            DateTimeOffset fechaEntregaReal,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class ManufacturaDePrueba : IManufactura
    {
        private readonly MaterialDto _material = new(
            Guid.NewGuid(),
            "MAT-MCP-1",
            "Acero",
            "kg",
            12m);
        private readonly ProductoDto _producto = new(
            Guid.NewGuid(),
            "PROD-MCP-1",
            "Soporte",
            "Soporte metálico",
            []);
        private readonly OrdenProduccionDto _orden = new(
            Guid.NewGuid(),
            "OP-MCP-1",
            Guid.NewGuid(),
            2,
            EstadoOrdenProduccion.EnProceso,
            new DateOnly(2026, 11, 26),
            null);

        public int Consultas { get; private set; }

        public Guid OrdenId => _orden.Id;

        public Task<MaterialDto> CrearMaterialAsync(
            CrearMaterialCommand command,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<MaterialDto>> ListarMaterialesAsync(CancellationToken cancellationToken)
        {
            Consultas++;
            return Task.FromResult<IReadOnlyList<MaterialDto>>([_material]);
        }

        public Task<MaterialDto?> ObtenerMaterialAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<MaterialDto?>(id == _material.Id ? _material : null);

        public Task<MaterialDto?> ActualizarStockAsync(
            Guid id,
            decimal stockDisponible,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<ProductoDto> CrearProductoAsync(
            CrearProductoCommand command,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<ProductoDto>> ListarProductosAsync(CancellationToken cancellationToken)
        {
            Consultas++;
            return Task.FromResult<IReadOnlyList<ProductoDto>>([_producto]);
        }

        public Task<ProductoDto?> ObtenerProductoAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<ProductoDto?>(id == _producto.Id ? _producto : null);

        public Task<OrdenProduccionDto> CrearOrdenAsync(
            CrearOrdenProduccionCommand command,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<OrdenProduccionDto>> ListarOrdenesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<OrdenProduccionDto>>([_orden]);

        public Task<OrdenProduccionDto?> ObtenerOrdenAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<OrdenProduccionDto?>(id == _orden.Id ? _orden : null);

        public Task<OrdenProduccionDto?> CambiarEstadoOrdenAsync(
            Guid id,
            EstadoOrdenProduccion estado,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<DisponibilidadOrdenDto?> AnalizarDisponibilidadAsync(
            Guid id,
            CancellationToken cancellationToken)
        {
            Consultas++;
            return Task.FromResult<DisponibilidadOrdenDto?>(new DisponibilidadOrdenDto(
                _orden.Id,
                _orden.Numero,
                _orden.Cantidad,
                [],
                true));
        }
    }
}
