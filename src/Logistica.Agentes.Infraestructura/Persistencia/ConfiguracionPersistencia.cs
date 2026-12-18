using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Logistica.Agentes.Aplicacion.Pedidos;
using Logistica.Agentes.Aplicacion.Manufactura;
using Logistica.Agentes.Rag;
using Pgvector.EntityFrameworkCore;

namespace Logistica.Agentes.Infraestructura.Persistencia;

public static class ConfiguracionPersistencia
{
    public static IServiceCollection AddLogisticaPostgres(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("LogisticaDb");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Falta configurar la conexión PostgreSQL en ConnectionStrings:LogisticaDb.");
        }

        services.AddDbContext<LogisticaDbContext>(
            options => options.UseNpgsql(connectionString, npgsql => npgsql.UseVector()));
        services.AddScoped<IPedidosRepositorio, PedidosRepositorio>();
        services.AddScoped<IManufacturaRepositorio, ManufacturaRepositorio>();
        services.AddScoped<IRepositorioRag, RepositorioRagPostgres>();

        return services;
    }
}
