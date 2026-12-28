using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using FEP.Application.Competicion;
using FEP.Application.Integraciones;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Legacy;

/// <summary>
/// Datos_Torneo: la fachada responde el MISMO JSON que la API antigua para los mismos datos (textos con limpiar C,
/// escape + limpia2, descripciones heredadas, visibilidad por los flags del desglose…) y la cara nueva
/// <c>/api/v1/competicion/torneos/{id}</c> los datos tal cual, sin el móvil de los jueces y solo de torneos visibles.
/// </summary>
public sealed class DatosTorneoLegacyTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string C = "Org_id=ORG&Secret_Key=CLAVE";

    private sealed class Falsos : IDatosTorneoRepository, ICredencialesLegacy
    {
        public Task<int?> ValidarAsync(string? orgId, string? secretKey, CancellationToken ct) =>
            Task.FromResult<int?>(secretKey != "CLAVE" ? null : orgId == "ORG" ? 1 : orgId == "ORG14" ? 14 : null);

        public Task<TorneoDatosFila?> TorneoAsync(int idPrueba, CancellationToken ct) => Task.FromResult(idPrueba switch
        {
            4001 => new TorneoDatosFila(
                4001, 1, 2027, "Open Pádel/Top", new DateTime(2027, 1, 10), new DateTime(2027, 1, 12), "28", "Madrid ", "S",
                "PAREJAS   ", "padel", "Línea 1\r\nPremios 2022 \"top\"", new DateTime(2027, 1, 5, 21, 0, 0), null,
                "Club de Pádel", "C/ Mayor 1", "0280001", "40.4168 ", "-3.7038", "https://club.example/", "N", "cartel.jpg",
                "S", "N", null, "Obs", null, "Seg\tA", null,
                "<p><strong>Cambio de horario</strong> <a href=\"https://www.padelfederacion.es/x.pdf\" onclick=\"robar()\">aqu&iacute;</a></p><script>alert(1)</script><a href=\"javascript:alert(2)\">mal</a>"),
            4002 => new TorneoDatosFila(
                4002, 1, 2027, "Liga Equipos", new DateTime(2027, 2, 1), new DateTime(2027, 5, 1), "41", "Sevilla", "N",
                "EQUIPOS", "PADEL", null, new DateTime(2027, 1, 20, 12, 0, 0), new DateTime(2027, 1, 15, 12, 0, 0),
                null, null, null, null, null, null, "S", null, "N", "S", null, null, null, null, 2),
            4003 => new TorneoDatosFila(
                4003, 0, 2027, "Liga de federaciones", new DateTime(2027, 2, 1), new DateTime(2027, 5, 1), "41", "Sevilla", "S",
                "EQUIPOS", "ABSOLUTO", null, new DateTime(2027, 1, 20, 12, 0, 0), new DateTime(2027, 1, 15, 12, 0, 0),
                null, null, null, null, null, null, "S", null, "S", "N", null, null, null, null, 2, ClaseEquipos: "AUTONOMICA"),
            4004 => new TorneoDatosFila(
                4004, 0, 2027, "Circuito inclusivo", new DateTime(2027, 2, 1), new DateTime(2027, 2, 2), "28", "Madrid", "S",
                "PAREJAS", "ABSOLUTO", null, new DateTime(2027, 1, 20, 12, 0, 0), null,
                null, null, null, null, null, null, "N", null, "S", "N", null, null, null, null, null, Circuito: "INCLUSIVO "),
            4005 => new TorneoDatosFila(
                4005, 0, 2027, "Clasificatorio territorial", new DateTime(2027, 2, 1), new DateTime(2027, 2, 2), "28", "Varias", "S",
                "PAREJAS", "MENORES ", null, new DateTime(2027, 1, 20, 12, 0, 0), null,
                null, null, null, null, null, null, "N", null, "S", "N", null, null, null, null, null),
            4015 => new TorneoDatosFila(
                4015, 0, 2019, "Open Nacional", new DateTime(2019, 2, 1), new DateTime(2019, 2, 2), "28", "Madrid", "S",
                "PAREJAS", "ABSOLUTO", null, new DateTime(2019, 1, 20, 12, 0, 0), null,
                null, null, null, null, null, null, "N", null, "S", "N", null, null, null, null, null, Circuito: "SILLA "),
            _ => (TorneoDatosFila?)null,
        });

        public Task<IReadOnlyList<ClasificatorioFila>> ClasificatoriosAsync(int idPrueba, CancellationToken ct) => idPrueba == 4005
            ? Task.FromResult<IReadOnlyList<ClasificatorioFila>>([new(4006, 1, "MADRID ", " Clasificatorio Madrid ", new DateTime(2027, 2, 1), new DateTime(2027, 2, 2), " ")])
            : throw new InvalidOperationException("Solo se piden en los de menores de la FEP");

        public Task<bool> HayInscripcionesDeLigaAsync(int idPrueba, CancellationToken ct) => Task.FromResult(false);

        public Task<IReadOnlyList<CategoriaInscripcionFila>> CategoriasDesgloseAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CategoriaInscripcionFila>>([new(
                null, "ABSOLUTO ", "M", "S", 15.5m, 1900, 2012, 0, 0, 0m, 7.5m,
                0, null, 13, "Madrid", null, null, 99, null, "S", "N", null)]);

        public Task<IReadOnlyList<CategoriaInscripcionFila>> CategoriasLigaInscritasAsync(int idPrueba, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<CategoriaInscripcionFila>> CategoriasLigaAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CategoriaInscripcionFila>>([new(
                7, "Primera Equipos", idPrueba == 4003 ? "M " : "X", "N", 100m, 1900, 2012, 0, 0, 0m, 7m,
                1, "Andalucía", 0, null, 41, "Sevilla", 0, null, "S", "S", "N")]);

        public Task<IReadOnlyList<JuezFila>> JuecesAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<JuezFila>>(idPrueba == 4001 ? [new("Marta Ñúñez", "600 000 000", "juez árbitro")] : []);

        public Task<DirectoTorneoFila> DirectoAsync(int idPrueba, CancellationToken ct) => Task.FromResult(idPrueba == 4001
            ? new DirectoTorneoFila([new MarcadorFila(12, "AbC123 ", true, "https://www.youtube.com/live/AbCdEfGhIj1?si=x"), new MarcadorFila(null, "x y", true, "https://youtu.be/ZyXwVuTsRq2"),
                new MarcadorFila(13, "  "), new MarcadorFila(14, "OCULTO", false, "<iframe src=\"https://www.youtube.com/embed/ZyXwVuTsRq3\">"), new MarcadorFila(15, "Z", true, "sin enlace youtu")], "S ",
                "<iframe width=\"560\" src=\"https://www.youtube.com/embed/LC3hm8qtWRQ?si=w6Vw26JaGa1e-bEr\"></iframe>")
            : new DirectoTorneoFila([], "N", "https://youtu.be/LC3hm8qtWRQ"));

        public Task<IReadOnlyList<DocumentoTorneoFila>> DocumentosAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DocumentoTorneoFila>>(idPrueba == 4001 ? [new("reglamento.pdf", "Reglamento ")] : []);

        public Task<(IReadOnlyList<GrupoCuadrosFila> Grupos, IReadOnlyList<CuadroTorneoFila> Cuadros)> CuadrosAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult<(IReadOnlyList<GrupoCuadrosFila>, IReadOnlyList<CuadroTorneoFila>)>(idPrueba != 4001 ? ([], []) : (
                [new("M", "ABSOLUTO")],
                [
                    new("M", "ABSOLUTO", 1, "Final", false, null, false, 4, 2, true, null, "Absoluto", null),
                    new("M", "ABSOLUTO", 1, "Consola", false, null, false, 2, 1, true, null, "Absoluto", null),      // oculta (VerPrimeraC = N)
                    new("M", "ABSOLUTO", 1, "GrupoA", false, null, false, 1, 1, true, 5, "Absoluto", null),          // CatLiga sin categoría → «null»
                    new("M", "ABSOLUTO", 2, "Final", true, "Segunda  ", false, 2, 2, true, null, "Absoluto", null),  // sin VerSegunda: oculta
                    new("M", "ABSOLUTO", 9, "Liguilla", false, null, false, 0, 0, false, null, null, null),          // sin flag: visible
                ]));

        public Task<IReadOnlyDictionary<(string Genero, string Tipo), IReadOnlyDictionary<string, object?>>> DesglosesAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<(string, string), IReadOnlyDictionary<string, object?>>>(
                new Dictionary<(string, string), IReadOnlyDictionary<string, object?>>
                {
                    [("M", "ABSOLUTO")] = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["VerPrimera"] = "S", ["VerPrimeraC"] = "N", ["VerGrupoA"] = "S",
                    },
                });
    }

    private WebApplicationFactory<Program> Api() => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        var falsos = new Falsos();
        s.AddSingleton<IDatosTorneoRepository>(falsos);
        s.AddSingleton<ICredencialesLegacy>(falsos);
    }));

    private async Task<string> Get(string ruta) => await Api().CreateClient().GetStringAsync(new Uri(ruta, UriKind.Relative));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    [Fact]
    public async Task Responde_lo_mismo_que_el_ASP()
    {
        IgualQue("""
            {"result":"100","Torneo":[{"id":4001,"federacion":1,"Nombre":"OPEN PADEL:","Club":"CLUB DE PADEL","IdClub":"0280001",
             "direccionClub":"C: MAYOR 1","Provincia":"28","webClub":"HTTPS:::CLUB.EXAMPLE:","FechaIni":"10/01/2027","FechaFin":"12/01/2027",
             "FechaFinInscripcion":"05/01/2027 21:00","Lugar":"Madrid","Latitud":"40.4168","Longitud":"-3.7038","TipoTorneo":"PAREJAS",
             "Modalidad":"PADEL","Cartel":"https://padelfederacion.es/Paginas/Torneos/2027/cartel.jpg","PagoTPV":"SI","SolicitaWC":"NO",
             "SolicitaCoach":0,"InfoAdicional":"Línea 1Premios 20' 'top'","TextoInfoFormulario":"","TextoInfoObservaciones":"Obs",
             "TextoInfoImagen":"","TextoInfoSeguridad":"SegA",
             "CategoriasCuadro":[
               {"catinscripcion":"ABSOLUTO","genero":"M","cat":"ABSOLUTO","nivel":1,"cuadro":"FINAL","descripcioncuadro":"","numparejas":4,"tamano_cuadro":2},
               {"catinscripcion":"NULL","genero":"M","cat":"ABSOLUTO","nivel":1,"cuadro":"GrupoA","descripcioncuadro":"1ª Categoría consolación Masculina","numparejas":1,"tamano_cuadro":1},
               {"catinscripcion":"ABSOLUTO","genero":"M","cat":"ABSOLUTO","nivel":9,"cuadro":"LIGUILLA","descripcioncuadro":"Segunda","numparejas":0,"tamano_cuadro":0}],
             "CategoriasInscripcion":[{"idcategoria":"ABSOLUTO","genero":"M","descripcioninscripcion":"ABSOLUTO MASCULINO","cuota":15.5,
               "SinLicencia":false,"EdadMaxima":1900,"EdadMinima":2012,"RankingMinimo":0,"RankingMaximo":0,"SunpadMinimo":0.00,"SunpadMaximo":7.50,
               "ResidenciaAutonomia":"","ClubAutonomia":"Madrid","ResidenciaProvincia":"","ClubProvincia":"","Comunitarios":true,
               "Extranjeros":false,"Residentes":true,"puedeInscribirse":true}],
             "Juez":[{"nombre":"MARTA ÑUÑEZ","telefono":"600 000 000","tipo":"JUEZ ARBITRO"}],
             "DocumentosInteres":[{"nombre":"Reglamento","enlace":"https://www.padelfederacion.es/Paginas/Torneos/2027/reglamento.pdf"}]}]}
            """, await Get("/API/Produccion/Datos_Torneo?IdTorneo=4001&" + C));
    }

    [Fact]
    public async Task Por_equipos_sin_club_y_de_liga_cambian_fechas_club_categorias_y_cuadros()
    {
        var torneo = JsonNode.Parse(await Get("/API/Produccion/Datos_Torneo?IdTorneo=4002&" + C))!["Torneo"]![0]!;

        Assert.Equal(("null", "NULL", "NULL", ""), ((string)torneo["IdClub"]!, (string)torneo["direccionClub"]!, (string)torneo["webClub"]!, (string)torneo["Club"]!));
        Assert.Equal(("15/01/2027 12:00", "20/01/2027 12:00"), ((string)torneo["FechaFinInscripcion"]!, (string)torneo["FechaFinJugadores"]!));
        Assert.Null(torneo["CategoriasCuadro"]);
        Assert.Equal(("7", "Primera Equipos", "Andalucía"),
            ((string)torneo["CategoriasInscripcion"]![0]!["idcategoria"]!, (string)torneo["CategoriasInscripcion"]![0]!["descripcioninscripcion"]!,
             (string)torneo["CategoriasInscripcion"]![0]!["ResidenciaAutonomia"]!));
        Assert.Equal(2, (int)torneo["SolicitaCoach"]!);
        Assert.False(torneo.AsObject().ContainsKey("InfoAdicional"));   // sin texto
    }

    [Fact]
    public async Task La_federacion_14_no_recibe_InfoAdicional()
    {
        var torneo = JsonNode.Parse(await Get("/API/Produccion/Datos_Torneo?IdTorneo=4001&Org_id=ORG14&Secret_Key=CLAVE"))!["Torneo"]![0]!;

        Assert.False(torneo.AsObject().ContainsKey("InfoAdicional"));
        Assert.True(torneo.AsObject().ContainsKey("TextoInfoFormulario"));
    }

    [Theory]
    [InlineData("Datos_Torneo?IdTorneo=4001", """{"result":"001","Torneo":[]}""")]
    [InlineData("Datos_Torneo?" + C, """{"result":"002","Torneo":[]}""")]              // hoy, 500
    [InlineData("Datos_Torneo?IdTorneo=9999&" + C, """{"result":"009","Torneo":[]}""")]
    public async Task Responde_los_estados_del_ASP(string ruta, string esperado)
    {
        IgualQue(esperado, await Get("/API/Produccion/" + ruta));
    }

    [Fact]
    public async Task Un_IdTorneo_en_texto_es_un_400_y_no_un_500()
    {
        var respuesta = await Api().CreateClient().GetAsync(new Uri("/API/Produccion/Datos_Torneo?IdTorneo=abc&" + C, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("Línea\r\n\tdos", "Línea0D0A09dos")]
    [InlineData("a\"b\\c", "a22b5Cc")]
    public void Escape_cambia_controles_comillas_y_barras_por_su_codigo(string entrada, string esperado)
    {
        Assert.Equal(esperado, DatosTorneoLegacy.Escape(entrada));
    }

    [Theory]
    [InlineData("Línea0D0A09dos", "Líneados")]
    [InlineData("Año 2009 y 2022", "Año 20 y 20'")]   // se come dígitos reales, como hoy
    public void Limpia2_quita_los_codigos_y_tambien_digitos_reales(string entrada, string esperado)
    {
        Assert.Equal(esperado, DatosTorneoLegacy.Limpia2(entrada));
    }

    // ── Cara nueva ────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task La_ficha_de_una_liga_por_equipos_dice_la_cuota_que_se_cobra()
    {
        var ficha = await Api().CreateClient().GetFromJsonAsync<JsonElement>(new Uri("/api/v1/competicion/torneos/4003", UriKind.Relative));

        Assert.True(ficha.GetProperty("liga").GetBoolean());
        Assert.Equal("Primera Equipos", ficha.GetProperty("categorias")[0].GetProperty("nombre").GetString());
        Assert.Equal(15.5m, ficha.GetProperty("categorias")[0].GetProperty("cuota").GetDecimal());   // la del desglose, no los 100 de la liga
    }

    [Theory]
    [InlineData(4003, "absoluto")]
    [InlineData(4015, "silla")]   // su modalidad también es ABSOLUTO
    public async Task La_ficha_dice_el_grupo_del_torneo(int id, string grupo)
    {
        var ficha = await Api().CreateClient().GetFromJsonAsync<JsonElement>(new Uri($"/api/v1/competicion/torneos/{id}", UriKind.Relative));

        Assert.Equal(grupo, Assert.Single(ficha.GetProperty("grupos").EnumerateArray()).GetString());
    }

    [Theory]
    [InlineData(4001, false)]
    [InlineData(4004, true)]
    public async Task La_ficha_dice_si_el_torneo_es_del_circuito_inclusivo(int id, bool inclusivo)
    {
        var ficha = await Api().CreateClient().GetFromJsonAsync<JsonElement>(new Uri($"/api/v1/competicion/torneos/{id}", UriKind.Relative));

        Assert.Equal(inclusivo, ficha.GetProperty("inclusivo").GetBoolean());
        Assert.False(ficha.GetProperty("inscripcionWeb").GetBoolean());
    }

    [Fact]
    public async Task La_ficha_del_torneo_que_agrupa_los_clasificatorios_los_trae_por_federacion()
    {
        var ficha = await Api().CreateClient().GetFromJsonAsync<JsonElement>(new Uri("/api/v1/competicion/torneos/4005", UriKind.Relative));

        var c = Assert.Single(ficha.GetProperty("clasificatorios").EnumerateArray());
        Assert.Equal((4006, 1, "MADRID", "Clasificatorio Madrid", "2027-02-01"), (c.GetProperty("id").GetInt32(), c.GetProperty("federacion").GetInt32(),
            c.GetProperty("nombreFederacion").GetString(), c.GetProperty("nombre").GetString(), c.GetProperty("fechaInicio").GetString()));
        Assert.Equal(JsonValueKind.Null, c.GetProperty("ciudad").ValueKind);
    }

    [Fact]
    public async Task La_ficha_nueva_trae_los_datos_tal_cual_y_los_jueces_sin_movil()
    {
        var ficha = await Api().CreateClient().GetFromJsonAsync<JsonElement>(new Uri("/api/v1/competicion/torneos/4001", UriKind.Relative));

        Assert.Equal("Open Pádel/Top", ficha.GetProperty("nombre").GetString());
        Assert.Equal("Línea 1\r\nPremios 2022 \"top\"", ficha.GetProperty("infoAdicional").GetString());
        // Notificaciones de la gestión: HTML saneado (sin script, onclick ni javascript:), el enlace al PDF se queda.
        var notificaciones = ficha.GetProperty("notificaciones").GetString()!;
        Assert.Contains("<strong>Cambio de horario</strong>", notificaciones, StringComparison.Ordinal);
        Assert.Contains("href=\"https://www.padelfederacion.es/x.pdf\"", notificaciones, StringComparison.Ordinal);
        Assert.DoesNotContain("script", notificaciones, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick", notificaciones, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("javascript", notificaciones, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(40.4168m, ficha.GetProperty("club").GetProperty("latitud").GetDecimal());
        Assert.Equal("ABSOLUTO", ficha.GetProperty("categorias")[0].GetProperty("id").GetString());
        Assert.True(ficha.GetProperty("categorias")[0].GetProperty("exigeLicenciaRenovada").GetBoolean());
        var juez = ficha.GetProperty("jueces")[0];
        Assert.Equal("Marta Ñúñez", juez.GetProperty("nombre").GetString());
        Assert.False(juez.TryGetProperty("telefono", out _));
        Assert.False(juez.TryGetProperty("movil", out _));
        // Vídeo de la gestión (iframe → enlace watch) y marcadores visibles con su partido (sin clave u ocultos, fuera).
        Assert.Equal("https://www.youtube.com/watch?v=LC3hm8qtWRQ", ficha.GetProperty("videoUrl").GetString());
        var marcadores = ficha.GetProperty("marcadores");
        Assert.Equal(3, marcadores.GetArrayLength());
        Assert.Equal((12, "https://www.padelfederacion.es/ArbitrajeCtoFep.asp?Id=AbC123"), (marcadores[0].GetProperty("idPartido").GetInt32(), marcadores[0].GetProperty("url").GetString()));
        Assert.Equal(JsonValueKind.Null, marcadores[1].GetProperty("idPartido").ValueKind);
        Assert.False(marcadores[0].GetProperty("enJuego").GetBoolean());   // el torneo aún no ha empezado
        Assert.Equal("https://www.padelfederacion.es/ArbitrajeCtoFep.asp?Id=x%20y", marcadores[1].GetProperty("url").GetString());
        // Retransmisión de cada partido (del arbitraje activo, aunque su marcador esté oculto); sin partido o sin enlace, fuera.
        var videos = ficha.GetProperty("videos").EnumerateArray()
            .Select(v => (v.GetProperty("idPartido").GetInt32(), v.GetProperty("url").GetString())).ToList();
        Assert.Equal([(12, "https://www.youtube.com/watch?v=AbCdEfGhIj1"), (14, "https://www.youtube.com/watch?v=ZyXwVuTsRq3")], videos);
        // Todos los partidos con marcador (publicado o no, con clave o no) se retransmiten.
        Assert.Equal([12, 13, 14, 15], ficha.GetProperty("retransmitidos").EnumerateArray().Select(v => v.GetInt32()));
    }

    [Theory]
    [InlineData(4002)]   // no visible
    [InlineData(9999)]   // no existe
    public async Task La_ficha_nueva_de_un_torneo_oculto_o_inexistente_es_404(int id)
    {
        var respuesta = await Api().CreateClient().GetAsync(new Uri($"/api/v1/competicion/torneos/{id}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }
}
