using FEP.Application.Clubes;
using FEP.Application.Comun;
using FEP.Application.Integraciones;

namespace FEP.Application.Tests.Integraciones;

/// <summary>Reglas de la fachada Legacy de clubes: limpiar() exacto, paginación de ADO, «NO ELEGIR» y códigos de estado.</summary>
public sealed class ClubesLegacyTests
{
    // ── limpiar() ─────────────────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("Club de Pádel Ejemplo", VarianteLimpiar.B, "CLUB DE PADEL EJEMPLO")]
    [InlineData("info@topclub.es", VarianteLimpiar.B, "INFO@CLUB.ES")]                 // «TOP» desaparece
    [InlineData("https://www.club.es", VarianteLimpiar.B, "HTTPS:::WWW.CLUB.ES")]      // / → :
    [InlineData("  Madrid  ", VarianteLimpiar.B, "  MADRID  ")]                         // B no recorta
    [InlineData("  Madrid  ", VarianteLimpiar.C, "MADRID")]                             // C recorta
    [InlineData("A & B", VarianteLimpiar.D, "A  AND  B")]                               // D: & → « AND »
    [InlineData("A & B", VarianteLimpiar.B, "A & B")]                                   // B no toca el &
    [InlineData("O'Donnell", VarianteLimpiar.A, "O´DONNELL")]
    [InlineData("100%", VarianteLimpiar.B, "100&#37,")]                                 // % → &#37; y luego ; → ,
    [InlineData("100%", VarianteLimpiar.A, "100 AND #37,")]                             // …y en A además & → AND
    [InlineData("Chris Drop", VarianteLimpiar.B, "IS .")]                               // CHR y DROP
    public void Limpiar_reproduce_la_funcion_del_ASP(string entrada, VarianteLimpiar variante, string esperado)
    {
        Assert.Equal(esperado, LimpiarAsp.Aplicar(entrada, variante));
    }

    [Fact]
    public void Limpiar_con_null_devuelve_null_y_Texto_devuelve_vacio()
    {
        Assert.Null(LimpiarAsp.Aplicar(null, VarianteLimpiar.B));
        Assert.Equal(string.Empty, LimpiarAsp.Texto(null, VarianteLimpiar.B));
    }

    // ── Clubes_Fed ────────────────────────────────────────────────────────────────────────────────────

    private sealed class RelojFijo : IReloj
    {
        public DateTimeOffset AhoraUtc => new(2026, 6, 1, 10, 0, 0, TimeSpan.Zero);
        public DateTimeOffset AhoraMadrid => AhoraUtc.ToOffset(TimeSpan.FromHours(2));
        public DateOnly HoyMadrid => new(2026, 6, 1);
    }

    private sealed class RepositorioFalso(params ClubFila[] filas) : IClubesRepository
    {
        public int? AnioPedido { get; private set; }

        private static ClubFila Club(string id, string nombre) => new(id, nombre, 28, "Madrid", "Madrid", null, null, null, null, null, null, null);

        public static RepositorioFalso ConNoElegir() => new(
            Club("0000001", "Uno"), Club("0000002", "Dos"), Club("0000003", "NO ELEGIR"), Club("0000004", "Cuatro"), Club("0000005", "Cinco"));

        public Task<IReadOnlyList<ClubFila>> PorFederacionLegacyAsync(int idFederacion, string? busqueda, OrdenClubesLegacy orden, bool descendente, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubFila>>(filas);

        public Task<IReadOnlyDictionary<string, string?>> RenovacionesAsync(IReadOnlyCollection<string> idsClub, int anio, CancellationToken ct)
        {
            AnioPedido = anio;
            return Task.FromResult<IReadOnlyDictionary<string, string?>>(new Dictionary<string, string?> { ["0000001"] = "S", ["0000002"] = null });
        }

        public Task<IReadOnlyList<ClubFila>> ListadoLegacyAsync(int? idProvincia, string? localidad, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<ClubCercanoFila>> CercanosAsync(double latitud, double longitud, double radioKm, bool soloActivos, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> LocalidadesAsync(int idProvincia, bool soloActivos, CancellationToken ct) => throw new NotSupportedException();
        public Task<(ClubDetalleFila? Club, IReadOnlyList<string> Fotos)> DetalleAsync(string idClub, CancellationToken ct) => throw new NotSupportedException();
        public Task<(int Total, IReadOnlyList<ClubFila> Filas)> BuscarAsync(FiltroClubes filtro, int saltar, int limite, CancellationToken ct) => throw new NotSupportedException();
    }

    private static Task<Resultado<FEP.Contracts.Legacy.ClubesFedLegacy>> Fed(RepositorioFalso repo, string? fed = "13", string? limit = null, string? page = null) =>
        new ClubesLegacy(repo, new RelojFijo()).FedAsync(fed, null, limit, page, null, null, default);

    [Fact]
    public async Task RecordsTotal_es_texto_y_no_cuenta_los_NO_ELEGIR()
    {
        var r = (await Fed(RepositorioFalso.ConNoElegir())).Valor!;

        Assert.Equal("100", r.Result);
        Assert.Equal("4", r.RecordsTotal);
        Assert.Equal(["0000001", "0000002", "0000004", "0000005"], r.Clubes.Select(c => c.Idclub));
    }

    [Fact]
    public async Task La_paginacion_salta_filas_contando_los_NO_ELEGIR_como_ADO()
    {
        // limit=2, page=2: salta 2 filas en bruto (Uno, Dos) y escribe 2 válidas saltándose «NO ELEGIR».
        var r = (await Fed(RepositorioFalso.ConNoElegir(), limit: "2", page: "2")).Valor!;

        Assert.Equal(["0000004", "0000005"], r.Clubes.Select(c => c.Idclub));
    }

    [Fact]
    public async Task Renovado_usa_el_anio_de_Madrid_y_vale_N_sin_fila_y_vacio_con_NULL()
    {
        var repo = RepositorioFalso.ConNoElegir();

        var r = (await Fed(repo)).Valor!;

        Assert.Equal(2026, repo.AnioPedido);
        Assert.Equal(["S", "", "N", "N"], r.Clubes.Select(c => c.Renovado));
    }

    [Theory]
    [InlineData(null, "002")]   // sin Fed: el código que el ASP pretendía (hoy, error 500)
    [InlineData("", "002")]
    public async Task Sin_Fed_responde_002(string? fed, string estado)
    {
        var r = (await Fed(RepositorioFalso.ConNoElegir(), fed)).Valor!;

        Assert.Equal(estado, r.Result);
        Assert.Null(r.RecordsTotal);
    }

    [Fact]
    public async Task Sin_clubes_responde_003()
    {
        Assert.Equal("003", (await Fed(new RepositorioFalso())).Valor!.Result);
    }

    [Theory]
    [InlineData("abc", null, null)]
    [InlineData("13", "0", null)]
    [InlineData("13", null, "x")]
    public async Task Fed_limit_o_page_no_validos_son_error_de_validacion(string fed, string? limit, string? page)
    {
        Assert.False((await Fed(RepositorioFalso.ConNoElegir(), fed, limit, page)).EsValido);
    }
}
