using Logistica.Agentes.Dominio;
using Logistica.Agentes.Dominio.Entregas;

namespace Logistica.Agentes.UnitTests.Dominio.Entregas;

public sealed class EntregaTests
{
    private static readonly (EstadoEntrega Actual, EstadoEntrega Nuevo)[] TransicionesPermitidas =
    [
        (EstadoEntrega.Pendiente, EstadoEntrega.Asignada),
        (EstadoEntrega.Pendiente, EstadoEntrega.Cancelada),
        (EstadoEntrega.Asignada, EstadoEntrega.EnTransito),
        (EstadoEntrega.Asignada, EstadoEntrega.Cancelada),
        (EstadoEntrega.EnTransito, EstadoEntrega.Entregada)
    ];

    [Fact]
    public void NuevaEntrega_ComienzaPendienteYSinFechaRealNiHistorial()
    {
        var (fechaCreacion, fechaEstimada) = ObtenerFechasPedido();

        var entrega = new Entrega(fechaCreacion, fechaEstimada);

        Assert.NotEqual(Guid.Empty, entrega.Id);
        Assert.Equal(EstadoEntrega.Pendiente, entrega.Estado);
        Assert.Equal(fechaEstimada, entrega.FechaEstimadaEntrega);
        Assert.Equal(TimeSpan.Zero, entrega.FechaEstimadaEntrega.Offset);
        Assert.Null(entrega.FechaEntregaReal);
        Assert.Empty(entrega.Historial);
    }

    [Theory]
    [MemberData(nameof(TodasLasTransiciones))]
    public void OperacionesDeEstado_AplicanLaMatrizCompletaSinMutacionesInvalidas(
        EstadoEntrega estadoActual,
        EstadoEntrega nuevoEstado,
        bool esPermitida)
    {
        var entrega = CrearEntregaEnEstado(estadoActual);
        var estadoAnterior = entrega.Estado;
        var fechaEntregaAnterior = entrega.FechaEntregaReal;
        var historialAnterior = entrega.Historial.ToArray();
        var fechaDelCambio = DateTimeOffset.UtcNow;

        var excepcion = Record.Exception(() =>
        {
            if (nuevoEstado == EstadoEntrega.Entregada)
            {
                entrega.RegistrarEntrega(fechaDelCambio);
            }
            else
            {
                entrega.CambiarEstado(nuevoEstado, fechaDelCambio);
            }
        });

        if (!esPermitida)
        {
            Assert.IsType<ExcepcionDominio>(excepcion);
            Assert.Equal(estadoAnterior, entrega.Estado);
            Assert.Equal(fechaEntregaAnterior, entrega.FechaEntregaReal);
            Assert.Equal(historialAnterior, entrega.Historial);
            return;
        }

        Assert.Null(excepcion);
        Assert.Equal(nuevoEstado, entrega.Estado);
        Assert.Equal(historialAnterior.Length + 1, entrega.Historial.Count);

        var cambio = entrega.Historial[^1];
        Assert.Equal(estadoActual, cambio.EstadoAnterior);
        Assert.Equal(nuevoEstado, cambio.EstadoNuevo);
        Assert.Equal(TimeSpan.Zero, cambio.FechaCambio.Offset);

        if (nuevoEstado == EstadoEntrega.Entregada)
        {
            Assert.Equal(fechaDelCambio, entrega.FechaEntregaReal);
        }
        else
        {
            Assert.Equal(fechaEntregaAnterior, entrega.FechaEntregaReal);
        }
    }

    [Fact]
    public void CambiarEstado_AEntregada_NoPermiteOmitirLaFechaEfectiva()
    {
        var entrega = CrearEntregaEnEstado(EstadoEntrega.EnTransito);
        var estadoAnterior = entrega.Estado;
        var historialAnterior = entrega.Historial.ToArray();

        var excepcion = Assert.Throws<ExcepcionDominio>(
            () => entrega.CambiarEstado(EstadoEntrega.Entregada));

        Assert.Contains("RegistrarEntrega", excepcion.Message);
        Assert.Equal(estadoAnterior, entrega.Estado);
        Assert.Null(entrega.FechaEntregaReal);
        Assert.Equal(historialAnterior, entrega.Historial);
    }

