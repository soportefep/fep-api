using System.Collections.Concurrent;
using FEP.Application.Comun;

namespace FEP.Application.Competicion;

/// <summary>
/// Intentos fallidos de clave personal por licencia: tras <see cref="Maximo"/> fallos en <see cref="Ventana"/>, esa
/// licencia queda bloqueada hasta que pase la ventana. Frena que se prueben claves una tras otra contra un mismo
/// jugador aunque lleguen desde muchas IP (o todas desde el servidor de la web). En memoria: la API corre en un solo
/// servidor; al reiniciarla se olvidan.
/// </summary>
public sealed class IntentosClave(IReloj reloj, int maximo = IntentosClave.Maximo, TimeSpan? duracion = null)
{
    /// <summary>Fallos permitidos por licencia en la ventana.</summary>
    public const int Maximo = 5;

    /// <summary>Ventana de los fallos (y duración del bloqueo) por defecto.</summary>
    public static readonly TimeSpan Ventana = TimeSpan.FromMinutes(15);

    /// <summary>Ventana de los fallos y duración del bloqueo de esta instancia.</summary>
    public TimeSpan Duracion { get; } = duracion ?? Ventana;

    private readonly ConcurrentDictionary<int, (int Fallos, DateTimeOffset Desde)> fallos = new();

    /// <summary>Si esa licencia está bloqueada ahora.</summary>
    public bool Bloqueada(int licencia) =>
        fallos.TryGetValue(licencia, out var f) && f.Fallos >= maximo && reloj.AhoraUtc - f.Desde < Duracion;

    /// <summary>Apunta un fallo de esa licencia.</summary>
    public void Fallo(int licencia)
    {
        var ahora = reloj.AhoraUtc;
        fallos.AddOrUpdate(licencia, _ => (1, ahora), (_, f) => ahora - f.Desde >= Duracion ? (1, ahora) : (f.Fallos + 1, f.Desde));
        if (fallos.Count > 10_000)
        {
            // No crece sin fin: fuera los que ya han caducado.
            foreach (var (clave, valor) in fallos)
            {
                if (ahora - valor.Desde >= Duracion)
                {
                    fallos.TryRemove(clave, out _);
                }
            }
        }
    }

    /// <summary>Clave correcta: olvida los fallos de esa licencia.</summary>
    public void Acierto(int licencia) => fallos.TryRemove(licencia, out _);
}
