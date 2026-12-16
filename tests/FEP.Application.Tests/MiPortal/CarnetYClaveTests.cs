using System.Text;
using FEP.Application.MiPortal;

namespace FEP.Application.Tests.MiPortal;

public sealed class CarnetYClaveTests
{
    private static CarnetDatos Datos(byte[]? foto = null) => new(
        "Ana", "Núñez (Prueba)", "00000000T", "Jugador", 900001, 2026, "Club Uno", "Federación Madrileña", new DateTime(2026, 12, 31),
        new DateTime(1990, 5, 1), foto);

    [Fact]
    public void El_carnet_es_un_pdf_completo_con_tildes_en_winansi_y_parentesis_escapados()
    {
        var pdf = CarnetPdf.Generar(Datos());
        var texto = Encoding.Latin1.GetString(pdf);

        Assert.StartsWith("%PDF-1.4", texto, StringComparison.Ordinal);
        Assert.EndsWith("%%EOF\n", texto, StringComparison.Ordinal);
        Assert.Contains("NÚÑEZ \\(PRUEBA\\)", texto, StringComparison.Ordinal);
        Assert.Contains("/MediaBox [0 0 242.65 153.07]", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("/Im1", texto, StringComparison.Ordinal);
        // La tabla xref apunta a cada objeto.
        var xref = int.Parse(texto[(texto.LastIndexOf("startxref\n", StringComparison.Ordinal) + 10)..].Split('\n')[0], System.Globalization.CultureInfo.InvariantCulture);
        Assert.StartsWith("xref", texto[xref..], StringComparison.Ordinal);
    }

    [Fact]
    public void Con_un_jpeg_lo_incrusta_con_su_tamano_y_si_no_es_jpeg_lo_ignora()
    {
        // JPEG mínimo: SOI + SOF0 de 3×2 píxeles y 3 componentes.
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0x02, 0x00, 0x03, 0x03, 1, 0x11, 0, 2, 0x11, 0, 3, 0x11, 0, 0xFF, 0xD9];

        var con = Encoding.Latin1.GetString(CarnetPdf.Generar(Datos(jpeg)));
        var sin = Encoding.Latin1.GetString(CarnetPdf.Generar(Datos([1, 2, 3, 4, 5])));

        Assert.Contains("/Width 3 /Height 2 /ColorSpace /DeviceRGB", con, StringComparison.Ordinal);
        Assert.DoesNotContain("/Im1", sin, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("abc$12=3", new[] { "abc$12=3", "abc123" })]
    [InlineData("a;b'c", new[] { "a;b'c", "a,b´c" })]
    [InlineData("Normal123", new[] { "Normal123" })]
    public void La_clave_se_prueba_tambien_como_la_guardaba_la_web_antigua(string clave, string[] esperadas) =>
        Assert.Equal(esperadas, ClaveWebAntigua.Candidatas(clave));

    [Theory]
    [InlineData("abcd1234", true)]
    [InlineData("Peña_2026", true)]
    [InlineData("corta1", false)]
    [InlineData("demasiadolarga", false)]
    [InlineData("con$igno1", false)]
    public void Las_claves_nuevas_tienen_8_a_10_caracteres_seguros(string clave, bool valida) =>
        Assert.Equal(valida, ClaveWebAntigua.Valida(clave));
}
