using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Logistica.Agentes.Aplicacion.Pedidos;
using Logistica.Agentes.Aplicacion.Manufactura;
using Logistica.Agentes.Dominio.Entregas;
using ModelContextProtocol.Server;

namespace Logistica.Agentes.Mcp.Herramientas;

[McpServerToolType]
public sealed class HerramientasLogisticas(IPedidos pedidos, IManufactura manufactura)
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [McpServerTool(
        Name = "listar_pedidos",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false)]
    [Description("Lista los pedidos y el estado actual de sus entregas.")]
    public async Task<string> ListarPedidos(CancellationToken cancellationToken)
    {
        var resultados = await pedidos.ListarAsync(cancellationToken);
        return JsonSerializer.Serialize(resultados.Select(MapearPedido), OpcionesJson);
    }

    [McpServerTool(
        Name = "obtener_pedido",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false)]
    [Description("Obtiene un pedido por su identificador, incluyendo el estado y el historial de entrega.")]
    public async Task<string> ObtenerPedido(
        [Description("Identificador GUID del pedido.")] Guid pedidoId,
        CancellationToken cancellationToken)
    {
        var pedido = await pedidos.ObtenerPorIdAsync(pedidoId, cancellationToken);
        return JsonSerializer.Serialize(pedido is null ? null : MapearPedido(pedido), OpcionesJson);
    }

    [McpServerTool(
        Name = "listar_entregas_demoradas",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false)]
    [Description("Lista las entregas demoradas para una fecha de referencia ISO 8601 con zona horaria.")]
    public async Task<string> ListarEntregasDemoradas(
        [Description("Fecha y hora de referencia ISO 8601, incluyendo zona horaria.")] DateTimeOffset fechaReferencia,
        CancellationToken cancellationToken)
    {
        var entregas = await pedidos.ListarEntregasDemoradasAsync(fechaReferencia, cancellationToken);
        return JsonSerializer.Serialize(entregas, OpcionesJson);
    }

    [McpServerTool(
        Name = "listar_materiales",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false)]
    [Description("Lista materiales registrados con unidad de medida y stock disponible.")]
    public async Task<string> ListarMateriales(CancellationToken cancellationToken)
    {
        var materiales = await manufactura.ListarMaterialesAsync(cancellationToken);
        return JsonSerializer.Serialize(materiales, OpcionesJson);
    }

    [McpServerTool(
        Name = "obtener_material",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false)]
    [Description("Consulta un material y su stock disponible por identificador.")]
    public async Task<string> ObtenerMaterial(
        [Description("Identificador GUID del material.")] Guid materialId,
        CancellationToken cancellationToken)
    {
        var material = await manufactura.ObtenerMaterialAsync(materialId, cancellationToken);
        return JsonSerializer.Serialize(material, OpcionesJson);
    }

    [McpServerTool(
        Name = "listar_productos",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false)]
    [Description("Lista productos con su composición de materiales requeridos.")]
    public async Task<string> ListarProductos(CancellationToken cancellationToken)
    {
        var productos = await manufactura.ListarProductosAsync(cancellationToken);
        return JsonSerializer.Serialize(productos, OpcionesJson);
    }

    [McpServerTool(
        Name = "obtener_producto",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false)]
    [Description("Consulta un producto y su composición de materiales por identificador.")]
    public async Task<string> ObtenerProducto(
        [Description("Identificador GUID del producto.")] Guid productoId,
        CancellationToken cancellationToken)
    {
        var producto = await manufactura.ObtenerProductoAsync(productoId, cancellationToken);
        return JsonSerializer.Serialize(producto, OpcionesJson);
    }

    [McpServerTool(
        Name = "listar_ordenes_produccion",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false)]
    [Description("Lista órdenes de producción, cantidades, fechas y estados.")]
    public async Task<string> ListarOrdenesProduccion(CancellationToken cancellationToken)
    {
        var ordenes = await manufactura.ListarOrdenesAsync(cancellationToken);
        return JsonSerializer.Serialize(ordenes, OpcionesJson);
    }

    [McpServerTool(
        Name = "obtener_orden_produccion",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false)]
    [Description("Consulta una orden de producción por identificador.")]
    public async Task<string> ObtenerOrdenProduccion(
        [Description("Identificador GUID de la orden de producción.")] Guid ordenId,
        CancellationToken cancellationToken)
    {
        var orden = await manufactura.ObtenerOrdenAsync(ordenId, cancellationToken);
        return JsonSerializer.Serialize(orden, OpcionesJson);
    }

    [McpServerTool(
        Name = "analizar_disponibilidad_orden_produccion",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false)]
    [Description("Compara los materiales requeridos por una orden con el stock registrado, sin reservarlo.")]
    public async Task<string> AnalizarDisponibilidadOrdenProduccion(
        [Description("Identificador GUID de la orden de producción.")] Guid ordenId,
        CancellationToken cancellationToken)
    {
        var disponibilidad = await manufactura.AnalizarDisponibilidadAsync(ordenId, cancellationToken);
        return JsonSerializer.Serialize(disponibilidad, OpcionesJson);
    }

    private static PedidoMcpDto MapearPedido(PedidoDto pedido) => new(
        pedido.Id,
        pedido.Numero,
        pedido.FechaCreacion,
        new EntregaMcpDto(
            pedido.Entrega.Estado,
            pedido.Entrega.FechaEstimadaEntrega,
            pedido.Entrega.FechaEntregaReal,
            pedido.Entrega.Historial));

    private sealed record PedidoMcpDto(
        Guid Id,
        string Numero,
        DateTimeOffset FechaCreacion,
        EntregaMcpDto Entrega);

    private sealed record EntregaMcpDto(
        EstadoEntrega Estado,
        DateTimeOffset FechaEstimadaEntrega,
        DateTimeOffset? FechaEntregaReal,
        IReadOnlyList<CambioEstadoEntregaDto> Historial);
}
