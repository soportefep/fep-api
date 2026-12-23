using FEP.Application.Competicion;

namespace FEP.Application.Tests.Competicion;

/// <summary>Página de un torneo en otra web (<c>LinkCuadros</c>), como la escribe la gestión.</summary>
public sealed class EnlaceExternoTests
{
    [Theory]
    [InlineData("www.ejemplo.test/if_torneos.aspx?IdTorneo=1", "https://www.ejemplo.test/if_torneos.aspx?IdTorneo=1")]
    [InlineData(" ejemplo.test/torneos/open/ ", "https://ejemplo.test/torneos/open/")]
    [InlineData("https://ejemplo.test/a", "https://ejemplo.test/a")]
    [InlineData("http://ejemplo.test/a", "http://ejemplo.test/a")]
    [InlineData("\\\\ejemplo.test/a", "https://ejemplo.test/a")]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("#", null)]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("pendiente", null)]
    public void Es_una_direccion_web_o_nada(string? guardado, string? enlace) =>
        Assert.Equal(enlace, ConsultarTorneos.EnlaceExterno(guardado));
}
