using FEP.Application.Competicion;
using FEP.Application.Licencias;
using FEP.Infrastructure.Documentos;

namespace FEP.Infrastructure.Tests;

/// <summary>Los justificantes de licencias van a su carpeta (Gestion\Adjuntos), no a la de los torneos.</summary>
public sealed class DocumentosLicenciasDiscoTests
{
    [Fact]
    public async Task Cada_documento_va_a_su_carpeta_y_sin_carpeta_de_licencias_no_se_guarda()
    {
        var raiz = Path.Combine(Path.GetTempPath(), "fep-docs-" + Guid.NewGuid().ToString("N"));
        var (licencias, torneos) = (Path.Combine(raiz, "Adjuntos"), Path.Combine(raiz, "Torneos"));
        try
        {
            await new DocumentosLicenciasDisco(new OpcionesAltaLicencias { CarpetaDocumentos = licencias }).GuardarAsync("licencia.pdf", [1], default);
            await new DocumentosPreinscripcionDisco(new OpcionesPreinscripcion { CarpetaDocumentos = torneos }).GuardarAsync("torneo.pdf", [2], default);

            Assert.Equal(["licencia.pdf"], Directory.GetFiles(licencias).Select(Path.GetFileName));
            Assert.Equal(["torneo.pdf"], Directory.GetFiles(torneos).Select(Path.GetFileName));
            await Assert.ThrowsAsync<InvalidOperationException>(() => new DocumentosLicenciasDisco(new OpcionesAltaLicencias()).GuardarAsync("x.pdf", [1], default));
            await Assert.ThrowsAsync<ArgumentException>(() =>
                new DocumentosLicenciasDisco(new OpcionesAltaLicencias { CarpetaDocumentos = licencias }).GuardarAsync("../x.pdf", [1], default));
        }
        finally
        {
            if (Directory.Exists(raiz))
            {
                Directory.Delete(raiz, true);
            }
        }
    }
}
