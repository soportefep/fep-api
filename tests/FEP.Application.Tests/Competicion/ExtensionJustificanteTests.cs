using System.Text;
using FEP.Application.Competicion;

namespace FEP.Application.Tests.Competicion;

/// <summary>Tipo del justificante de una transferencia, por su contenido (clubes, equipos y licencias).</summary>
public sealed class ExtensionJustificanteTests
{
    [Fact]
    public void Reconoce_pdf_jpg_y_png_por_su_contenido_y_nada_mas()
    {
        Assert.Equal("pdf", PreinscripcionClub.ExtensionJustificante(Encoding.ASCII.GetBytes("%PDF-1.7 prueba")));
        Assert.Equal("jpg", PreinscripcionClub.ExtensionJustificante([0xFF, 0xD8, 0xFF, 0xE0, 0]));
        Assert.Equal("png", PreinscripcionClub.ExtensionJustificante([0x89, 0x50, 0x4E, 0x47, 13, 10, 26, 10, 0]));
        Assert.Null(PreinscripcionClub.ExtensionJustificante(Encoding.ASCII.GetBytes("MZ un programa")));
        Assert.Null(PreinscripcionClub.ExtensionJustificante([]));
    }
}
