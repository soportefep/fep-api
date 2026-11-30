using System.Net;
using System.Text.Json.Nodes;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Application.Integraciones;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Legacy;

/// <summary>
/// Cuadro, Enfrentamientos y ProximosPartidos: el MISMO JSON que la API antigua, con los valores que arrastra de una fila
/// a otra (ronda, letra de previa, pareja de las cabezas de serie, incidencia) y el orden de comprobación «gana el último».
/// </summary>
public sealed class CuadrosLegacyTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string C = "Org_id=ORG&Secret_Key=CLAVE";
    private const string Final = "id=6001&Nivel=1&Genero=m&Categoria=absoluto&Fase=final&";

    private sealed class Falsos : ICuadrosRepository, IPartidosJugadorRepository, ICredencialesLegacy, IReloj
    {
        public bool? HorariosOcultos { get; private set; }

        public DateTimeOffset AhoraUtc => new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
        public DateTimeOffset AhoraMadrid => AhoraUtc.ToOffset(TimeSpan.FromHours(1));
        public DateOnly HoyMadrid => new(2026, 11, 30);

        public Task<int?> ValidarAsync(string? orgId, string? secretKey, CancellationToken ct) =>
            Task.FromResult<int?>(secretKey != "CLAVE" ? null : orgId == "ORG" ? 13 : orgId == "ORG1" ? 1 : null);

        public Task<bool> ExisteAsync(ClaveCuadro clave, CancellationToken ct) => Task.FromResult(clave.Nivel != 9);

        public Task<IReadOnlyDictionary<string, object?>?> DesgloseAsync(ClaveCuadro clave, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, object?>?>(new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
            {
                ["VerPrimera"] = "S", ["VerSegunda"] = "N", ["TextoCuadros"] = "Línea \"uno\"\r\ndos\t\\",
            });

        public Task<CuadroDatos> DatosAsync(ClaveCuadro clave, int? idCatLiga, bool horariosOcultos, CancellationToken ct)
        {
            HorariosOcultos = horariosOcultos;
            IReadOnlyList<LineaCuadroFila> lineas = clave.EsLiguilla
                ? [new(1, 1, 1, null, null, null), new(1, 2, 2, null, null, null), new(2, 1, 3, null, null, null)]
                : [
                    new(2, 1, 1, "1", null, null),
                    new(2, 2, 0, null, null, "E"),        // bye
                    new(2, 3, 0, null, "B", null),        // viene de la previa B
                    new(9, 4, 3, "2 ", null, null),       // ronda desconocida: hereda «Semifinales»
                    new(1, 1, 1, "1", null, null),
                    new(0, 1, 1, "1", null, null),
                ];
            return Task.FromResult(new CuadroDatos(
                "N", "PAREJAS  ", null, false, null, 2, 2, 2, clave.Nivel == 21 ? 2 : 0, clave.EsLiguilla ? 3 : 4,
                lineas,
                [new(1, 1, "Ana A", 900001), new(1, 2, "Bea B", 900002), new(3, 2, "Fer F", 800034)],   // la pareja 3 sin jugador 1
                [],
                [new("1", 150.4m), new("2", null)],
                [new("1", "Ana A", 1), new("1", "Bea B", 2), new("2", "Fer F", 2)],                     // la 2 sin jugador 1: arrastra
                [new(1, "Ana A/Bea B", 6, 2, 0, 4, 1, 25, 14)],
                [
                    new(77, 1, 1, new DateTime(2027, 1, 10, 18, 30, 0), "Pista central", null, "S"),
                    new(null, 9, 2, new DateTime(2027, 1, 13, 9, 5, 0), null, "Tras la final", "N"),
                ],
                [
                    new(78, 2, 1, "6/4 y lesión", "S", "N", "lesión--", null),
                    new(79, 2, 2, "6/3", "S", "S", null, null),                                         // sin observaciones: arrastra
                ]));
        }

        public Task<(IReadOnlyList<PartidoJugadorFila> ComoPareja2, IReadOnlyList<PartidoJugadorFila> ComoPareja1)> PartidosAsync(int idFicha, DateTime desde, CancellationToken ct) =>
            Task.FromResult<(IReadOnlyList<PartidoJugadorFila>, IReadOnlyList<PartidoJugadorFila>)>((
                [new(6001, "Open Cuadro  ", new DateTime(2027, 1, 11, 10, 0, 0), "  ", "2 ", "Club Uno", "Final", 1, 2, "Cid", "C", "Dan", "D", true)],
                [
                    new(6001, "Open Cuadro", new DateTime(2027, 1, 12, 18, 30, 0), "Pista central ", "1", "Club Uno", "Consola", 21, 9, null, null, null, null, false),
                    new(6001, "Open Cuadro", new DateTime(2027, 1, 12, 20, 0, 0), null, null, null, "GrupoA", 3, 1, "Eva", "E", "Fer", "F", true),
                ]));
    }

    private (WebApplicationFactory<Program> Api, Falsos Falsos) Crear()
    {
        var falsos = new Falsos();
        return (fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<ICuadrosRepository>(falsos);
            s.AddSingleton<IPartidosJugadorRepository>(falsos);
            s.AddSingleton<ICredencialesLegacy>(falsos);
            s.AddSingleton<IReloj>(falsos);
        })), falsos);
    }

    private async Task<string> Get(string ruta) =>
        await Crear().Api.CreateClient().GetStringAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    [Fact]
    public async Task Cuadro_responde_lo_mismo_que_el_ASP()
    {
        IgualQue("""
            {"result":"100","Titulo_Cuadro":"ABSOLUTO - MASCULINO - 1ª Categoría","Observaciones_Cuadro":"Línea unodos095C","NumAvanceMax":2,
             "cuadro":[
               {"Fase":"FINAL","NumAvance":2,"Avance":"Semifinales","Linea":1,"CS":"1","Previa":"","Pareja":"Ana A/Bea B"},
               {"Fase":"FINAL","NumAvance":2,"Avance":"Semifinales","Linea":2,"CS":"","Previa":"","Pareja":"BYE"},
               {"Fase":"FINAL","NumAvance":2,"Avance":"Semifinales","Linea":3,"CS":"","Previa":"","Pareja":"PREVIA B"},
               {"Fase":"FINAL","NumAvance":9,"Avance":"Semifinales","Linea":4,"CS":"2","Previa":"","Pareja":"/Fer F"},
               {"Fase":"FINAL","NumAvance":1,"Avance":"Final","Linea":1,"CS":"1","Previa":"","Pareja":"Ana A/Bea B"},
               {"Fase":"FINAL","NumAvance":0,"Avance":"Campeón","Linea":1,"CS":"1","Previa":"","Pareja":"Ana A/Bea B"}],
             "Cabezas_Serie":[{"Num_CS":1,"Pareja":"Ana A/Bea B","Puntos":150},{"Num_CS":2,"Pareja":"Ana A/Bea B/Fer F","Puntos":null}],
             "Clasificacion":[],
             "Horarios":[
               {"fase":"FINAL","NumAvance":1,"avance":"Final","posicion":1,"lugar":"Pista central","horario":"Domingo 10 Enero - 18:30","streaming":true},
               {"fase":"FINAL","NumAvance":9,"avance":"Final","posicion":2,"lugar":"","horario":"Miercoles 13 Enero - Tras la final","streaming":false}],
             "Resultados":[
               {"fase":"FINAL","NumAvance":2,"avance":"Semifinal","posicion":1,"gana":1,"resultado":"6/4 ","incidencia":"lesión"},
               {"fase":"FINAL","NumAvance":2,"avance":"Semifinal","posicion":2,"gana":2,"resultado":"6/3","incidencia":"lesión"}]}
            """, await Get("Cuadro?" + Final + C));
    }

    [Fact]
    public async Task Enfrentamientos_anade_ids_y_cambia_el_horario()
    {
        var r = JsonNode.Parse(await Get("Enfrentamientos?" + Final + C))!;

        Assert.Equal("Línea uno\r\ndos\t\\", (string)r["Observaciones_Cuadro"]!);   // sin escape/limpia2
        IgualQue("""{"Fase":"FINAL","NumAvance":2,"Avance":"Semifinales","Linea":1,"CS":"1","Previa":"","IdPareja":1,"Jug1_Lic":900001,"Jug2_Lic":900002,"Pareja":"Ana A/Bea B"}""",
            r["cuadro"]![0]!.ToJsonString());
        IgualQue("""{"Fase":"FINAL","NumAvance":9,"Avance":"Semifinales","Linea":4,"CS":"2","Previa":"","IdPareja":3,"Jug1_Lic":0,"Jug2_Lic":800034,"Pareja":"/Fer F"}""",
            r["cuadro"]![3]!.ToJsonString());
        IgualQue("""{"fase":"FINAL","IdPartido":77,"NumAvance":1,"avance":"Final","posicion":1,"lugar":"Pista central","horario":"10/01/2027 - 18:30","streaming":true}""",
            r["Horarios"]![0]!.ToJsonString());
        Assert.Equal(0, (int)r["Horarios"]![1]!["IdPartido"]!);
        Assert.Equal(78, (int)r["Resultados"]![0]!["IdPartido"]!);
    }

    [Theory]
    [InlineData("ORG1", true)]
    [InlineData("ORG", false)]
    public async Task En_Enfrentamientos_la_federacion_1_ve_los_horarios_ocultos(string org, bool ocultos)
    {
        var (api, falsos) = Crear();
        await api.CreateClient().GetStringAsync(new Uri($"/API/Produccion/Enfrentamientos?{Final}Org_id={org}&Secret_Key=CLAVE", UriKind.Relative));

        Assert.Equal(ocultos, falsos.HorariosOcultos);
    }

    [Fact]
    public async Task En_liguilla_las_rondas_son_jornadas_y_partidos_y_hay_clasificacion()
    {
        var r = JsonNode.Parse(await Get("Cuadro?id=6001&Nivel=1&Genero=M&Categoria=ABSOLUTO&Fase=GrupoA&" + C))!;

        Assert.Equal(["Jornada 1", "Jornada 1", "Jornada 2"], r["cuadro"]!.AsArray().Select(l => (string)l!["Avance"]!));
        Assert.Equal(["Partido 1", "Partido 9"], r["Horarios"]!.AsArray().Select(h => (string)h!["avance"]!));
        IgualQue("""{"Posicion":1,"Pareja":"Ana A/Bea B","Puntos":6,"Partidos_ganados":2,"Partidos_perdidos":0,"Sets_ganados":4,"Sets_perdidos":1,"Dif_sets":3,"Juegos_ganados":25,"Juegos_perdidos":14,"Dif_juegos":11}""",
            r["Clasificacion"]![0]!.ToJsonString());
    }

    [Fact]
    public async Task En_una_previa_la_primera_ronda_lleva_la_letra_de_su_posicion()
    {
        var r = JsonNode.Parse(await Get("Cuadro?id=6001&Nivel=21&Genero=M&Categoria=ABSOLUTO&Fase=Final&" + C))!;

        Assert.Equal(["A", "B", "C", "", "", ""], r["cuadro"]!.AsArray().Select(l => (string)l!["Previa"]!));
        Assert.Equal("ABSOLUTO - MASCULINO - CUADRO PREVIA", (string)r["Titulo_Cuadro"]!);
    }

    [Theory]
    [InlineData("Cuadro?id=6001&Nivel=1&Genero=M&Categoria=A", """{"result":"006","data":[]}""")]   // credenciales malas Y sin fase: gana la fase
    [InlineData("Cuadro?id=6001&Nivel=1&Genero=M&Categoria=A&Fase=F", """{"result":"001","data":[]}""")]
    [InlineData("Cuadro?Nivel=1&Genero=M&Categoria=A&Fase=F&" + C, """{"result":"002","data":[]}""")]
    [InlineData("Cuadro?id=6001&Genero=M&Categoria=A&Fase=F&" + C, """{"result":"003","data":[]}""")]
    [InlineData("Cuadro?id=6001&Nivel=1&Categoria=A&Fase=F&" + C, """{"result":"004","data":[]}""")]
    [InlineData("Cuadro?id=6001&Nivel=1&Genero=M&Fase=F&" + C, """{"result":"005","data":[]}""")]
    [InlineData("Cuadro?id=6001&Nivel=9&Genero=M&Categoria=A&Fase=F&" + C, """{"result":"046","data":[]}""")]
    [InlineData("Enfrentamientos?id=6001&Nivel=2&Genero=M&Categoria=A&Fase=F&" + C, """{"result":"047","data":[]}""")]
    [InlineData("ProximosPartidos?licjugador=1", """{"result":"001","Partidos":[]}""")]
    [InlineData("ProximosPartidos?" + C, """{"result":"002","Partidos":[]}""")]
    public async Task Responde_los_estados_en_el_orden_del_ASP(string ruta, string esperado)
    {
        IgualQue(esperado, await Get(ruta));
    }

    [Theory]
    [InlineData("Cuadro?id=abc&Nivel=1&Genero=M&Categoria=A&Fase=F&" + C)]
    [InlineData("Enfrentamientos?id=6001&Nivel=uno&Genero=M&Categoria=A&Fase=F&" + C)]
    [InlineData("ProximosPartidos?licjugador=abc&" + C)]
    public async Task Lo_que_hoy_es_un_error_500_es_un_400(string ruta)
    {
        var respuesta = await Crear().Api.CreateClient().GetAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task ProximosPartidos_responde_lo_mismo_que_el_ASP()
    {
        IgualQue("""
            {"result":"100","Partidos":[
              {"idCompeticion":6001,"Nombre":"Open Cuadro","RondaActual":"Semifinal 1ª Categoría","Fecha":"11/01/2027","Hora":"10:00","Lugar":"Club Uno","Pista":"2","Oponente":"Cid C-Dan D"},
              {"idCompeticion":6001,"Nombre":"Open Cuadro","RondaActual":"Semifinal 1ª Categoría consolación Previa","Fecha":"12/01/2027","Hora":"18:30","Lugar":"Pista central","Pista":"1","Oponente":""},
              {"idCompeticion":6001,"Nombre":"Open Cuadro","RondaActual":"GrupoA 3ª Categoría","Fecha":"12/01/2027","Hora":"20:00","Lugar":"","Pista":"","Oponente":"Eva E-Fer F"}]}
            """, await Get("ProximosPartidos?licjugador=800035&" + C));
    }
}
