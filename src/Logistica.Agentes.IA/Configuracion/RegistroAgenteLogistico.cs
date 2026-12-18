using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Logistica.Agentes.IA.Configuracion;

public static class RegistroAgenteLogistico
{
    public static IServiceCollection AddAgenteLogistico(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddAgentRuntime(configuration);
        services.AddScoped<IAgenteLogistico, AgenteLogistico>();
        services.AddScoped<IAgenteManufactura, AgenteManufactura>();

        return services;
    }
}
