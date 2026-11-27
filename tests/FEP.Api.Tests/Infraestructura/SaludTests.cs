using System.Net;

namespace FEP.Api.Tests.Infraestructura;

/// <summary>Comprobaciones de salud, sin tocar ninguna base de datos.</summary>
public sealed class SaludTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    [Fact]
    public async Task Live_responde_200_sin_consultar_la_bd()
    {
        var respuesta = await fabrica.CreateClient().GetAsync(new Uri("/health/live", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("Healthy", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Ready_responde_503_si_no_hay_cadena_de_conexion()
    {
        var respuesta = await fabrica.CreateClient().GetAsync(new Uri("/health/ready", UriKind.Relative));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
    }
}