    [Fact]
    public void CambiarEstado_ConValorDeEnumInvalido_NoModificaLaEntrega()
    {
        var entrega = CrearEntrega();
        var historialAnterior = entrega.Historial.ToArray();

        Assert.Throws<ExcepcionDominio>(
            () => entrega.CambiarEstado((EstadoEntrega)999));

        Assert.Equal(EstadoEntrega.Pendiente, entrega.Estado);
        Assert.Null(entrega.FechaEntregaReal);
        Assert.Equal(historialAnterior, entrega.Historial);
    }

    [Fact]
    public void CambiarEstado_NormalizaElInstanteDelHistorialAUtc()
    {
        var entrega = CrearEntrega();
        var fechaCambio = DateTimeOffset.UtcNow.AddMinutes(-1).ToOffset(TimeSpan.FromHours(-3));

        entrega.CambiarEstado(EstadoEntrega.Asignada, fechaCambio);

        var cambio = Assert.Single(entrega.Historial);
        Assert.Equal(fechaCambio.ToUniversalTime(), cambio.FechaCambio);
        Assert.Equal(TimeSpan.Zero, cambio.FechaCambio.Offset);
    }

    [Theory]
    [InlineData(EstadoEntrega.Pendiente)]
    [InlineData(EstadoEntrega.Asignada)]
    [InlineData(EstadoEntrega.Cancelada)]
    public void RegistrarEntrega_DesdeEstadoNoPermitido_NoModificaLaEntrega(EstadoEntrega estado)
    {
        var entrega = CrearEntregaEnEstado(estado);
        var estadoAnterior = entrega.Estado;
        var fechaEntregaAnterior = entrega.FechaEntregaReal;
        var historialAnterior = entrega.Historial.ToArray();

        Assert.Throws<ExcepcionDominio>(
            () => entrega.RegistrarEntrega(DateTimeOffset.UtcNow));

        Assert.Equal(estadoAnterior, entrega.Estado);
        Assert.Equal(fechaEntregaAnterior, entrega.FechaEntregaReal);
        Assert.Equal(historialAnterior, entrega.Historial);
    }

    [Fact]
    public void RegistrarEntrega_DesdeTransito_GuardaFechaRealUtcYFechaDeCambioEnHistorial()
    {
        var entrega = CrearEntregaEnEstado(EstadoEntrega.EnTransito);
        var fechaEntrega = DateTimeOffset.UtcNow.AddMinutes(-1).ToOffset(TimeSpan.FromHours(-3));
        var instanteAntesDelRegistro = DateTimeOffset.UtcNow;

        entrega.RegistrarEntrega(fechaEntrega);

        var instanteDespuesDelRegistro = DateTimeOffset.UtcNow;
        Assert.Equal(EstadoEntrega.Entregada, entrega.Estado);
        Assert.Equal(fechaEntrega.ToUniversalTime(), entrega.FechaEntregaReal);
        Assert.Equal(TimeSpan.Zero, entrega.FechaEntregaReal!.Value.Offset);

        var cambio = entrega.Historial[^1];
        Assert.Equal(EstadoEntrega.EnTransito, cambio.EstadoAnterior);
        Assert.Equal(EstadoEntrega.Entregada, cambio.EstadoNuevo);
        Assert.InRange(cambio.FechaCambio, instanteAntesDelRegistro, instanteDespuesDelRegistro);
        Assert.Equal(TimeSpan.Zero, cambio.FechaCambio.Offset);
    }

    [Fact]
    public void RegistrarEntrega_EnLaFechaDeCreacion_AceptaElLimiteYNormalizaAUtc()
    {
        var (fechaCreacion, fechaEstimada) = ObtenerFechasPedido();
        var entrega = new Entrega(fechaCreacion, fechaEstimada);
        entrega.CambiarEstado(EstadoEntrega.Asignada);
        entrega.CambiarEstado(EstadoEntrega.EnTransito);
        var fechaRealConOffset = fechaCreacion.ToOffset(TimeSpan.FromHours(-3));

        entrega.RegistrarEntrega(fechaRealConOffset);

        Assert.Equal(fechaCreacion, entrega.FechaEntregaReal);
        Assert.Equal(TimeSpan.Zero, entrega.FechaEntregaReal!.Value.Offset);
    }

