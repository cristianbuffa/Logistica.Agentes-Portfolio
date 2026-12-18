using Logistica.Agentes.IA;

namespace Logistica.Agentes.IntegrationTests;

public sealed class AgenteManufacturaTests
{
    [Fact]
    public async Task ResponderAsync_EnviaIdentidadInstruccionesYHerramientasDeManufacturaAlRuntime()
    {
        var runtime = new RuntimeDePrueba("Respuesta de Manufactura");
        var agente = new AgenteManufactura(runtime);
        using var cancellation = new CancellationTokenSource();

        var respuesta = await agente.ResponderAsync(
            "¿Qué órdenes de producción están pendientes?",
            cancellation.Token);

        Assert.Equal("Respuesta de Manufactura", respuesta);
        Assert.NotNull(runtime.Solicitud);
        Assert.Equal("Agente de Manufactura", runtime.Solicitud.Identidad);
        Assert.Equal("manufactura", runtime.Solicitud.NombrePlugin);
        Assert.Equal("¿Qué órdenes de producción están pendientes?", runtime.Solicitud.Mensaje);
        Assert.Equal(cancellation.Token, runtime.CancellationToken);
        Assert.Equal(
            new[]
            {
                "analizar_disponibilidad_orden_produccion",
                "listar_materiales",
                "listar_ordenes_produccion",
                "listar_productos",
                "obtener_material",
                "obtener_orden_produccion",
                "obtener_producto"
            },
            runtime.Solicitud.HerramientasPermitidas.Order(StringComparer.Ordinal).ToArray());
        Assert.Contains("Planificada", runtime.Solicitud.InstruccionesSistema);
        Assert.Contains("EnProceso", runtime.Solicitud.InstruccionesSistema);
        Assert.Contains("Finalizada", runtime.Solicitud.InstruccionesSistema);
        Assert.Contains("Cancelada", runtime.Solicitud.InstruccionesSistema);
        Assert.Contains("pendientes", runtime.Solicitud.InstruccionesSistema);
        Assert.Contains("completadas", runtime.Solicitud.InstruccionesSistema);
        Assert.DoesNotContain("listar_pedidos", runtime.Solicitud.HerramientasPermitidas);
    }

    [Fact]
    public async Task ResponderAsync_IncluyeElHistorialConversacionalEnLaSolicitudDelRuntime()
    {
        var runtime = new RuntimeDePrueba("Respuesta de Manufactura");
        var agente = new AgenteManufactura(runtime);
        AgentRuntimeMessage[] historial =
        [
            new(AgentRuntimeRole.User, "¿Cuál es el estado de la orden?"),
            new(AgentRuntimeRole.Assistant, "La orden está Planificada.")
        ];

        await agente.ResponderAsync(
            "¿Cuándo fue planificada?",
            historial,
            CancellationToken.None);

        Assert.NotNull(runtime.Solicitud);
        Assert.Equal(historial, runtime.Solicitud.Historial);
        Assert.Equal("¿Cuándo fue planificada?", runtime.Solicitud.Mensaje);
    }

    [Fact]
    public async Task ResponderAsync_IncluyeElContextoRecuperadoEnLaSolicitudDelRuntime()
    {
        var runtime = new RuntimeDePrueba("Respuesta de Manufactura");
        var agente = new AgenteManufactura(runtime);

        await agente.ResponderAsync(
            "¿Cómo se priorizan las órdenes?",
            [],
            "Guía de priorización",
            CancellationToken.None);

        Assert.NotNull(runtime.Solicitud);
        Assert.Equal("Guía de priorización", runtime.Solicitud.ContextoRecuperado);
    }

    private sealed class RuntimeDePrueba(string respuesta) : IAgentRuntime
    {
        public AgentRuntimeRequest? Solicitud { get; private set; }

        public CancellationToken CancellationToken { get; private set; }

        public Task<string> ResponderAsync(
            AgentRuntimeRequest solicitud,
            CancellationToken cancellationToken)
        {
            Solicitud = solicitud;
            CancellationToken = cancellationToken;
            return Task.FromResult(respuesta);
        }
    }
}
