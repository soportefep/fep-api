using FEP.Application.Competicion;

namespace FEP.Application.Tests.Competicion;

public sealed class TorneosCopaTests
{
    [Theory]
    [InlineData(29904, "COPA", true)]
    [InlineData(29904, " copa   ", true)]    // columna de ancho fijo
    [InlineData(28676, null, true)]          // los números que el ASP llevaba escritos
    [InlineData(28854, "", true)]
    [InlineData(29904, null, false)]
    [InlineData(29904, "COPA1", false)]      // como el ASP: los equipos se crean con el formulario normal
    [InlineData(29904, "SILLA", false)]
    public void La_Copa_se_reconoce_por_el_circuito_o_por_los_numeros_del_ASP(int id, string? circuito, bool copa) =>
        Assert.Equal(copa, TorneosCopa.Es(id, circuito));
}
