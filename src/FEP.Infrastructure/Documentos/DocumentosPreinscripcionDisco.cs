using FEP.Application.Competicion;

namespace FEP.Infrastructure.Documentos;

/// <summary>
/// Los PDF de las preinscripciones en una carpeta del servidor de la API (<see cref="OpcionesPreinscripcion.CarpetaDocumentos"/>;
/// si es relativa, junto a la API). Sustituye a la carpeta Gestion\Torneos de la web antigua, con los mismos nombres
/// ({IdAcceso}-autorizacion.pdf). Se escribe primero un temporal y luego se renombra, para no dejar ficheros a medias.
/// </summary>
internal sealed class DocumentosPreinscripcionDisco(OpcionesPreinscripcion opciones) : IDocumentosPreinscripcion
{
    /// <summary>La carpeta, absoluta.</summary>
    internal string Carpeta => Path.GetFullPath(Path.IsPathRooted(opciones.CarpetaDocumentos)
        ? opciones.CarpetaDocumentos
        : Path.Combine(AppContext.BaseDirectory, opciones.CarpetaDocumentos));

    public async Task GuardarAsync(string nombre, byte[] contenido, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        if (string.IsNullOrWhiteSpace(nombre) || nombre != Path.GetFileName(nombre) || nombre.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("Nombre de documento no válido.", nameof(nombre));
        }

        var carpeta = Carpeta;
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