    [Fact]
    public void RegistrarEntrega_AntesDeLaCreacion_RechazaSinMutarLaEntidad()
    {
        var (fechaCreacion, fechaEstimada) = ObtenerFechasPedido();
        var entrega = new Entrega(fechaCreacion, fechaEstimada);
        entrega.CambiarEstado(EstadoEntrega.Asignada);
        entrega.CambiarEstado(EstadoEntrega.EnTransito);
        var historialAnterior = entrega.Historial.ToArray();

        var excepcion = Assert.Throws<ExcepcionDominio>(
            () => entrega.RegistrarEntrega(fechaCreacion.AddTicks(-1)));

        Assert.Contains("anterior", excepcion.Message);
        Assert.Equal(EstadoEntrega.EnTransito, entrega.Estado);
        Assert.Null(entrega.FechaEntregaReal);
        Assert.Equal(historialAnterior, entrega.Historial);
    }

    [Fact]
    public void RegistrarEntrega_EnElInstanteActual_AceptaElLimiteSuperior()
    {
        var entrega = CrearEntregaEnEstado(EstadoEntrega.EnTransito);
        var instanteActual = DateTimeOffset.UtcNow;

        entrega.RegistrarEntrega(instanteActual);

        Assert.Equal(EstadoEntrega.Entregada, entrega.Estado);
        Assert.Equal(instanteActual, entrega.FechaEntregaReal);
    }

    [Fact]
    public void RegistrarEntrega_DespuesDelInstanteActual_RechazaSinMutarLaEntidad()
    {
        var entrega = CrearEntregaEnEstado(EstadoEntrega.EnTransito);
        var historialAnterior = entrega.Historial.ToArray();

        var excepcion = Assert.Throws<ExcepcionDominio>(
            () => entrega.RegistrarEntrega(DateTimeOffset.UtcNow.AddMinutes(1)));

        Assert.Contains("instante actual", excepcion.Message);
        Assert.Equal(EstadoEntrega.EnTransito, entrega.Estado);
        Assert.Null(entrega.FechaEntregaReal);
        Assert.Equal(historialAnterior, entrega.Historial);
    }

    [Fact]
    public void RegistrarEntrega_DosVeces_RechazaLaSegundaSinSobrescribirLaFecha()
    {
        var entrega = CrearEntregaEnEstado(EstadoEntrega.EnTransito);
        entrega.RegistrarEntrega(DateTimeOffset.UtcNow.AddMinutes(-2));
        var fechaRealAnterior = entrega.FechaEntregaReal;
        var historialAnterior = entrega.Historial.ToArray();

        Assert.Throws<ExcepcionDominio>(
            () => entrega.RegistrarEntrega(DateTimeOffset.UtcNow.AddMinutes(-1)));

        Assert.Equal(EstadoEntrega.Entregada, entrega.Estado);
        Assert.Equal(fechaRealAnterior, entrega.FechaEntregaReal);
        Assert.Equal(historialAnterior, entrega.Historial);
    }

    [Theory]
    [InlineData(EstadoEntrega.Pendiente)]
    [InlineData(EstadoEntrega.Asignada)]
    [InlineData(EstadoEntrega.EnTransito)]
    public void EstaDemorada_EstadoElegible_FechaEstimadaVencidaODentroDelLimite_RetornaTrue(
        EstadoEntrega estado)
    {
        var (fechaCreacion, fechaEstimada) = ObtenerFechasPedido();
        var entrega = new Entrega(fechaCreacion, fechaEstimada);
        AvanzarAEstado(entrega, estado);

        Assert.True(entrega.EstaDemorada(fechaEstimada));
        Assert.True(entrega.EstaDemorada(fechaEstimada.AddTicks(1)));
    }

    [Theory]
    [InlineData(EstadoEntrega.Pendiente)]
    [InlineData(EstadoEntrega.Asignada)]
    [InlineData(EstadoEntrega.EnTransito)]
    public void EstaDemorada_EstadoElegibleAntesDelVencimiento_RetornaFalse(EstadoEntrega estado)
    {
        var (fechaCreacion, fechaEstimada) = ObtenerFechasPedido();
        var entrega = new Entrega(fechaCreacion, fechaEstimada);
        AvanzarAEstado(entrega, estado);

        Assert.False(entrega.EstaDemorada(fechaEstimada.AddTicks(-1)));
    }

