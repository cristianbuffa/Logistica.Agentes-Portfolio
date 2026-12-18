using Logistica.Agentes.Infraestructura.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Pgvector.EntityFrameworkCore;

namespace Logistica.Agentes.Api.Persistencia;

public sealed class LogisticaDbContextFactory : IDesignTimeDbContextFactory<LogisticaDbContext>
{
    public LogisticaDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(
            "ConnectionStrings__LogisticaDb");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Falta configurar la conexión PostgreSQL en ConnectionStrings:LogisticaDb.");
        }

        var options = new DbContextOptionsBuilder<LogisticaDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.UseVector())
            .Options;

        return new LogisticaDbContext(options);
    }
}
