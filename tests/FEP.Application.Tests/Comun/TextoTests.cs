using FEP.Application.Comun;

namespace FEP.Application.Tests.Comun;

public sealed class TextoTests
{
    [Theory]
    [InlineData("01234567L", "1234567l", true)]
    [InlineData("12.345.678-Z  ", "12345678Z", true)]
    [InlineData("X0123456L", "x-123456-l", true)]   // NIE: los ceros van detrás de la letra
    [InlineData("0X1234567L", "X1234567L", true)]
    [InlineData("10234567L", "1234567L", false)]    // un cero de en medio sí cuenta
    [InlineData("12345678Z", "12345678S", false)]
    [InlineData("", "", false)]
    [InlineData(null, "00000", false)]
    [InlineData("0000", "00000", false)]
    public void El_mismo_DNI_no_mira_mayusculas_separadores_ni_ceros_de_delante(string? uno, string? otro, bool igual) =>
        Assert.Equal(igual, Texto.MismoDni(uno, otro));
}
