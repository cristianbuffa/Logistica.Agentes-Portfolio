using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Logistica.Agentes.IntegrationTests;

public sealed class ApiHealthChecksTests
{
    [Fact]
    public async Task Swagger_DevelopmentEsAccesibleSinToken()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting(
                "ConnectionStrings:LogisticaDb",
                "Host=localhost;Database=test;Username=test;Password=test");
        });
        using var client = factory.CreateClient();

        using var uiResponse = await client.GetAsync("/swagger/index.html");
        using var openApiResponse = await client.GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, uiResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, openApiResponse.StatusCode);

        using var openApi = JsonDocument.Parse(
            await openApiResponse.Content.ReadAsStringAsync());
        var root = openApi.RootElement;
        var bearer = root.GetProperty("components")
            .GetProperty("securitySchemes")
            .GetProperty("Bearer");
        Assert.Equal("http", bearer.GetProperty("type").GetString());
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());

        var pedidos = root.GetProperty("paths")
            .GetProperty("/api/pedidos")
            .GetProperty("get");
        Assert.True(pedidos.GetProperty("security").GetArrayLength() > 0);

        var emitirToken = root.GetProperty("paths")
            .GetProperty("/api/auth/token")
            .GetProperty("post");
        Assert.False(emitirToken.TryGetProperty("security", out _));
    }

    [Fact]
    public async Task LivenessPermaneceSaludableAunquePostgreSqlNoEsteDisponible()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting(
                "ConnectionStrings:LogisticaDb",
                "Host=127.0.0.1;Port=1;Database=unavailable;Username=unused;Password=unused;Timeout=1;Pooling=false");
        });
        using var client = factory.CreateClient();

        using var livenessResponse = await client.GetAsync("/health/live");
        using var readinessResponse = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, livenessResponse.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, readinessResponse.StatusCode);
    }
}
