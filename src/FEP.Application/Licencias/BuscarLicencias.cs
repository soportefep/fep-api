using FEP.Application.Comun;
using FEP.Contracts.Licencias;

namespace FEP.Application.Licencias;

/// <summary>Tipo de licencia del buscador (el desplegable «Tipo Licencia» de Licencias_Buscar).</summary>
public enum TipoLicenciaBuscada
{
    /// <summary>Jugador (J): licencia del último año, de la federación indicada.</summary>
    Jugador,

    /// <summary>Técnico (T): fichas con licencia de técnico, de cualquier federación.</summary>
    Tecnico,

    /// <summary>Juez-árbitro (A): fichas con licencia de árbitro, de cualquier federación.</summary>
    Arbitro,

    /// <summary>Silla de ruedas (S): licencia del último año, de la federación indicada.</summary>
    Silla,
}

/// <summary>Filtro ya comprobado: palabras del nombre (todas deben aparecer) y fecha de nacimiento, al menos uno.</summary>
public sealed record FiltroBusquedaLicencias(
    TipoLicenciaBuscada Tipo, int? IdFederacion, IReadOnlyList<string> Palabras, DateOnly? Nacimiento, int Limite);

/// <summary>Persona encontrada: número de licencia y nombre. Nada más (ni DNI, ni fecha, ni contacto).</summary>
public sealed record LicenciaEncontradaFila(int Licencia, string? Nombre, string? Apellido1, string? Apellido2);

/// <summary>Búsqueda de licencias por nombre o fecha de nacimiento. Origen: Licencias_Buscar.asp.</summary>
public interface IBuscadorLicenciasRepository
{
    /// <summary>Hasta <c>Limite + 1</c> personas, por apellidos y nombre (la de más indica que hay más resultados).</summary>
    Task<IReadOnlyList<LicenciaEncontradaFila>> BuscarAsync(FiltroBusquedaLicencias filtro, CancellationToken ct);
}

/// <summary>
/// Buscador público de licencias («Busca tu licencia»): para que cada persona encuentre su número. Mismas reglas que
/// Licencias_Buscar.asp, con parámetros (el ASP concatenaba el texto en el SQL):
/// <list type="bullet">
/// <item>Jugador y silla: federación obligatoria (como pedía el formulario).</item>
/// <item>Hay que dar un texto (palabras del nombre o los apellidos, todas deben aparecer) o una fecha de nacimiento, o ambos.</item>
/// <item>Devuelve solo número, nombre y apellidos, y como mucho <see cref="MaximoResultados"/> (el ASP no tenía tope).</item>
/// </list>
/// </summary>
public sealed class BuscarLicencias(IBuscadorLicenciasRepository repositorio, IReloj reloj)
{
    /// <summary>Resultados como mucho por búsqueda.</summary>
    public const int MaximoResultados = 50;

    /// <summary>Letras mínimas del texto (sin espacios) si no se da la fecha de nacimiento.</summary>
    public const int MinimoLetras = 3;

    private const int MaximoPalabras = 5;

    private static readonly Dictionary<string, TipoLicenciaBuscada> Tipos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["jugador"] = TipoLicenciaBuscada.Jugador, ["tecnico"] = TipoLicenciaBuscada.Tecnico,
        ["arbitro"] = TipoLicenciaBuscada.Arbitro, ["silla"] = TipoLicenciaBuscada.Silla,
    };

    public async Task<Resultado<BusquedaLicenciasDto>> BuscarAsync(
        string? tipo, int? federacion, string? texto, DateOnly? nacimiento, CancellationToken ct)
    {
        if (!Tipos.TryGetValue(tipo?.Trim() ?? string.Empty, out var t))
        {
            return Resultado<BusquedaLicenciasDto>.Invalido(nameof(tipo), "El tipo debe ser jugador, tecnico, arbitro o silla.");
        }

        var conFederacion = t is TipoLicenciaBuscada.Jugador or TipoLicenciaBuscada.Silla;
        if (conFederacion && federacion is not (>= 1 and <= 99))
        {
            return Resultado<BusquedaLicenciasDto>.Invalido(nameof(federacion), "Indica la federación de la licencia (1–99).");
        }

        var palabras = (texto ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (palabras.Length > MaximoPalabras || palabras.Any(p => p.Length > 50))
        {
            return Resultado<BusquedaLicenciasDto>.Invalido(nameof(texto), $"Escribe como mucho {MaximoPalabras} palabras.");
        }

        if (nacimiento is null && palabras.Sum(p => p.Length) < MinimoLetras)
        {
            return Resultado<BusquedaLicenciasDto>.Invalido(
                nameof(texto), $"Escribe al menos {MinimoLetras} letras del nombre o los apellidos, o la fecha de nacimiento.");
        }

        if (nacimiento is { Year: < 1900 } || nacimiento > reloj.HoyMadrid)
        {
            return Resultado<BusquedaLicenciasDto>.Invalido(nameof(nacimiento), "La fecha de nacimiento no es válida.");
        }

        var filas = await repositorio.BuscarAsync(
            new FiltroBusquedaLicencias(t, conFederacion ? federacion : null, palabras, nacimiento, MaximoResultados), ct).ConfigureAwait(false);
        var prefijo = t == TipoLicenciaBuscada.Silla ? "PS" : string.Empty;
        return Resultado<BusquedaLicenciasDto>.Ok(new BusquedaLicenciasDto(
            [.. filas.Take(MaximoResultados).Select(f => new LicenciaEncontradaDto(
                f.Licencia, prefijo + f.Licencia, Limpio(f.Nombre), Limpio(f.Apellido1), Limpio(f.Apellido2)))],
            filas.Count > MaximoResultados));
    }

    private static string? Limpio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
