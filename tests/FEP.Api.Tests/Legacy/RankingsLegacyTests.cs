using System.Net;
using System.Text.Json.Nodes;
using FEP.Api.Tests.Rankings;

namespace FEP.Api.Tests.Legacy;

/// <summary>
/// Fachada Legacy de rankings: para los mismos datos, la MISMA respuesta que la API antigua (docs/api-antigua/rankings.md),
/// incluidos los textos alterados por limpiar(), los estados (códigos o textos) y el orden de comprobación de cada .asp.
/// </summary>
public sealed class RankingsLegacyTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string C = "Org_id=ORG&Secret_Key=CLAVE";

    private async Task<string> Get(string ruta) =>
        await RankingsFalsos.Api(fabrica).CreateClient().GetStringAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    // Lo que escribe hoy cada .asp para estos datos.
    [Theory]
    [InlineData("RankingFed?federacion=13&" + C, """
        {"result":"100","Rankings":[{"IdRanking":101,"Modalidad":"PAREJAS","Genero":"M","Categoria":"ABSOLUTO",
        "Descripcion":"Ranking Absoluto Masculino"}]}
        """)]
    [InlineData("CategoriasRanking?licjugador=900002&" + C, """
        {"result":"100","CategoriasRanking":[
        {"NumRanking":101,"IdFederacion":13,"Modalidad":"PAREJAS","Categoria":"ABSOLUTO","NombreRanking":"Ranking Absoluto Masculino"},
        {"NumRanking":10000,"IdFederacion":0,"Modalidad":"PAREJAS","Categoria":"ABSOLUTO","NombreRanking":"Ranking Único"}]}
        """)]
    [InlineData("RankingFinal?NumRanking=101&Federacion=13&" + C, """
        {"result":"100","RankingFinal":[
        {"Posicion":1,"dni":"","Jugador":"LUIS EJEMPLO ENSAYO","TotalTorneos":5,"TotalPuntos":1500,"TorneosAverage":2,"PuntosAverage":1200.5},
        {"Posicion":2,"dni":"X0000001A","Jugador":"ANA PEÑA ","TotalTorneos":3,"TotalPuntos":900,"TorneosAverage":3,"PuntosAverage":900}]}
        """)]
    [InlineData("RankingTorneo?NumRanking=101&Federacion=13&idtorneo=1002&" + C, """
        {"result":"100","RankingTorneo":[{"Licencia":900002,"Jugador":"LUIS EJEMPLO","Ronda":"FINAL","Puntos":500,"Extra":"","Obs":""}]}
        """)]
    [InlineData("RankingHistorial?licjugador=900002&NumRanking=101&" + C, """
        {"result":"OK","RankingHistorial":[
        {"Año":2026,"Mes":"Mar","Torneo":"Torneo Autonómico","Avance":"FINAL","Extra":"","Puntos":500,"Obs":"","Ranking":"S"},
        {"Año":2025,"Mes":"Nov","Torneo":"Top Open","Avance":"OCTAVOS","Extra":"","Puntos":400,"Obs":"","Ranking":"N"},
        {"Año":2025,"Mes":"Nov","Torneo":"Sin Fecha","Avance":"GRUPOS","Extra":"5","Puntos":100,"Obs":"obs","Ranking":"N"}]}
        """)]
    [InlineData("Ranking_FEP?ranking=10000&" + C, """
        {"resultado":"100","id_ranking":"10000","ranking":"Ranking Único  ","fecha_rankeo":"02/11/2026 10:30:00","deportistas":[
        {"num_licencia":"900002","nombre":"Luis","apellido1":"Ejemplo","apellido2":"","Posicion":"1","Total_Torneos":"6",
        "Total_Puntos":"2000,4","Average_Torneos":"4","Average_Puntos":"1500,4"}]}
        """)]
    [InlineData("FCP_Rnk_FEP?genero=M&cat=absoluto&" + C, """
        [{"Posicion":1,"NumlicenciaFEP":900002,"NumlicenciaCAT":12345,"Jugador":"Luis \"Lucho\" Ejemplo","TorneosJugados":6,
          "PuntosTotales":2000,"TorneosAverage":4,"PuntosFEP":1500,
          "Torneos":[{"Torneo":" OPEN 2025","FechaFin":"20/11/2025","Puntos":1001,"Obs":"Campeón"}]},
         {"Posicion":2,"NumlicenciaFEP":900005,"NumlicenciaCAT":0,"Jugador":"Óscar","TorneosJugados":2,
          "PuntosTotales":801,"TorneosAverage":2,"PuntosFEP":801,"Torneos":[]}]
        """)]
    public async Task Responde_lo_mismo_que_el_ASP(string ruta, string esperado)
    {
        IgualQue(esperado, await Get(ruta));
    }

    // Estados y orden de comprobación de cada operación (no es el mismo en todas).
    [Theory]
    [InlineData("RankingFed", """{"result":"002","Rankings":[]}""")]                          // federación antes que credenciales (hoy, 500)
    [InlineData("RankingFed?federacion=13", """{"result":"001","Rankings":[]}""")]
    [InlineData("CategoriasRanking", """{"result":"001","CategoriasRanking":[]}""")]           // credenciales antes que licencia
    [InlineData("CategoriasRanking?" + C, """{"result":"002","CategoriasRanking":[]}""")]
    [InlineData("RankingFinal?NumRanking=101&" + C, """{"result":"002","RankingFinal":[]}""")]
    [InlineData("RankingTorneo?NumRanking=101&Federacion=13&" + C, """{"result":"002","RankingTorneo":[]}""")]   // sin idtorneo (hoy, 500)
    [InlineData("RankingHistorial", """{"result":"Error de autentificación","RankingHistorial":[]}""")]
    [InlineData("RankingHistorial?NumRanking=101&" + C, """{"result":"Introduce una licencia de jugador/a","RankingHistorial":[]}""")]
    [InlineData("RankingHistorial?licjugador=900002&" + C, """{"result":"Introduce un número de ranking","RankingHistorial":[]}""")]
    [InlineData("RankingHistorial?licjugador=900009&NumRanking=101&" + C, """{"result":"OK","RankingHistorial":[]}""")]   // sin licencia (hoy, 500)
    [InlineData("Ranking_FEP?ranking=10000", """{"resultado":"001","data":[]}""")]             // sin Org_id
    [InlineData("Ranking_FEP?Org_id=ORG", """{"resultado":"003","data":[]}""")]                // sin ranking, antes que credenciales
    [InlineData("Ranking_FEP?Org_id=ORG&Secret_Key=MAL&ranking=10000", """{"resultado":"001","data":[]}""")]
    [InlineData("Ranking_FEP?ranking=999&" + C, """{"resultado":"005","id_ranking":"999","ranking":"","fecha_rankeo":"","deportistas":[]}""")]   // hoy, 500
    [InlineData("FCP_Rnk_FEP", """{"result":"Selecciona el género","RnkUnico":[]}""")]
    [InlineData("FCP_Rnk_FEP?genero=M", """{"result":"Selecciona la categoría","RnkUnico":[]}""")]   // hoy, 500
    [InlineData("FCP_Rnk_FEP?genero=M&cat=ABSOLUTO", """{"result":"Fallo de autentificación","RnkUnico":[]}""")]
    public async Task Responde_los_estados_en_el_orden_del_ASP(string ruta, string esperado)
    {
        IgualQue(esperado, await Get(ruta));
    }

    [Theory]
    [InlineData("RankingFinal?NumRanking=uno&Federacion=13&" + C)]
    [InlineData("RankingFed?federacion=madrid&" + C)]
    [InlineData("FCP_Rnk_FEP?genero=M&cat=VETERANO&" + C)]
    public async Task Lo_que_hoy_es_un_error_500_por_SQL_roto_es_un_400(string ruta)
    {
        var respuesta = await RankingsFalsos.Api(fabrica).CreateClient().GetAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Admite_los_parametros_por_POST_de_formulario()
    {
        using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Org_id"] = "ORG", ["Secret_Key"] = "CLAVE", ["federacion"] = "13",
        });

        var respuesta = await RankingsFalsos.Api(fabrica).CreateClient().PostAsync(new Uri("/API/Produccion/RankingFed", UriKind.Relative), formulario);

        Assert.Equal("100", JsonNode.Parse(await respuesta.Content.ReadAsStringAsync())!["result"]!.GetValue<string>());
    }
}
