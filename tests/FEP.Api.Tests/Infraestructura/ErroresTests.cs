using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Api.Controllers;

namespace FEP.Api.Tests.Infraestructura;

/// <summary>Los errores responden siempre en ProblemDetails, con un <c>code</c> estable y el <c>traceId</c> de la petición.</summary>
public sealed class ErroresTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private async Task<(HttpResponseMessage Respuesta, JsonElement Cuerpo)> Get(string ruta)
    {
        var respuesta = await fabrica.CreateClient().GetAsync(new Uri(ruta, UriKind.Relative));
        return (respuesta, await respuesta.Content.ReadFromJsonAsync<JsonElement>());
    }

    [Fact]
    public async Task Una_ruta_inexistente_responde_404_con_code_y_traceId()
    {
        var (respuesta, cuerpo) = await Get("/api/v1/no-existe");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-encontrado", cuerpo.GetProperty("code").GetString());
        Assert.False(string.IsNullOrEmpty(cuerpo.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Sin_sesion_responde_401_con_code_no_autenticado()
    {
        var (respuesta, cuerpo) = await Get("/" + RutasApi.Me + "/prueba-superficie");

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-autenticado", cuerpo.GetProperty("code").GetString());
    }
}
