using FEP.Application.Comun;
using FEP.Application.Contenidos;
using FEP.Contracts.Federacion;

namespace FEP.Application.Federacion;

/// <summary>Fila de <c>SFEP_Federaciones</c> (solo columnas no sensibles).</summary>
/// <param name="Web">Web de la federación tal como está en la BD (puede venir sin esquema). La fachada Legacy no la usa.</param>
public sealed record FederacionFila(int Id, string? Nombre, string? Abreviatura, int? IdComunidad, string? Web = null);

/// <summary>Acceso a las federaciones (lo implementa FEP.Infrastructure). Nunca lee credenciales ni claves.</summary>
public interface IFederacionesRepository
{
    /// <summary>Federaciones con identificador menor que 100 (filtro de la API antigua), por identificador.</summary>
    Task<IReadOnlyList<FederacionFila>> ObtenerFederacionesAsync(CancellationToken ct);
}

/// <summary>
/// Caso de uso: listado de federaciones. Origen: operación <c>federaciones</c> de la API antigua. Además de lo que daba
/// la API antigua, lleva la web y la bandera de cada una, calculadas igual que en su ficha, para que la web y la app
/// no tengan que pedir la ficha de cada federación.
/// </summary>
public sealed class ConsultarFederaciones(IFederacionesRepository repositorio, OpcionesContenidos opciones)
{
    public async Task<IReadOnlyList<FederacionDto>> FederacionesAsync(CancellationToken ct) =>
        [.. (await repositorio.ObtenerFederacionesAsync(ct).ConfigureAwait(false))
            .Select(f => new FederacionDto(
                f.Id,
                Texto.Requerido(f.Nombre),
                Texto.Limpio(f.Abreviatura),
                f.IdComunidad,
                ConsultarContenidos.EnlaceSinEsquema(f.Web),
                BanderaUrl(opciones, f.Id)))];

    /// <summary>Bandera de una federación (<c>&lt;id&gt;.jpg</c> en la carpeta de banderas), como en Datos_Federacion.asp.</summary>
    internal static string BanderaUrl(OpcionesContenidos opciones, int id) =>
        $"{opciones.UrlBase}{opciones.CarpetaBanderas}{id.ToString(System.Globalization.CultureInfo.InvariantCulture)}.jpg";
}
