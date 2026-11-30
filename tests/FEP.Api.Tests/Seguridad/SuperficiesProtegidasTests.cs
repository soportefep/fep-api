using System.Net;
using FEP.Api.Controllers;

namespace FEP.Api.Tests.Seguridad;

/// <summary>
/// Sin sesión, la superficie pública responde y todas las protegidas devuelven 401 (nunca 200 ni 500).
/// Usa los controladores de prueba de <c>Soporte/</c>, que heredan de cada base de superficie. La fachada Legacy
/// responde el estado 001 de la API antigua (ver <c>Legacy/TerritoriosLegacyTests</c>).
/// </summary>
public sealed class SuperficiesProtegidasTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    [Fact]
    public async Task La_superficie_publica_responde_sin_sesion()
    {
        var respuesta = await fabrica.CreateClient()
            .GetAsync(new Uri("/" + RutasApi.Publico + "/prueba-superficie", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Theory]
    [InlineData(RutasApi.Me + "/prueba-superficie")]
    [InlineData(RutasApi.Gestion + "/prueba-superficie")]
    [InlineData(RutasApi.Partners + "/prueba-superficie")]
    public async Task Las_superficies_protegidas_responden_401_sin_sesion(string ruta)
    {
        var respuesta = await fabrica.CreateClient().GetAsync(new Uri("/" + ruta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }
}
