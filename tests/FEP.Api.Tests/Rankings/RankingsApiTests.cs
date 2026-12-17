using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace FEP.Api.Tests.Rankings;

/// <summary>Cara nueva de rankings: datos sin alterar, números como números, sin DNI, paginación y errores.</summary>
public sealed class RankingsApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Base = "/api/v1/competicion/rankings";

    private async Task<JsonElement> Get(string ruta) =>
        await RankingsFalsos.Api(fabrica).CreateClient().GetFromJsonAsync<JsonElement>(new Uri(Base + ruta, UriKind.Relative));

    [Fact]
    public async Task Los_rankings_de_una_federacion_salen_con_los_textos_recortados()
    {
        var ranking = (await Get("/tipos?federacion=13"))[0];

        Assert.Equal("Ranking Absoluto Masculino", ranking.GetProperty("nombre").GetString());
        Assert.Equal("PAREJAS", ranking.GetProperty("modalidad").GetString());
        Assert.Equal(101, ranking.GetProperty("tipo").GetInt32());
    }

    [Fact]
    public async Task La_clasificacion_se_pagina_y_nunca_incluye_el_dni()
    {
        var pagina = await Get("/13/101?limite=1&pagina=2");
        var puesto = pagina.GetProperty("items")[0];

        Assert.Equal(2, pagina.GetProperty("total").GetInt32());
        Assert.Equal("Ana Peña TOP", puesto.GetProperty("jugador").GetString());   // sin limpiar()
        Assert.Equal(900m, puesto.GetProperty("puntosAverage").GetDecimal());
        Assert.False(puesto.TryGetProperty("dni", out _));
    }

    [Fact]
    public async Task El_historial_marca_los_torneos_que_suman()
    {
        var historial = await Get("/13/101/jugadores/900002");

        Assert.Equal([1002, 1005, 1006], historial.EnumerateArray().Select(r => r.GetProperty("idTorneo").GetInt32()));
        Assert.Equal([true, false, false], historial.EnumerateArray().Select(r => r.GetProperty("suma").GetBoolean()));
        Assert.Equal("2026-03-01", historial[0].GetProperty("fechaFin").GetString());
        // Actualizado el 02/11/2026: puntúan los torneos terminados desde el 02/11/2025; sin fecha, no.
        Assert.Equal([true, true, false], historial.EnumerateArray().Select(r => r.GetProperty("enPeriodo").GetBoolean()));
    }

    [Fact]
    public async Task Un_ranking_sin_puestos_se_ordena_por_puntos_y_trae_la_foto_de_quien_la_tiene()
    {
        var items = (await Get("/0/10100")).GetProperty("items").EnumerateArray().ToList();

        Assert.Equal([196, 264, 254, 119], items.Select(p => p.GetProperty("licencia").GetInt32()));
        Assert.Equal([1, 2, 2, 4], items.Select(p => p.GetProperty("posicion").GetInt32()));   // empate a 120: mismo puesto
        Assert.Equal("https://www.padelfederacion.es/gESTION/Fotos/119.jpg", items[3].GetProperty("fotoUrl").GetString());
        Assert.Equal("https://www.padelfederacion.es/gESTION/Fotos/196.jpg", items[0].GetProperty("fotoUrl").GetString());
        Assert.Equal(JsonValueKind.Null, items[2].GetProperty("fotoUrl").ValueKind);   // sin foto

        var buscado = (await Get("/0/10100?licencia=254")).GetProperty("items")[0];
        Assert.Equal(2, buscado.GetProperty("posicion").GetInt32());
    }

    [Fact]
    public async Task Los_rankings_traen_su_actualizacion_su_pdf_y_la_evolucion_de_cada_puesto()
    {
        var ranking = (await Get("/tipos?federacion=13"))[0];
        var puesto = (await Get("/13/101")).GetProperty("items")[0];

        Assert.Equal("2026-11-02", ranking.GetProperty("fechaActualizacion").GetString());
        Assert.Equal(2, ranking.GetProperty("jugadores").GetInt32());
        Assert.Equal(7, ranking.GetProperty("pruebas").GetInt32());
        Assert.Equal(13, ranking.GetProperty("mejoresResultados").GetInt32());
        Assert.Equal("https://www.padelfederacion.es/refs/docs/Ranking%20Abs%20Masc.pdf", ranking.GetProperty("pdfUrl").GetString());
        Assert.Equal(3, puesto.GetProperty("sube").GetInt32());
        Assert.Equal(1, puesto.GetProperty("jornadasPuesto").GetInt32());
    }

    [Fact]
    public async Task Los_puntos_de_un_torneo_y_los_rankings_de_un_jugador()
    {
        var puntos = await Get("/13/101/torneos/1002");
        var rankings = await Get("/jugadores/900002");

        Assert.Equal("FINAL", puntos[0].GetProperty("ronda").GetString());
        Assert.Equal(2, rankings.GetArrayLength());
    }

    [Fact]
    public async Task Buscar_por_nombre_ignora_mayusculas_y_tildes_y_conserva_el_puesto()
    {
        var pagina = await Get("/13/101?texto=" + Uri.EscapeDataString("PENA ana"));
        var puesto = pagina.GetProperty("items")[0];

        Assert.Equal(1, pagina.GetProperty("total").GetInt32());
        Assert.Equal("Ana Peña TOP", puesto.GetProperty("jugador").GetString());
        Assert.Equal(2, puesto.GetProperty("posicion").GetInt32());
    }

    [Fact]
    public async Task Buscar_por_licencia_devuelve_solo_ese_jugador_con_su_puesto()
    {
        var pagina = await Get("/13/101?licencia=900002");

        Assert.Equal(1, pagina.GetProperty("total").GetInt32());
        Assert.Equal(1, pagina.GetProperty("items")[0].GetProperty("posicion").GetInt32());
        Assert.Equal(0, (await Get("/13/101?licencia=123")).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Buscar_en_todos_los_rankings_de_la_federacion_da_el_puesto_en_cada_uno_sin_repetir_rankings()
    {
        var veteranos = await Get("/0/buscar?texto=" + Uri.EscapeDataString("JAVIER veterano"));

        var r = Assert.Single(veteranos.EnumerateArray());
        Assert.Equal(10100, r.GetProperty("ranking").GetProperty("tipo").GetInt32());
        Assert.Equal(1, r.GetProperty("total").GetInt32());
        Assert.Equal(2, r.GetProperty("puestos")[0].GetProperty("posicion").GetInt32());   // empate a 120: puesto calculado por puntos

        // El absoluto está dos veces en la lista de rankings: sale una vez, con el puesto de la BD.
        var ana = Assert.Single((await Get("/0/buscar?texto=" + Uri.EscapeDataString("peña"))).EnumerateArray());
        Assert.Equal("Absoluto Masculino", ana.GetProperty("ranking").GetProperty("nombre").GetString());
        Assert.Equal(2, ana.GetProperty("puestos")[0].GetProperty("posicion").GetInt32());
        Assert.Equal(JsonValueKind.Undefined, ana.GetProperty("puestos")[0].TryGetProperty("dni", out _) ? JsonValueKind.String : JsonValueKind.Undefined);

        // Las dos palabras de «veterano» salen en los 4 de veteranos; el límite recorta la lista, no el total.
        var limitado = Assert.Single((await Get("/0/buscar?texto=veterano&limite=2")).EnumerateArray());
        Assert.Equal((4, 2), (limitado.GetProperty("total").GetInt32(), limitado.GetProperty("puestos").GetArrayLength()));

        Assert.Equal(1, (await Get("/0/buscar?licencia=900002")).GetArrayLength());
        Assert.Equal(0, (await Get("/0/buscar?texto=nadie")).GetArrayLength());
    }

    [Theory]
    [InlineData("/0/buscar")]
    [InlineData("/0/buscar?texto=ab")]
    [InlineData("/0/buscar?licencia=0")]
    [InlineData("/0/buscar?texto=ana&limite=0")]
    [InlineData("/100/buscar?texto=ana")]
    [InlineData("/tipos?federacion=100")]
    [InlineData("/13/101?texto=ab")]
    [InlineData("/13/101?licencia=0")]
    [InlineData("/13/101?limite=500")]
    [InlineData("/13/101?provincia=0")]
    [InlineData("/13/0")]
    public async Task Los_errores_responden_en_ProblemDetails(string ruta)
    {
        var respuesta = await RankingsFalsos.Api(fabrica).CreateClient().GetAsync(new Uri(Base + ruta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
    }
}
