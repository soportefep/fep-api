using FEP.Application.Integraciones;
using FEP.Application.Rankings;
using FEP.Contracts.Legacy;

namespace FEP.Application.Tests.Integraciones;

/// <summary>
/// Reglas de rankings (comunes y de la fachada Legacy): variante E de limpiar(), formato de VBScript, rankings agrupados
/// de Madrid, posición provincial, torneos que suman del historial y estados de cada operación.
/// </summary>
public sealed class RankingsLegacyTests
{
    // ── limpiar() y formato ───────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("Chris Drop", VarianteLimpiar.A, "IS .")]       // A quita CHR
    [InlineData("Chris Drop", VarianteLimpiar.E, "CHRIS .")]    // E (RankingFinal) no
    [InlineData("  Ana Peña  ", VarianteLimpiar.E, "ANA PEÑA")]  // E recorta y no toca la Ñ
    [InlineData("A & B", VarianteLimpiar.E, "A  AND  B")]
    public void La_variante_E_es_la_A_sin_quitar_CHR(string entrada, VarianteLimpiar variante, string esperado)
    {
        Assert.Equal(esperado, LimpiarAsp.Aplicar(entrada, variante));
    }

    [Fact]
    public void El_formato_de_VBScript_es_el_espanol()
    {
        Assert.Equal("02/11/2026", FormatoVb.Fecha(new DateTime(2026, 11, 2)));
        Assert.Equal("02/11/2026 9:05:00", FormatoVb.Fecha(new DateTime(2026, 11, 2, 9, 5, 0)));
        Assert.Equal("", FormatoVb.Fecha(null));
        Assert.Equal("1500,4", FormatoVb.Numero(1500.40m));
        Assert.Equal("1500", FormatoVb.Numero(1500.00m));
        Assert.Equal(801d, FormatoVb.SinDecimales(800.50m));   // las mitades, hacia fuera
        Assert.Equal(12d, FormatoVb.Json(12.0000m));
        Assert.Equal("Nov", FormatoVb.Mes(11));
    }

    // ── Reglas comunes ────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void Madrid_tiene_dos_rankings_que_juntan_varios_tipos()
    {
        Assert.Equal([114, 116, 118, 120, 122, 124], ReglasRankings.Tipos(13, 125));
        Assert.Equal([115, 117, 119, 121], ReglasRankings.Tipos(13, 126));
        Assert.Equal([125], ReglasRankings.Tipos(1, 125));
    }

    [Fact]
    public void Canarias_filtra_por_la_provincia_de_la_ficha_y_el_resto_por_la_del_club()
    {
        Assert.Equal((null, 35), ReglasRankings.FiltroProvincia(6, 35));
        Assert.Equal((28, null), ReglasRankings.FiltroProvincia(13, 28));
        Assert.Equal((null, null), ReglasRankings.FiltroProvincia(13, 0));
    }

    private static PuestoFila Puesto(decimal? puntos) => new(101, 1, 9, "X", null, 1, 1, 1, puntos);

    [Fact]
    public void La_posicion_provincial_cuenta_filas_y_los_empates_de_puntos_redondeados_la_comparten()
    {
        // 899,6 y 900 se redondean a 900 (CLng): empatan.
        var posiciones = ReglasRankings.PosicionesProvinciales([Puesto(1200.5m), Puesto(900m), Puesto(899.6m), Puesto(100m)]);

        Assert.Equal([1, 2, 2, 4], posiciones);
    }

    [Fact]
    public void Si_el_primero_tiene_0_puntos_queda_sin_posicion_como_en_el_ASP()
    {
        Assert.Equal([null, 2], ReglasRankings.PosicionesProvinciales([Puesto(0m), Puesto(5m)]));
    }

    private static HistorialFila Fila(int id, decimal? puntos, string? fecha, bool cuenta = true) =>
        new(id, 2026, "T", fecha is null ? null : DateTime.Parse(fecha, System.Globalization.CultureInfo.InvariantCulture), null, null, puntos, null, cuenta);

    [Fact]
    public void Suman_los_N_que_cuentan_con_mas_puntos_y_a_igualdad_el_mas_reciente()
    {
        var filas = new[]
        {
            Fila(1, 300, "2026-01-01"), Fila(2, 300, "2026-02-01"), Fila(3, 500, "2026-03-01"), Fila(4, 900, "2026-04-01", cuenta: false),
        };

        Assert.Equal([3, 2], ReglasRankings.TorneosQueSuman(filas, 2).Order().Reverse());
        Assert.Empty(ReglasRankings.TorneosQueSuman(filas, 0));
    }

    // ── Fachada ───────────────────────────────────────────────────────────────────────────────────────

    private sealed class Repositorio : IRankingsRepository
    {
        public bool HistorialPedido { get; private set; }

