using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Logistica.Agentes.Rag;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Logistica.Agentes.IntegrationTests;

public sealed class RagEndpointsTests
{
    [Fact]
    public async Task IngestaYBusqueda_RecuperaDocumentoTxtSintetico()
    {
        var repositorio = new RepositorioRagEnMemoria();
        var proveedor = new ProveedorEmbeddingsDeterminista();
        using var factory = CrearAplicacion(repositorio, proveedor);
        using var client = factory.CreateClient();

        var identificador = Guid.NewGuid().ToString("N");
        var nombreEsperado = $"manual-e2e-{identificador}.txt";
        var nombreDistractor = $"distractor-e2e-{identificador}.txt";
        var marcador = $"RAGTEST-{identificador}";

        using var ingestaDistractor = await client.PostAsJsonAsync(
            "/api/rag/documentos",
            new
            {
                nombreArchivo = nombreDistractor,
                contenido = "Documento sintetico irrelevante sobre inventario de herramientas."
            });
        Assert.Equal(HttpStatusCode.OK, ingestaDistractor.StatusCode);

        using var ingestaEsperada = await client.PostAsJsonAsync(
            "/api/rag/documentos",
            new
            {
                nombreArchivo = nombreEsperado,
                contenido = $"Documento sintetico de prueba. Marcador unico: {marcador}."
            });
        Assert.Equal(HttpStatusCode.OK, ingestaEsperada.StatusCode);
        var resultadoIngesta =
            await ingestaEsperada.Content.ReadFromJsonAsync<ResultadoIngestaRag>();
        Assert.NotNull(resultadoIngesta);
        Assert.Equal(nombreEsperado, resultadoIngesta.NombreArchivo);
        Assert.Equal(1, resultadoIngesta.CantidadFragmentos);
        Assert.False(resultadoIngesta.SinCambios);

        using var busqueda = await client.PostAsJsonAsync(
            "/api/rag/buscar",
            new { consulta = $"Busca el marcador {marcador} en el documento de prueba." });

        Assert.Equal(HttpStatusCode.OK, busqueda.StatusCode);
        var resultados = await busqueda.Content.ReadFromJsonAsync<ResultadoBusquedaRag[]>();
        Assert.NotNull(resultados);
        Assert.NotEmpty(resultados);
        Assert.Equal(nombreEsperado, resultados[0].NombreArchivo);
        Assert.Contains(marcador, resultados[0].Contenido);
        Assert.Equal(
            [
                PropositoEmbeddingRag.Documento,
                PropositoEmbeddingRag.Documento,
                PropositoEmbeddingRag.Consulta
            ],
            proveedor.Propositos);
    }

    private static WebApplicationFactory<Program> CrearAplicacion(
        IRepositorioRag repositorio,
        IProveedorEmbeddingsRag proveedor) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureIntegrationTestAuthentication();
            const string connectionString =
                "Host=localhost;Database=test;Username=test;Password=test";
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:LogisticaDb", connectionString);
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:LogisticaDb"] = connectionString
                }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IRepositorioRag>();
                services.AddSingleton(repositorio);
                services.RemoveAll<IProveedorEmbeddingsRag>();
                services.AddSingleton(proveedor);
            });
        });

    private sealed class ProveedorEmbeddingsDeterminista : IProveedorEmbeddingsRag
    {
        public List<PropositoEmbeddingRag> Propositos { get; } = [];

        public Task<float[]> GenerarAsync(
            string contenido,
            PropositoEmbeddingRag proposito,
            string? titulo,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Propositos.Add(proposito);

            var texto = proposito == PropositoEmbeddingRag.Documento && titulo is not null
                ? $"{titulo} {contenido}"
                : contenido;
            var embedding = new float[ConfiguracionRag.DimensionesEmbeddingIniciales];
            foreach (Match token in Regex.Matches(texto, @"[\p{L}\p{N}]+"))
            {
                var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token.Value.ToLowerInvariant()));
                var indice = (int)(BitConverter.ToUInt32(hash, 0) % (uint)embedding.Length);
                embedding[indice] += 1;
            }

            var norma = Math.Sqrt(embedding.Sum(valor => (double)valor * valor));
            if (norma > 0)
            {
                for (var indice = 0; indice < embedding.Length; indice++)
                {
                    embedding[indice] = (float)(embedding[indice] / norma);
                }
            }

            return Task.FromResult(embedding);
        }
    }

    private sealed class RepositorioRagEnMemoria : IRepositorioRag
    {
        private readonly Dictionary<string, DocumentoIndexado> documentos =
            new(StringComparer.OrdinalIgnoreCase);

        public Task<bool> TieneDocumentosAsync(CancellationToken cancellationToken) =>
            Task.FromResult(documentos.Count > 0);

        public Task<string?> ObtenerHashDocumentoAsync(
            string nombreArchivo,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                documentos.TryGetValue(nombreArchivo, out var documento)
                    ? documento.HashContenido
                    : null);

        public Task ReemplazarDocumentoAsync(
            string nombreArchivo,
            string formato,
            string hashContenido,
            IReadOnlyList<FragmentoRagIndexado> fragmentos,
            CancellationToken cancellationToken)
        {
            documentos[nombreArchivo] = new DocumentoIndexado(hashContenido, fragmentos);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ResultadoBusquedaRag>> BuscarAsync(
            float[] embeddingConsulta,
            int cantidad,
            CancellationToken cancellationToken)
        {
            var resultados = documentos
                .SelectMany(documento => documento.Value.Fragmentos.Select(fragmento =>
                    new ResultadoBusquedaRag(
                        documento.Key,
                        fragmento.Indice,
                        fragmento.Contenido,
                        DistanciaCoseno(embeddingConsulta, fragmento.Embedding))))
                .OrderBy(resultado => resultado.DistanciaCoseno)
                .Take(cantidad)
                .ToArray();

            return Task.FromResult<IReadOnlyList<ResultadoBusquedaRag>>(resultados);
        }

        private static double DistanciaCoseno(float[] izquierda, float[] derecha)
        {
            var producto = 0d;
            var normaIzquierda = 0d;
            var normaDerecha = 0d;
            for (var indice = 0; indice < izquierda.Length; indice++)
            {
                producto += izquierda[indice] * derecha[indice];
                normaIzquierda += izquierda[indice] * izquierda[indice];
                normaDerecha += derecha[indice] * derecha[indice];
            }

            if (normaIzquierda == 0 || normaDerecha == 0)
            {
                return 1;
            }

            return 1 - producto / Math.Sqrt(normaIzquierda * normaDerecha);
        }

        private sealed record DocumentoIndexado(
            string HashContenido,
            IReadOnlyList<FragmentoRagIndexado> Fragmentos);
    }
}