    [Theory]
    [InlineData(EstadoEntrega.Entregada)]
    [InlineData(EstadoEntrega.Cancelada)]
    public void EstaDemorada_EstadoNoElegible_RetornaFalse(EstadoEntrega estado)
    {
        var entrega = CrearEntregaEnEstado(estado);

        Assert.False(entrega.EstaDemorada(DateTimeOffset.MaxValue));
    }

    [Fact]
    public void EstaDemorada_ReferenciaConDistintoOffset_ComparaElMismoInstante()
    {
        var (fechaCreacion, fechaEstimada) = ObtenerFechasPedido();
        var entrega = new Entrega(fechaCreacion, fechaEstimada);
        var referenciaMismoInstante = fechaEstimada.ToOffset(TimeSpan.FromHours(-3));

        Assert.True(entrega.EstaDemorada(referenciaMismoInstante));
    }

    [Fact]
    public void EstaDemorada_NoModificaEstadoFechasNiHistorial()
    {
        var entrega = CrearEntrega();
        var historialAnterior = entrega.Historial.ToArray();

        _ = entrega.EstaDemorada(DateTimeOffset.MaxValue);

        Assert.Equal(EstadoEntrega.Pendiente, entrega.Estado);
        Assert.Null(entrega.FechaEntregaReal);
        Assert.Equal(historialAnterior, entrega.Historial);
    }

    [Fact]
    public void Historial_NoPermiteModificarseDesdeLaEntidad()
    {
        var entrega = CrearEntrega();
        entrega.CambiarEstado(EstadoEntrega.Asignada);

        Assert.IsNotType<List<CambioEstadoEntrega>>(entrega.Historial);
    }

    public static IEnumerable<object[]> TodasLasTransiciones()
    {
        var estados = Enum.GetValues<EstadoEntrega>();
        foreach (var estadoActual in estados)
        {
            foreach (var nuevoEstado in estados)
            {
                yield return
                [
                    estadoActual,
                    nuevoEstado,
                    TransicionesPermitidas.Contains((estadoActual, nuevoEstado))
                ];
            }
        }
    }

    private static Entrega CrearEntrega() =>
        new(FechaCreacionDePrueba, FechaEstimadaDePrueba);

    private static Entrega CrearEntregaEnEstado(EstadoEntrega estado)
    {
        var entrega = CrearEntrega();
        AvanzarAEstado(entrega, estado);
        return entrega;
    }

    private static void AvanzarAEstado(Entrega entrega, EstadoEntrega estado)
    {
        switch (estado)
        {
            case EstadoEntrega.Pendiente:
                break;
            case EstadoEntrega.Asignada:
                entrega.CambiarEstado(EstadoEntrega.Asignada);
                break;
            case EstadoEntrega.EnTransito:
                entrega.CambiarEstado(EstadoEntrega.Asignada);
                entrega.CambiarEstado(EstadoEntrega.EnTransito);
                break;
            case EstadoEntrega.Entregada:
                entrega.CambiarEstado(EstadoEntrega.Asignada);
                entrega.CambiarEstado(EstadoEntrega.EnTransito);
                entrega.RegistrarEntrega(DateTimeOffset.UtcNow);
                break;
            case EstadoEntrega.Cancelada:
                entrega.CambiarEstado(EstadoEntrega.Cancelada);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(estado), estado, null);
        }
    }

    private static (DateTimeOffset FechaCreacion, DateTimeOffset FechaEstimada) ObtenerFechasPedido()
    {
        var fechaCreacion = DateTimeOffset.UtcNow.AddDays(-2);
        return (fechaCreacion, fechaCreacion.AddDays(5));
    }

    private static readonly DateTimeOffset FechaCreacionDePrueba =
        DateTimeOffset.UtcNow.AddDays(-10);

    private static readonly DateTimeOffset FechaEstimadaDePrueba =
        FechaCreacionDePrueba.AddDays(20);
}
