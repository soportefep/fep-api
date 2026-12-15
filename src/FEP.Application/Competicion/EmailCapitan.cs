using System.Globalization;
using FEP.Application.Comun;
using FEP.Application.Licencias;

namespace FEP.Application.Competicion;

/// <summary>
/// El email del capitán/a de un equipo: el de la ficha de su licencia. El del equipo no sirve, porque lo escribe quien hace
/// la inscripción y suele ser el del responsable del club.
/// </summary>
public sealed class EmailCapitan(ISolicitudClaveRepository fichas)
{
    private static readonly char[] Tipos = ['J', 'T', 'A'];

    /// <summary>
    /// El email y el nombre del capitán/a; <c>null</c> si no tiene email o no se puede saber quién es. Un mismo número puede
    /// ser de una persona como jugador y de otra como técnico: si el equipo no dice el tipo (Copa, selecciones y ligas), solo
    /// vale la ficha cuyo nombre está en el del capitán/a, y solo si todas las que coinciden llevan al mismo email.
    /// </summary>
    public async Task<(string Email, string? Nombre)?> BuscarAsync(string? tipo, int? licencia, string? capitan, CancellationToken ct)
    {
        if (licencia is not > 0)
        {
            return null;
        }

        if (Texto.Limpio(tipo)?.ToUpperInvariant() is { Length: 1 } t && t[0] is 'J' or 'S' or 'T' or 'A')
        {
            return Valido(await fichas.FichaAsync(Texto.Limpio(tipo)!.ToUpperInvariant()[0], licencia.Value, ct).ConfigureAwait(false));
        }

        List<(string Email, string? Nombre)> encontrados = [];
        foreach (var posible in Tipos)
        {
            var ficha = await fichas.FichaAsync(posible, licencia.Value, ct).ConfigureAwait(false);
            if (Texto.Limpio(ficha?.Nombre) is { } nombre && Contiene(capitan, nombre))
            {
                if (Valido(ficha) is not { } v)
                {
                    return null;
                }
                encontrados.Add(v);
            }
        }

        return encontrados.Count > 0 && encontrados.All(x => string.Equals(x.Email, encontrados[0].Email, StringComparison.OrdinalIgnoreCase))
            ? encontrados[0] : null;
    }

    private static (string Email, string? Nombre)? Valido(FichaClaveFila? ficha) =>
        Texto.Limpio(ficha?.Email) is { } email && System.Net.Mail.MailAddress.TryCreate(email, out var m) && m.Address == email
            ? (email, Texto.Limpio(ficha!.Nombre)) : null;

    private static bool Contiene(string? capitan, string nombre) =>
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(
            " " + Texto.Limpio(capitan) + " ", " " + nombre + " ", CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}
