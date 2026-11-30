using System.Net;
using System.Text.Json.Nodes;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Application.Integraciones;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Legacy;

/// <summary>Inscritos, Listado_Insc, Listado_Eliminados y Coach_Autorizados: el MISMO JSON que la API antigua.</summary>
public sealed class InscritosLegacyTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string C = "Org_id=ORG&Secret_Key=CLAVE";
    private const string C1004 = "Org_id=ORG1004&Secret_Key=CLAVE";

    private static InscripcionFila Inscripcion(int id, string? jug2Licencia = "900005", decimal? ptPareja = 150.5m, string? aleatorio = "AA 01 ",
        string? genero = "M", string? wildcard = "N") =>
        new(id, new DateTime(2026, 11, 2, 10, 32, 0), new DateTime(2026, 11, 6, 12, 0, 0), genero, "ABSOLUTO ", aleatorio, wildcard, ptPareja, 80m, null,
            900001, "Ana", "Ejemplo", "X0000001A ", "600000001", "ana@ejemplo.test", "15/03/2010", "MAD",
            jug2Licencia is null ? null : int.Parse(jug2Licencia, System.Globalization.CultureInfo.InvariantCulture), "Óscar", "Ejemplo",
            null, null, null, null, null,
            "123", "345", "ABC", "1000", "TPV-1", "0000");

    private sealed class Falsos : IInscritosRepository, IDatosTorneoRepository, ICredencialesLegacy, IReloj
    {
        public DateTimeOffset AhoraUtc => new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
        public DateTimeOffset AhoraMadrid => AhoraUtc.ToOffset(TimeSpan.FromHours(1));
        public DateOnly HoyMadrid => new(2026, 11, 30);

        public Task<int?> ValidarAsync(string? orgId, string? secretKey, CancellationToken ct) =>
            Task.FromResult<int?>(secretKey != "CLAVE" ? null : orgId == "ORG" ? 1 : orgId == "ORG1004" ? 1004 : null);

        public Task<(bool Existe, DateTime? FechaInscripcion, int? Anio)> TorneoAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult(idPrueba switch
            {
                5001 => (true, (DateTime?)new DateTime(2026, 12, 20), (int?)2027),
                5002 => (true, new DateTime(2026, 10, 1), 2027),
                _ => (false, (DateTime?)null, (int?)null),
            });

        public Task<IReadOnlyList<InscripcionFila>> InscritosAsync(int idPrueba, string? genero, string? categoria, int? catLiga, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<InscripcionFila>>([Inscripcion(9001), Inscripcion(9002, jug2Licencia: "0", ptPareja: null)]);

        public Task<IReadOnlyList<InscripcionFila>> ListadoAsync(int idPrueba, string? categoria, string? genero, OrdenListadoInscritos orden, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<InscripcionFila>>(orden == OrdenListadoInscritos.SinFiltros ? [] : [Inscripcion(9001)]);

        public Task<IReadOnlyList<InscripcionFila>> SorteoAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<InscripcionFila>>([
                Inscripcion(9012, aleatorio: "SORTEO-2", wildcard: "S"), Inscripcion(9011, aleatorio: "SORTEO-1"),
                Inscripcion(9013, aleatorio: "SORTEO-3"), Inscripcion(9014, aleatorio: "SORTEO-4"), Inscripcion(9015, aleatorio: "SORTEO-5")]);

        public Task<IReadOnlyList<InscripcionFila>> EliminadasAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<InscripcionFila>>(idPrueba == 5001 ? [Inscripcion(9005, aleatorio: "EE05 ")] : []);

        public Task<IReadOnlyList<CoachFila>> CoachesAsync(int idPrueba, int? anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CoachFila>>(anio == 2027 && idPrueba == 5001 ? [new(900002, "Luis Ejemplo Ensayo")] : []);

        // Tamaños del cuadro del sorteo: 2 parejas en la Primera y 2 en la Previa; la 5ª no cabe (hereda «Previa»).
        public Task<IReadOnlyDictionary<(string Genero, string Tipo), IReadOnlyDictionary<string, object?>>> DesglosesAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<(string, string), IReadOnlyDictionary<string, object?>>>(idPrueba != 5002
                ? new Dictionary<(string, string), IReadOnlyDictionary<string, object?>>()
                : new Dictionary<(string, string), IReadOnlyDictionary<string, object?>>
                {
                    [("M", "ABSOLUTO")] = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Cat1"] = 4, ["Cat1Byes"] = 1, ["Cat1Letras"] = 1, ["CatPrevia"] = 2, ["CatPreviaByes"] = 0, ["CatPreviaLetras"] = 0,
                    },
                });

        Task<TorneoDatosFila?> IDatosTorneoRepository.TorneoAsync(int idPrueba, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> HayInscripcionesDeLigaAsync(int idPrueba, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<CategoriaInscripcionFila>> CategoriasDesgloseAsync(int idPrueba, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<CategoriaInscripcionFila>> CategoriasLigaInscritasAsync(int idPrueba, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<CategoriaInscripcionFila>> CategoriasLigaAsync(int idPrueba, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<JuezFila>> JuecesAsync(int idPrueba, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<DocumentoTorneoFila>> DocumentosAsync(int idPrueba, CancellationToken ct) => throw new NotSupportedException();
        public Task<(IReadOnlyList<GrupoCuadrosFila> Grupos, IReadOnlyList<CuadroTorneoFila> Cuadros)> CuadrosAsync(int idPrueba, CancellationToken ct) => throw new NotSupportedException();
    }

    private WebApplicationFactory<Program> Api() => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        var falsos = new Falsos();
        s.AddSingleton<IInscritosRepository>(falsos);
        s.AddSingleton<IDatosTorneoRepository>(falsos);
        s.AddSingleton<ICredencialesLegacy>(falsos);
        s.AddSingleton<IReloj>(falsos);
    }));

    private async Task<string> Get(string ruta) =>
        await Api().CreateClient().GetStringAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    [Fact]
    public async Task Inscritos_responde_lo_mismo_que_el_ASP()
    {
        IgualQue("""
            {"result":"100","Inscritos":[
              {"Numero":9001,"Fecha":"02/11/2026","Jug1":"Ejemplo, Ana","Jug1_Ranking":3.45,"Jug1_IdSunpad":123,"Jug1_Fed":"MAD",
               "Jug2":"Ejemplo, Óscar","Jug2_Ranking":10.00,"Jug2_IdSunpad":"ABC","Jug2_Fed":"-","Puntos":150.5},
              {"Numero":9002,"Fecha":"02/11/2026","Jug1":"Ejemplo, Ana","Jug1_Ranking":3.45,"Jug1_IdSunpad":123,"Jug1_Fed":"MAD",
               "Jug2":"Busca Pareja","Jug2_Ranking":null,"Jug2_IdSunpad":null,"Jug2_Fed":"-","Puntos":null}]}
            """, await Get("Inscritos?id=5001&Categoria=absoluto&Genero=m&" + C));
    }

    [Fact]
    public async Task Listado_Insc_responde_lo_mismo_que_el_ASP_con_los_datos_personales()
    {
        IgualQue("""
            {"result":"100","Listado":[{"IdInsc":9001,"Fecha":"02/11/2026 10:32","Jug1_Lic":"900001","Jug1":"Ejemplo, Ana","Jug1_Pt":80,
              "Jug1_dni":"X0000001A","Jug1_telefono":"600000001","Jug1_email":"ana@ejemplo.test","Jug1_FechaNac":"15/03/2010","Jug1_Fed":"MAD",
              "Jug2_Lic":"900005","Jug2":"Ejemplo, Óscar","Jug2_Pt":0,"Jug2_dni":"","Jug2_telefono":"","Jug2_email":"","Jug2_Fechanac":"",
              "Jug2_Fed":"-","Puntos":150.5,"Categoria":"ABSOLUTO","Genero":"M","CodigoInsc":"AA 01"}]}
            """, await Get("Listado_Insc?id=5001&" + C));
    }

    [Fact]
    public async Task Listado_Insc_de_la_1004_con_la_inscripcion_cerrada_usa_el_sorteo_y_calcula_orden_y_cuadro()
    {
        var listado = JsonNode.Parse(await Get("Listado_Insc?id=5002&" + C1004))!["Listado"]!.AsArray();

        Assert.Equal(["1", "2", "3", "4", "5"], listado.Select(f => (string)f!["orden"]!));
        Assert.Equal(["Cuadro Final", "Cuadro Final", "Previa", "Previa", "Previa"], listado.Select(f => (string)f!["cuadro"]!));
        Assert.Equal(["SI", "NO", "NO", "NO", "NO"], listado.Select(f => (string)f!["wc"]!));
        Assert.Equal("SORTEO-2", (string)listado[0]!["CodigoInsc"]!);
    }

    [Fact]
    public async Task Listado_Insc_de_la_1004_con_la_inscripcion_abierta_no_usa_el_sorteo()
    {
        var listado = JsonNode.Parse(await Get("Listado_Insc?id=5001&" + C1004))!["Listado"]!.AsArray();

        Assert.Equal([9001], listado.Select(f => (int)f!["IdInsc"]!));
        Assert.Equal("", (string)listado[0]!["cuadro"]!);   // sin desglose de ese torneo: sin cuadro
    }

    [Fact]
    public async Task Listado_Eliminados_y_Coach_Autorizados_responden_lo_mismo_que_el_ASP()
    {
        IgualQue("""
            {"result":"OK","Eliminados":[{"Numero":9005,"aleatorio":"EE05","FechaInscr":"02/11/2026","FechaEliminacion":"06/11/2026",
              "Jug1":"Ejemplo, Ana","Jug2":"Ejemplo, Óscar","IdTPV":"TPV-1","Pagado":"SI"}]}
            """, await Get("Listado_Eliminados?idtorneo=5001&" + C));
        IgualQue("""{"result":"OK","Coach":[{"numlicencia":900002,"coach":"Luis Ejemplo Ensayo"}]}""",
            await Get("Coach_Autorizados?idtorneo=5001&" + C));
    }

    [Theory]
    [InlineData("Inscritos?id=5001&Categoria=A&Genero=M", """{"result":"001","Inscritos":[]}""")]
    [InlineData("Inscritos?Categoria=A&Genero=M&" + C, """{"result":"002","Inscritos":[]}""")]
    [InlineData("Inscritos?id=5001&Genero=M&" + C, """{"result":"002","Inscritos":[]}""")]
    [InlineData("Inscritos?id=5001&Categoria=A&" + C, """{"result":"002","Inscritos":[]}""")]
    [InlineData("Listado_Insc?id=5001", """{"result":"001","Listado":[]}""")]
    [InlineData("Listado_Insc?" + C, """{"result":"002","Listado":[]}""")]
    [InlineData("Listado_Insc?id=77&" + C, """{"result":"100","Listado":[]}""")]   // torneo inexistente (hoy, 500)
    [InlineData("Listado_Eliminados?idtorneo=5001", """{"result":"Error de autentificación","Eliminados":[]}""")]
    [InlineData("Listado_Eliminados?" + C, """{"result":"Selecciona un torneo","Eliminados":[]}""")]
    [InlineData("Listado_Eliminados?idtorneo=5002&" + C, """{"result":"No hay inscripciones eliminadas","Eliminados":[]}""")]
    [InlineData("Coach_Autorizados?idtorneo=5001", """{"result":"Error de autentificación","Coach":[]}""")]   // hoy, 500
    [InlineData("Coach_Autorizados?" + C, """{"result":"Código del torneo no seleccionado","Coach":[]}""")]   // hoy, 500
    [InlineData("Coach_Autorizados?idtorneo=77&" + C, """{"result":"No existe el torneo seleccionado","Coach":[]}""")]   // hoy, 500
    [InlineData("Coach_Autorizados?idtorneo=5002&" + C, """{"result":"No hay coach acreditados","Coach":[]}""")]
    public async Task Responde_los_estados_en_el_orden_del_ASP(string ruta, string esperado)
    {
        IgualQue(esperado, await Get(ruta));
    }

    [Theory]
    [InlineData("Inscritos?id=5001&Categoria=VETERANOS&Genero=M&" + C)]   // categoría de liga que no es un número
    [InlineData("Listado_Insc?id=abc&" + C)]
    [InlineData("Listado_Eliminados?idtorneo=abc&" + C)]
    [InlineData("Coach_Autorizados?idtorneo=abc&" + C)]
    public async Task Lo_que_hoy_es_un_error_500_es_un_400(string ruta)
    {
        var respuesta = await Api().CreateClient().GetAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }
}
