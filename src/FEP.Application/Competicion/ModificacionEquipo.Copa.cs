using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Un club renovado que se puede elegir para un equipo de la Copa.</summary>
public sealed record ClubCopaFila(string IdClub, string? Club);

/// <summary>Equipo de la Copa: de qué federación es (<c>Grupo2</c>) y lo que eligió en el primer paso del ASP.</summary>
/// <param name="Federacion">La federación del equipo (<c>Grupo2</c>, o la de la clave al crearlo).</param>
/// <param name="ComunidadFederacion">Comunidad de esa federación: de ella son los clubes que se pueden elegir.</param>
/// <param name="Club">El club del equipo (<c>Equipo</c>); <c>null</c> al crearlo.</param>
/// <param name="Categoria">Su categoría, de 1 a 6 (<c>PuntosInicio</c>); <c>null</c> al crearlo.</param>
public sealed record CopaEquipoFila(int Federacion, int? ComunidadFederacion, string? Club = null, int? Categoria = null);

/// <summary>Lo que se guarda de un equipo de la Copa, ya comprobado.</summary>
public sealed record CopaGuardado(string Club, int Federacion, int Categoria, string NombreEquipo);

/// <summary>Lo propio de los equipos de la Copa (Camp_Equipos_Copa_*.asp).</summary>
public static class EquipoCopa
{
    /// <summary>Las categorías de la Copa, de la 1 a la 6 (<c>PuntosInicio</c>).</summary>
    public static readonly IReadOnlyList<string> Categorias =
        ["Primera categoría", "Segunda categoría", "Tercera categoría", "Cuarta categoría", "Quinta categoría", "Sexta categoría"];

    /// <summary>Largo máximo del nombre del equipo (el ASP dejaba 255).</summary>
    public const int MaximoNombre = 200;
}

public sealed partial class ModificacionEquipo
{
    /// <summary>Los clubes y las categorías que puede elegir la federación, con los que tiene ya el equipo.</summary>
    internal async Task<CopaEquipoDto> CopaAsync(CopaEquipoFila copa, string? nombreEquipo, CancellationToken ct)
    {
        var clubes = await ClubesCopaAsync(copa, ct).ConfigureAwait(false);
        return new(
            [.. clubes.Select(c => new ClubCopaDto(c.IdClub.Trim(), Texto.Limpio(c.Club) ?? c.IdClub.Trim()))], EquipoCopa.Categorias,
            Texto.Limpio(copa.Club), copa.Categoria is >= 1 and <= 6 ? copa.Categoria : null, Texto.Limpio(nombreEquipo));
    }

    /// <summary>
    /// El club, la categoría y el nombre de un equipo de la Copa (Camp_Equipos_Copa_Intro1.asp). El club tiene que ser uno de los
    /// renovados de la comunidad de la federación: el ASP solo los ofrecía en la lista, pero guardaba el que llegara. Fuera de la
    /// Copa no hace nada y devuelve <c>null</c>.
    /// </summary>
    private async Task<CopaGuardado?> ComprobarCopaAsync(EquipoEdicionFila e, ModificarEquipoDto p, List<string> errores, CancellationToken ct)
    {
        if (e.CopaDatos is not { } copa)
        {
            return null;
        }

        var club = Texto.Limpio(p.ClubCopa);
        var clubes = club is null ? [] : await ClubesCopaAsync(copa, ct).ConfigureAwait(false);
        var elegido = clubes.FirstOrDefault(c => string.Equals(c.IdClub.Trim(), club, StringComparison.OrdinalIgnoreCase));
        if (club is null)
        {
            errores.Add("Elige el club al que pertenece el equipo.");
        }
        else if (elegido is null)
        {
            errores.Add("Ese club no es de los renovados de tu comunidad: elige uno de la lista.");
        }

        if (p.CategoriaCopa is not (>= 1 and <= 6))
        {
            errores.Add("Elige la categoría del equipo.");
        }

        var nombre = Texto.Limpio(p.NombreEquipo)?.ToUpperInvariant();
        if (nombre is null)
        {
            errores.Add("Escribe el nombre del equipo.");
        }
        else if (nombre.Length > EquipoCopa.MaximoNombre)
        {
            errores.Add($"El nombre del equipo no puede pasar de {EquipoCopa.MaximoNombre} caracteres.");
        }

        return elegido is null || nombre is null || nombre.Length > EquipoCopa.MaximoNombre || p.CategoriaCopa is not (>= 1 and <= 6) ? null
            : new(elegido.IdClub.Trim(), copa.Federacion, p.CategoriaCopa.Value, nombre);
    }

    private async Task<IReadOnlyList<ClubCopaFila>> ClubesCopaAsync(CopaEquipoFila copa, CancellationToken ct) =>
        copa.ComunidadFederacion is { } comunidad ? await repositorio.ClubesCopaAsync(comunidad, ct).ConfigureAwait(false) : [];
}
