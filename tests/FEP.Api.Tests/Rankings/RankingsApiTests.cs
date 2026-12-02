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

    [Theory]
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
