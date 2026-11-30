using System.Net;
using System.Text.Json.Nodes;
using FEP.Api.Tests.Competicion;

namespace FEP.Api.Tests.Legacy;

/// <summary>
/// Fachada Legacy de competición (calendario, torneos y categorías): para los mismos datos, la MISMA respuesta que la API
/// antigua (docs/api-antigua/competicion.md), con sus estados y su orden de comprobación.
/// </summary>
public sealed class CompeticionLegacyTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string C = "Org_id=ORG&Secret_Key=CLAVE";

    private static async Task<string> Get(FabricaApi fabrica, CompeticionFalsos falsos, string ruta) =>
        await falsos.Api(fabrica).CreateClient().GetStringAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

    private Task<string> Get(string ruta) => Get(fabrica, new CompeticionFalsos(), ruta);

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    // Lo que escribe hoy cada .asp para estos datos (textos sin RTRIM en Calendario; con RTRIM en el resto).
    [Theory]
    [InlineData("Calendario?anyo=2026&Fed=13&" + C, """
        {"resultado":"100","data":[
        {"fechaini":"01/03/2026","fechafin":"","campeonato":"Copa \"Menores\"","sede":"","categoría":"Categoría Menores "},
        {"fechaini":"01/05/2026","fechafin":"03/05/2026","campeonato":"Campeonato Autonómico","sede":"Madrid","categoría":"ABSOLUTO"}]}
        """)]
    [InlineData("Listado_Torneos?temporada=2026&" + C, """
        {"resultado":"100","Torneos":[
        {"idprueba":2001,"torneo":"Open Prueba Madrid","fechainicio":"12/12/2026","fechafin":"14/12/2026",
         "fechainscripcion":"09/12/2026 09:05","club":"Club de Pádel Ejemplo","ciudad":"Madrid","modalidad":"PADEL","tipotorneo":"PAREJAS"},
        {"idprueba":2004,"torneo":"Torneo Sin Club","fechainicio":"08/03/2026","fechafin":"","fechainscripcion":"",
         "club":"","ciudad":"","modalidad":"PADEL","tipotorneo":"PAREJAS"}]}
        """)]
    [InlineData("Categorias_Torneo?id=2001&Jug1_lic=900001&" + C, """
        {"resultado":"100","data":[{"categoria":"CADETE","Descripcion":"Cadete"},{"categoria":"ABSOLUTO","Descripcion":"ABSOLUTO"},
        {"categoria":"ALEVIN","Descripcion":"ALEVIN"}]}
        """)]
    [InlineData("TorneosFinalizadosJugador?licjugador=900002&limit=10&page=1&" + C, """
        {"result":"100","Torneos":[{"id":2005,"Nombre":"Campeonato FEP Prueba","Club":"","FechaIni":"28/04/2026","FechaFin":"01/05/2026"}]}
        """)]
    public async Task Responde_lo_mismo_que_el_ASP(string ruta, string esperado)
    {
        IgualQue(esperado, await Get(ruta));
    }

    [Theory]
    [InlineData("Calendario?anyo=2026&Fed=13", """{"resultado":"001","data":[]}""")]
    [InlineData("Calendario?Fed=13&" + C, """{"resultado":"002","data":[]}""")]
    [InlineData("Calendario?anyo=2026&" + C, """{"resultado":"003","data":[]}""")]
    [InlineData("Calendario?anyo=2026&Fed=7&" + C, """{"resultado":"004","data":[]}""")]
    [InlineData("Listado_Torneos?temporada=2026", """{"resultado":"001","Torneos":[]}""")]
    [InlineData("Listado_Torneos?temporada=2026&Fed=0&" + C, """{"resultado":"002","Torneos":[]}""")]   // 002 = sin resultados
    [InlineData("Categorias_Torneo?id=2001&Jug1_lic=1", """{"resultado":"001","data":[]}""")]
    [InlineData("Categorias_Torneo?Jug1_lic=1&" + C, """{"resultado":"002","data":[]}""")]
    [InlineData("Categorias_Torneo?id=2001&" + C, """{"resultado":"003","data":[]}""")]
    [InlineData("Categorias_Torneo?id=2007&Jug1_lic=1&" + C, """{"resultado":"004","data":[]}""")]
    [InlineData("Categorias_Torneo?id=2001&Jug1_lic=900004&" + C, """{"resultado":"005","data":[]}""")]   // fecha NULL (hoy, 500)
    [InlineData("TorneosFinalizadosJugador?licjugador=1&limit=1&page=1", """{"result":"001","Torneos":[]}""")]
    [InlineData("TorneosFinalizadosJugador?limit=1&page=1&" + C, """{"result":"0021","Torneos":[]}""")]
    [InlineData("TorneosFinalizadosJugador?licjugador=1&page=1&" + C, """{"result":"0022","Torneos":[]}""")]
    [InlineData("TorneosFinalizadosJugador?licjugador=1&limit=1&" + C, """{"result":"0023","Torneos":[]}""")]
    [InlineData("TorneosFinalizadosJugador?licjugador=1&limit=1&page=1&" + C, """{"result":"007","Torneos":[]}""")]
    [InlineData("TorneosFinalizadosJugador?licjugador=900002&limit=1&page=9&" + C, """{"result":"100","Torneos":[]}""")]   // hoy, error de ADO
    public async Task Responde_los_estados_en_el_orden_del_ASP(string ruta, string esperado)
    {
        IgualQue(esperado, await Get(ruta));
    }

    [Fact]
    public async Task Listado_Torneos_usa_la_federacion_de_las_credenciales_y_LIGAS_son_equipos()
    {
        var falsos = new CompeticionFalsos();
        await Get(fabrica, falsos, "Listado_Torneos?tipo=ligas&modalidad=Pádel&" + C);

        // «ligas» y «Pádel» llegan en mayúsculas y sin tilde (limpiar), como hoy; temporada vacía = 0.
        Assert.Equal(new FEP.Application.Competicion.FiltroTorneos(13, 0, "S", "PADEL", "EQUIPOS"), falsos.UltimoFiltro);
    }

    [Theory]
    [InlineData("Categorias_Torneo?id=2001&Jug1_lic=900001&Jug2_lic=900002&" + C, new[] { 2010, 1990 })]
    [InlineData("Categorias_Torneo?id=2001&Jug1_lic=0&Jug2_lic=900002&" + C, new[] { 1990 })]
    [InlineData("Categorias_Torneo?id=2001&Jug1_lic=900003&" + C, new[] { 1930 })]   // fecha «»
    [InlineData("Categorias_Torneo?id=2001&Jug1_lic=999999&" + C, new[] { 1930 })]   // sin ficha
    public async Task Categorias_Torneo_calcula_los_anios_como_el_ASP(string ruta, int[] anios)
    {
        var falsos = new CompeticionFalsos();
        await Get(fabrica, falsos, ruta);

        Assert.Equal(anios, falsos.UltimosAnios);
    }

    [Fact]
    public async Task TorneosFinalizadosJugador_pagina_y_usa_la_hora_de_Madrid()
    {
        var falsos = new CompeticionFalsos();
        await Get(fabrica, falsos, "TorneosFinalizadosJugador?licjugador=900002&limit=5&page=3&" + C);

        Assert.Equal((10, 5, new DateTime(2026, 11, 30, 10, 0, 0)), falsos.UltimaPagina);
    }

    [Theory]
    [InlineData("Calendario?anyo=2026&Fed=madrid&" + C)]
    [InlineData("Listado_Torneos?temporada=dosmil&" + C)]
    [InlineData("Categorias_Torneo?id=2001&Jug1_lic=ana&" + C)]
    [InlineData("TorneosFinalizadosJugador?licjugador=900002&limit=0&page=1&" + C)]
    public async Task Lo_que_hoy_es_un_error_500_es_un_400(string ruta)
    {
        var respuesta = await new CompeticionFalsos().Api(fabrica).CreateClient().GetAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }
}
