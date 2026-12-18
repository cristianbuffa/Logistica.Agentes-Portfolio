using Logistica.Agentes.Rag;

namespace Logistica.Agentes.UnitTests.Rag;

public sealed class ServiciosRagTests
{
    [Fact]
    public void Fragmentador_CreaFragmentosConSolapamientoSinSuperarElLimite()
    {
        var fragmentos = new FragmentadorTextoRag().Fragmentar(
            "abcdefghijklmnopqrstuvwxyz",
            maxCaracteres: 10,
            caracteresSolapamiento: 2);

        Assert.Equal(["abcdefghij", "ijklmnopqr", "qrstuvwxyz"], fragmentos);
    }

    [Theory]
    [InlineData(@"C:\uploads\manual.md")]
    [InlineData(@"C:\uploads\manual.txt")]
    public async Task Ingestor_AceptaFormatosPermitidosYEvitaReindexarContenidoSinCambios(
        string rutaArchivo)
    {
        var repositorio = new RepositorioRagDePrueba();
        var proveedor = new ProveedorEmbeddingsDePrueba();
        var ingestor = CrearIngestor(repositorio, proveedor);
        var nombreArchivo = Path.GetFileName(rutaArchivo.Replace('\\', '/'));

        var primero = await ingestor.IngresarAsync(
            rutaArchivo,
            "Paso uno. Paso dos.");
        var segundo = await ingestor.IngresarAsync(
            nombreArchivo,
            "Paso uno. Paso dos.");

        Assert.Equal(nombreArchivo, primero.NombreArchivo);
        Assert.False(primero.SinCambios);
        Assert.Equal(1, primero.CantidadFragmentos);
        Assert.True(segundo.SinCambios);
        Assert.Equal(1, proveedor.Llamadas);
        Assert.Equal(1, repositorio.Reemplazos);
        Assert.Equal(ConfiguracionRag.DimensionesEmbeddingIniciales,
            repositorio.FragmentosGuardados[0].Embedding.Length);
    }

    [Fact]
    public async Task Ingestor_RechazaFormatosFueraDeAlcance()
    {
        var repositorio = new RepositorioRagDePrueba();
        var proveedor = new ProveedorEmbeddingsDePrueba();
        var ingestor = CrearIngestor(repositorio, proveedor);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            ingestor.IngresarAsync("manual.pdf", "Contenido"));

        Assert.Equal(0, proveedor.Llamadas);
        Assert.Equal(0, repositorio.Reemplazos);
    }

    [Fact]
    public async Task Ingestor_RechazaEmbeddingDeDimensionIncorrectaAntesDePersistir()
    {
        var repositorio = new RepositorioRagDePrueba();
        var proveedor = new ProveedorEmbeddingsDePrueba(
            ConfiguracionRag.DimensionesEmbeddingIniciales - 1);
        var ingestor = CrearIngestor(repositorio, proveedor);

        await Assert.ThrowsAsync<ErrorProveedorEmbeddingsRag>(() =>
            ingestor.IngresarAsync("manual.txt", "Contenido"));

        Assert.Equal(0, repositorio.Reemplazos);
    }

    [Fact]
    public async Task Buscador_NoInvocaEmbeddingsSiNoHayDocumentos()
    {
        var repositorio = new RepositorioRagDePrueba { TieneDocumentos = false };
        var proveedor = new ProveedorEmbeddingsDePrueba();
        var buscador = new BuscadorSemanticoRag(
            repositorio,
            proveedor,
            new ConfiguracionRag());

        var resultados = await buscador.BuscarAsync("Consulta");

        Assert.Empty(resultados);
        Assert.Equal(0, proveedor.Llamadas);
    }

    [Fact]
    public async Task Buscador_GeneraEmbeddingDeConsultaYLimitaResultadosConfigurados()
    {
        var esperado = new ResultadoBusquedaRag(
            "guia.txt",
            0,
            "Procedimiento",
            0.1);
        var repositorio = new RepositorioRagDePrueba
        {
            ResultadosBusqueda = [esperado]
        };
        var proveedor = new ProveedorEmbeddingsDePrueba();
        var buscador = new BuscadorSemanticoRag(
            repositorio,
            proveedor,
            new ConfiguracionRag());

        var resultados = await buscador.BuscarAsync("Consulta");

        Assert.Equal([esperado], resultados);
        Assert.Equal(PropositoEmbeddingRag.Consulta, proveedor.UltimoProposito);
        Assert.Equal(5, repositorio.CantidadResultadosSolicitada);
    }

    private static IngestorDocumentosRag CrearIngestor(
        RepositorioRagDePrueba repositorio,
        ProveedorEmbeddingsDePrueba proveedor) =>
        new(
            repositorio,
            proveedor,
            new FragmentadorTextoRag(),
            new ConfiguracionRag());

    private sealed class ProveedorEmbeddingsDePrueba(
        int dimensiones = ConfiguracionRag.DimensionesEmbeddingIniciales) : IProveedorEmbeddingsRag
    {
        public int Llamadas { get; private set; }

        public PropositoEmbeddingRag? UltimoProposito { get; private set; }

        public Task<float[]> GenerarAsync(
            string contenido,
            PropositoEmbeddingRag proposito,
            string? titulo,
            CancellationToken cancellationToken)
        {
            Llamadas++;
            UltimoProposito = proposito;
            return Task.FromResult(Enumerable.Repeat(0.1f, dimensiones).ToArray());
        }
    }

    private sealed class RepositorioRagDePrueba : IRepositorioRag
    {
        public bool TieneDocumentos { get; set; } = true;

        public int Reemplazos { get; private set; }

        public IReadOnlyList<FragmentoRagIndexado> FragmentosGuardados { get; private set; } = [];

        public IReadOnlyList<ResultadoBusquedaRag> ResultadosBusqueda { get; set; } = [];

        public int? CantidadResultadosSolicitada { get; private set; }

        private string? hashContenido;

        public Task<bool> TieneDocumentosAsync(CancellationToken cancellationToken) =>
            Task.FromResult(TieneDocumentos);

        public Task<string?> ObtenerHashDocumentoAsync(
            string nombreArchivo,
            CancellationToken cancellationToken) =>
            Task.FromResult(hashContenido);

        public Task ReemplazarDocumentoAsync(
            string nombreArchivo,
            string formato,
            string hashContenido,
            IReadOnlyList<FragmentoRagIndexado> fragmentos,
            CancellationToken cancellationToken)
        {
            Reemplazos++;
            this.hashContenido = hashContenido;
            FragmentosGuardados = fragmentos;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ResultadoBusquedaRag>> BuscarAsync(
            float[] embeddingConsulta,
            int cantidad,
            CancellationToken cancellationToken)
        {
            CantidadResultadosSolicitada = cantidad;
            return Task.FromResult(ResultadosBusqueda);
        }
    }
}
