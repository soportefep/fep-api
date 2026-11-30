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
    public async Task Las_ligas_son_los_torneos_por_equipos_con_liga()
    {
        var falsos = new CompeticionFalsos();
        await falsos.Api(fabrica).CreateClient().GetAsync(new Uri("/api/v1/competicion/torneos?federacion=13&temporada=2026&liga=true", UriKind.Relative));

        Assert.Equal(new FiltroTorneos(13, 2026, "S", null, "EQUIPOS"), falsos.UltimoFiltro);
    }

    [Theory]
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
