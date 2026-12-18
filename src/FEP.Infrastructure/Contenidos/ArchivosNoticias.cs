using System.Text.Json;
using FEP.Application.Gestion;
using Microsoft.Extensions.Logging;

namespace FEP.Infrastructure.Contenidos;

/// <summary>
/// Fotos y documentos de las noticias en la carpeta de la web (<c>refs\Noticias\</c>, <see cref="OpcionesGestionNoticias.CarpetaArchivos"/>).
/// El nombre ya viene validado (letras, cifras, guiones y extensión conocida); aun así se comprueba que no salga de la
/// carpeta y nunca se pisa un archivo que ya exista.
/// </summary>
internal sealed class ArchivosNoticias(OpcionesGestionNoticias opciones, ILogger<ArchivosNoticias> log) : IArchivosNoticias
{
    public bool Configurado => !string.IsNullOrWhiteSpace(opciones.CarpetaArchivos);

    public async Task<bool> GuardarAsync(string nombre, byte[] contenido, CancellationToken ct)
    {
        if (!Configurado)
        {
            return false;
        }
        try
        {
            var carpeta = Path.GetFullPath(opciones.CarpetaArchivos!);
            var ruta = Path.GetFullPath(Path.Combine(carpeta, nombre));
            if (!string.Equals(Path.GetDirectoryName(ruta), carpeta.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            Directory.CreateDirectory(carpeta);
            await using var f = new FileStream(ruta, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await f.WriteAsync(contenido, ct).ConfigureAwait(false);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.LogError(e, "No se ha podido guardar el archivo de noticia {Nombre}", nombre);
            return false;
        }
    }
}

/// <summary>
/// Banner de la web nueva en un archivo JSON (<see cref="OpcionesGestionNoticias.ArchivoBanner"/>), el mismo formato que
/// escribía el módulo del SFEP: <c>{"fija":2976,"posiciones":[id|null,id|null,id|null],"quien":44,"fecha":"..."}</c>.
/// Se escribe en un temporal y se cambia de nombre, para que quien lo lea nunca vea uno a medias.
/// </summary>
internal sealed class BannerNoticiasArchivo(OpcionesGestionNoticias opciones, ILogger<BannerNoticiasArchivo> log) : IBannerNoticias
{
    private static readonly SemaphoreSlim Cerrojo = new(1, 1);

    private sealed record Contenido(int Fija, IReadOnlyList<int?> Posiciones, int Quien, DateTimeOffset Fecha);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<int?>?> LeerAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(opciones.ArchivoBanner) || !File.Exists(opciones.ArchivoBanner))
        {
            return null;
        }
        try
        {
            await using var f = File.OpenRead(opciones.ArchivoBanner);
            var c = await JsonSerializer.DeserializeAsync<Contenido>(f, Json, ct).ConfigureAwait(false);
            return c?.Posiciones is { Count: 3 } p ? p : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            log.LogWarning(e, "No se ha podido leer el banner de noticias");
            return null;
        }
    }

    public async Task<bool> GuardarAsync(IReadOnlyList<int?> posiciones, int fija, int usuario, DateTimeOffset cuando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(opciones.ArchivoBanner))
        {
            return false;
        }
        await Cerrojo.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var ruta = Path.GetFullPath(opciones.ArchivoBanner);
            Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
            var temporal = ruta + ".tmp";
            await File.WriteAllTextAsync(temporal, JsonSerializer.Serialize(new Contenido(fija, posiciones, usuario, cuando), Json), ct).ConfigureAwait(false);
            File.Move(temporal, ruta, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.LogError(e, "No se ha podido guardar el banner de noticias");
            return false;
        }
        finally
        {
            Cerrojo.Release();
        }
    }
}