        public Task<IReadOnlyList<RankingTipoFila>> TiposAsync(int idFederacion, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<RankingTipoFila>> TiposDeJugadorAsync(int licencia, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<PuestoFila>> ClasificacionAsync(int idFederacion, IReadOnlyCollection<int> tipos, int? provinciaClub, int? provinciaFicha, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PuestoFila>>([
                new(101, 900002, 1, "Luis Ejemplo", null, 5, 1500, 2, 1200.5m),
                new(101, 900001, 5, "Ana Ejemplo", "x0000001a ", 3, 900, 3, 900m)]);

        public Task<IReadOnlyList<PuestoFepFila>> ClasificacionFepAsync(int tipo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PuestoFepFila>>([]);

        public Task<(IReadOnlyList<PuestoUnicoFila> Puestos, IReadOnlyList<TorneoSumandoFila> Torneos)> RankingUnicoAsync(int tipo, CancellationToken ct) =>
            Task.FromResult<(IReadOnlyList<PuestoUnicoFila>, IReadOnlyList<TorneoSumandoFila>)>(([], []));

        public Task<IReadOnlyList<PuntosTorneoFila>> PuntosTorneoAsync(int idPrueba, int idFederacion, int tipo, CancellationToken ct) => throw new NotSupportedException();

        public Task<int?> FederacionDeJugadorAsync(int licencia, CancellationToken ct) => Task.FromResult<int?>(null);

        public Task<(IReadOnlyList<HistorialFila> Filas, int TorneosAverage)> HistorialAsync(int licencia, int tipo, int idFederacion, CancellationToken ct)
        {
            HistorialPedido = true;
            return Task.FromResult<(IReadOnlyList<HistorialFila>, int)>(([], 0));
        }
    }

    [Fact]
    public async Task RankingFinal_con_provincia_recalcula_la_posicion_y_limpia_nombre_y_dni()
    {
        var resultado = await new RankingsLegacy(new Repositorio()).FinalAsync("101", "13", "28", default);
        var puestos = resultado.Valor!.RankingFinal;

        Assert.Equal([1, 2], puestos.Select(p => p.Posicion));            // sin provincia serían 1 y 5
        Assert.Equal(["", "X0000001A"], puestos.Select(p => p.Dni));      // NULL → «»
        Assert.Equal("LUIS EJEMPLO", puestos[0].Jugador);
    }

    [Theory]
    [InlineData("1O1", "13", null)]
    [InlineData("101", "13", "MADRID")]
    public async Task RankingFinal_con_un_numero_en_texto_es_un_400_y_no_un_500(string numRanking, string federacion, string? provincia)
    {
        var resultado = await new RankingsLegacy(new Repositorio()).FinalAsync(numRanking, federacion, provincia, default);

        Assert.False(resultado.EsValido);
    }

    [Fact]
    public async Task RankingTorneo_sin_idtorneo_responde_002()
    {
        var resultado = await new RankingsLegacy(new Repositorio()).TorneoAsync("101", "13", "  ", default);

        Assert.Equal("002", resultado.Valor!.Result);
    }

    [Fact]
    public async Task RankingHistorial_sin_licencia_de_jugador_responde_OK_vacio_sin_consultar_mas()
    {
        var repositorio = new Repositorio();
        var resultado = await new RankingsLegacy(repositorio).HistorialAsync("900009", "101", default);

        Assert.Equal("OK", resultado.Valor!.Result);
        Assert.Empty(resultado.Valor.RankingHistorial);
        Assert.False(repositorio.HistorialPedido);
    }

    [Fact]
    public async Task Ranking_FEP_sin_filas_responde_005_en_vez_de_un_500()
    {
        var resultado = await new RankingsLegacy(new Repositorio()).FepAsync("10000", default);

        var fep = resultado.Valor!;
        Assert.Equal(("005", "10000", "", ""), (fep.Resultado, fep.IdRanking, fep.Ranking, fep.FechaRankeo));
        Assert.Empty(fep.Deportistas);
    }

    [Theory]
    [InlineData("ABSOLUTO", "M", 10000)]
    [InlineData("ABSOLUTO", "F", 10001)]
    [InlineData("JUNIOR", "X", 4001)]     // cualquier género que no sea M es femenino
    [InlineData("BENJAMIN", "M", 8000)]
    [InlineData("VETERANO", "M", null)]
    public void El_ranking_unico_sale_de_la_categoria_y_el_genero(string categoria, string genero, int? tipo)
    {
        Assert.Equal(tipo, RankingsLegacy.TipoUnico(categoria, genero));
    }

    [Fact]
    public async Task FCP_Rnk_FEP_sin_datos_responde_Ranking_no_generado_y_con_categoria_desconocida_un_400()
    {
        var legacy = new RankingsLegacy(new Repositorio());

        var sinDatos = Assert.IsType<RankingUnicoErrorLegacy>((await legacy.UnicoAsync("M", "ABSOLUTO", default)).Valor);
        Assert.Equal("Ranking no generado", sinDatos.Result);
        Assert.False((await legacy.UnicoAsync("M", "VETERANO", default)).EsValido);
    }
}
