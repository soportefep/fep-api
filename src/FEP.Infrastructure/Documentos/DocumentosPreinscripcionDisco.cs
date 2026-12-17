using FEP.Application.Competicion;
using FEP.Application.Licencias;

namespace FEP.Infrastructure.Documentos;

/// <summary>
/// Los PDF de las preinscripciones en una carpeta del servidor de la API (<see cref="OpcionesPreinscripcion.CarpetaDocumentos"/>;
/// si es relativa, junto a la API). Sustituye a la carpeta Gestion\Torneos de la web antigua, con los mismos nombres
/// ({IdAcceso}-autorizacion.pdf). Se escribe primero un temporal y luego se renombra, para no dejar ficheros a medias.
/// </summary>
internal sealed class DocumentosPreinscripcionDisco(OpcionesPreinscripcion opciones) : IDocumentosPreinscripcion
{
    /// <summary>La carpeta, absoluta.</summary>
    internal string Carpeta => CarpetaDisco.Absoluta(opciones.CarpetaDocumentos);

    public Task GuardarAsync(string nombre, byte[] contenido, CancellationToken ct) => CarpetaDisco.GuardarAsync(Carpeta, nombre, contenido, ct);
}

/// <summary>
/// Los justificantes de las licencias, en los adjuntos de la gestión (<see cref="OpcionesAltaLicencias.CarpetaDocumentos"/>):
/// aparte de los de torneos, porque Ficha.asp los busca en Gestion\Adjuntos.
/// </summary>
internal sealed class DocumentosLicenciasDisco(OpcionesAltaLicencias opciones) : IDocumentosLicencias
{
    public Task GuardarAsync(string nombre, byte[] contenido, CancellationToken ct) => string.IsNullOrWhiteSpace(opciones.CarpetaDocumentos)
        ? throw new InvalidOperationException("Falta AltaLicencias:CarpetaDocumentos: no hay dónde guardar los justificantes de las licencias.")
        : CarpetaDisco.GuardarAsync(CarpetaDisco.Absoluta(opciones.CarpetaDocumentos.Trim()), nombre, contenido, ct);
}

/// <summary>Guardar un documento en una carpeta del servidor de la API.</summary>
internal static class CarpetaDisco
{
    /// <summary>La carpeta, absoluta; si es relativa, junto a la API.</summary>
    internal static string Absoluta(string carpeta) => Path.GetFullPath(Path.IsPathRooted(carpeta) ? carpeta : Path.Combine(AppContext.BaseDirectory, carpeta));

    internal static async Task GuardarAsync(string carpeta, string nombre, byte[] contenido, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        if (string.IsNullOrWhiteSpace(nombre) || nombre != Path.GetFileName(nombre) || nombre.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("Nombre de documento no válido.", nameof(nombre));
        }

        Directory.CreateDirectory(carpeta);
        var destino = Path.Combine(carpeta, nombre);
        var temporal = destino + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temporal, contenido, ct).ConfigureAwait(false);
            File.Move(temporal, destino, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporal))
            {
                File.Delete(temporal);
            }
        }
    }
}
