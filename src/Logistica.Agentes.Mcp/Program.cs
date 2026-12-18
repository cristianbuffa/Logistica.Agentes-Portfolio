namespace Logistica.Agentes.Mcp;

using Logistica.Agentes.Aplicacion.Pedidos;
using Logistica.Agentes.Aplicacion.Manufactura;
using Logistica.Agentes.Infraestructura.Persistencia;
using Logistica.Agentes.Mcp.Herramientas;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Server;

public sealed class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddLogisticaPostgres(builder.Configuration);
        builder.Services.AddScoped<IPedidos, Pedidos>();
        builder.Services.AddScoped<IManufactura, Manufactura>();
        builder.Services
            .AddMcpServer()
            .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
            .WithTools<HerramientasLogisticas>();

        var app = builder.Build();
        app.MapMcp("/mcp");
        app.MapGet("/health/live", () => Results.Ok("Healthy"));
        app.MapGet("/health/ready", async (
            LogisticaDbContext context,
            CancellationToken cancellationToken) =>
            await context.Database.CanConnectAsync(cancellationToken)
                ? Results.Ok("Healthy")
                : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));
        app.Run();
    }
}
