using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Competicion;

namespace FEP.Api.Tests.Competicion;

/// <summary>Cara nueva de torneos: datos sin alterar, fechas ISO, paginación, ligas y errores.</summary>
public sealed class TorneosApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    [Fact]
    public async Task Los_torneos_salen_recortados_con_fechas_ISO_y_paginados()
    {
        var pagina = await new CompeticionFalsos().Api(fabrica).CreateClient()
            .GetFromJsonAsync<JsonElement>(new Uri("/api/v1/competicion/torneos?federacion=13&temporada=2026&limite=1", UriKind.Relative));
        var torneo = pagina.GetProperty("items")[0];

        Assert.Equal(2, pagina.GetProperty("total").GetInt32());
        Assert.Equal("Open Prueba Madrid", torneo.GetProperty("nombre").GetString());
        Assert.Equal("2026-12-12", torneo.GetProperty("fechaInicio").GetString());
        Assert.Equal("2026-12-09T09:05:00", torneo.GetProperty("finInscripcion").GetString());
        Assert.Equal("PAREJAS", torneo.GetProperty("tipo").GetString());
    }

    [Fact]
    public async Task Cada_torneo_lleva_su_cartel_y_los_grupos_de_su_prueba_del_calendario()
    {
        var pagina = await new CompeticionFalsos().Api(fabrica).CreateClient()
            .GetFromJsonAsync<JsonElement>(new Uri("/api/v1/competicion/torneos?federacion=13&temporada=2026", UriKind.Relative));
        var conCartel = pagina.GetProperty("items")[0];
        var sinNada = pagina.GetProperty("items")[1];

        Assert.Equal("https://www.padelfederacion.es/Paginas/Torneos/2026/cartel%20open.jpg", conCartel.GetProperty("cartelUrl").GetString());
        Assert.Equal(["absoluto"], conCartel.GetProperty("grupos").EnumerateArray().Select(g => g.GetString()));
        // Sin cartel ni prueba en el calendario: cartel nulo y lista vacía (nunca nula).
        Assert.Equal(JsonValueKind.Null, sinNada.GetProperty("cartelUrl").ValueKind);
        Assert.Equal(0, sinNada.GetProperty("grupos").GetArrayLength());
    }

    [Fact]
    public async Task El_historico_de_empresas_sale_entero_con_el_cartel_de_su_anio()
    {
        var torneos = await new CompeticionFalsos().Api(fabrica).CreateClient()
            .GetFromJsonAsync<JsonElement>(new Uri("/api/v1/competicion/torneos/empresas", UriKind.Relative));

        Assert.Equal([2012, 2011], torneos.EnumerateArray().Select(t => t.GetProperty("id").GetInt32()));
        Assert.Equal("Máster Empresas", torneos[0].GetProperty("nombre").GetString());
        Assert.Equal("2018-11-30", torneos[0].GetProperty("fechaInicio").GetString());
        Assert.Equal("https://www.padelfederacion.es/Paginas/Torneos/2018/master.jpg", torneos[0].GetProperty("cartelUrl").GetString());
        Assert.Equal(JsonValueKind.Null, torneos[1].GetProperty("cartelUrl").ValueKind);
    }

    [Fact]
    public async Task El_Programa_Impulso_sale_entero_y_cada_torneo_con_su_pagina_de_fuera_si_la_tiene()
    {
        var torneos = await new CompeticionFalsos().Api(fabrica).CreateClient()
            .GetFromJsonAsync<JsonElement>(new Uri("/api/v1/competicion/torneos/impulso", UriKind.Relative));

        Assert.Equal([2014, 2013], torneos.EnumerateArray().Select(t => t.GetProperty("id").GetInt32()));
        Assert.Equal("Impulso Castellón", torneos[0].GetProperty("nombre").GetString());
        Assert.Equal("https://ejemplo.test/torneos/impulso", torneos[0].GetProperty("enlace").GetString());
        Assert.Equal(JsonValueKind.Null, torneos[1].GetProperty("enlace").ValueKind);
    }

    [Fact]
    public async Task Las_ligas_son_los_torneos_por_equipos_con_liga()
    {
        var falsos = new CompeticionFalsos();
        await falsos.Api(fabrica).CreateClient().GetAsync(new Uri("/api/v1/competicion/torneos?federacion=13&temporada=2026&liga=true", UriKind.Relative));

        Assert.Equal(new FiltroTorneos(13, 2026, "S", null, "EQUIPOS"), falsos.UltimoFiltro);

        // Las de parejas, si se piden.
        await falsos.Api(fabrica).CreateClient().GetAsync(new Uri("/api/v1/competicion/torneos?federacion=13&temporada=2026&liga=true&tipo=PAREJAS", UriKind.Relative));

        Assert.Equal(new FiltroTorneos(13, 2026, "S", null, "PAREJAS"), falsos.UltimoFiltro);
    }

    [Theory]
    [InlineData("abierta")]
    [InlineData("ABIERTA")]
    public async Task Con_inscripcion_abierta_salen_solo_los_de_plazo_abierto_y_el_que_cierra_antes_primero(string valor)
    {
        var pagina = await new CompeticionFalsos { ConPlazos = true }.Api(fabrica).CreateClient().GetFromJsonAsync<JsonElement>(
            new Uri($"/api/v1/competicion/torneos?federacion=13&temporada=2026&inscripcion={valor}", UriKind.Relative));

        Assert.Equal(2, pagina.GetProperty("total").GetInt32());
        Assert.Equal([2007, 2001], pagina.GetProperty("items").EnumerateArray().Select(t => t.GetProperty("id").GetInt32()));
        // Las entidades HTML del nombre (emojis guardados por la gestión) salen convertidas.
        Assert.Equal("Cierra Mañana ⚽", pagina.GetProperty("items")[0].GetProperty("nombre").GetString());
        // Sin cartel propio: el del banner de eventos que enlaza al torneo. Grupo por su modalidad (SEL_VET).
        Assert.Equal("https://www.padelfederacion.es/refs/images/Banners/Cartel%20Copa.png",
            pagina.GetProperty("items")[0].GetProperty("cartelUrl").GetString());
        // Con preinscripción, también su fin; en los demás, nulo.
        Assert.Equal("2026-11-30T12:00:00", pagina.GetProperty("items")[0].GetProperty("finPreinscripcion").GetString());
        Assert.Equal(JsonValueKind.Null, pagina.GetProperty("items")[1].GetProperty("finPreinscripcion").ValueKind);
        Assert.Equal(["veteranos"], pagina.GetProperty("items")[0].GetProperty("grupos").EnumerateArray().Select(g => g.GetString()));
    }

    [Fact]
    public async Task Sin_el_filtro_de_inscripcion_salen_tambien_los_cerrados_en_el_orden_de_siempre()
    {
        var pagina = await new CompeticionFalsos { ConPlazos = true }.Api(fabrica).CreateClient().GetFromJsonAsync<JsonElement>(
            new Uri("/api/v1/competicion/torneos?federacion=13&temporada=2026", UriKind.Relative));

        Assert.Equal([2001, 2004, 2006, 2007], pagina.GetProperty("items").EnumerateArray().Select(t => t.GetProperty("id").GetInt32()));
    }

    [Theory]
    [InlineData("?federacion=13&temporada=2026&inscripcion=cerrada")]
    [InlineData("?federacion=100&temporada=2026")]
    [InlineData("?federacion=13&temporada=26")]
    [InlineData("?federacion=13&temporada=2026&limite=500")]
    public async Task Los_errores_responden_en_ProblemDetails(string consulta)
    {
        var respuesta = await new CompeticionFalsos().Api(fabrica).CreateClient()
            .GetAsync(new Uri("/api/v1/competicion/torneos" + consulta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
    }
}
