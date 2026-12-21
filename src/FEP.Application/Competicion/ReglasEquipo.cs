using FEP.Application.Comun;

namespace FEP.Application.Competicion;

/// <summary>Una fila del desglose del torneo (<c>SFEP_Torneos_Desglose</c>) del género del equipo.</summary>
public sealed record DesgloseEquipoFila(
    int? NumJugMin, int? NumJugMax, int? NumJugadoresPuntuan, int? AnoMin, int? AnoMax, string? Comunitarios, string? Residentes,
    string? Extranjeros);

/// <summary>Ficha y licencia de un jugador/a, con lo que hace falta para saber si puede jugar en el equipo (datoobs.asp).</summary>
/// <param name="AnioLicencia">Año de su última licencia de jugador hasta el año en curso.</param>
/// <param name="ComunidadClub">Comunidad del club de esa licencia (para los equipos de federaciones).</param>
/// <param name="Vinculado">Si este año ya ha jugado un campeonato de España por un club (<c>TorneoNac</c>).</param>
/// <param name="ClubVinculado">El club nacional de ese año, si está vinculado.</param>
/// <param name="EnOtroEquipo">Si ya está en otro equipo (no eliminado) de este torneo.</param>
/// <param name="CategoriaMenores">Abreviatura de su categoría de menores por año de nacimiento, si lo es.</param>
/// <param name="FederacionLicencia">Federación que tramitó esa licencia (<c>SFEP_Licencia.Federacion</c>).</param>
/// <param name="OpcionLicencia">Opción de esa licencia (<c>OpcionLicencia</c>): C y S no valen en la Copa.</param>
public sealed record FichaJugadorFila(
    int Licencia, string? Nombre, string? Apellido1, string? Apellido2, string? Dni, DateTime? FechaNac, string? Genero, string? Movil,
    string? Email, string? Nacionalidad, string? Espanol, string? AutorizadoFep, string? Comunitario, string? Residente,
    int? AnioLicencia, string? Tramitado, string? ClubLicencia, string? ClubNacional, int? ComunidadClub, bool Vinculado,
    string? ClubVinculado, bool Sancionado, bool EnOtroEquipo, string? CategoriaMenores, decimal? Puntos = null,
    int? FederacionLicencia = null, string? OpcionLicencia = null)
{
    public string NombreCompleto => string.Join(' ', new[] { Nombre, Apellido1, Apellido2 }.Select(Texto.Limpio).OfType<string>());
}

/// <summary>Una licencia de un tipo (J, T o A) con su ficha: para el capitán/a y los técnicos/as.</summary>
/// <param name="Renovada">Si está tramitada para el año en curso.</param>
/// <param name="RegistroTecnicos">Si está en el Registro Nacional de Técnicos (<c>AutorizacionLOPDTecnico = 'S'</c>).</param>
public sealed record LicenciaPersonaFila(int Licencia, string? Tipo, string? Nombre, bool Renovada, bool RegistroTecnicos);

/// <summary>Lo que el desglose del torneo pide a los equipos de un género, juntando sus filas.</summary>
/// <param name="Minimo">Mínimo de jugadores para participar (solo es un aviso).</param>
/// <param name="Maximo">Máximo de jugadores por equipo.</param>
/// <param name="Puntuan">Cuántos jugadores suman puntos para el equipo (0: todos).</param>
/// <param name="AnoMin">Año de nacimiento más antiguo admitido (0 o null: sin límite).</param>
/// <param name="AnoMax">Año de nacimiento más reciente admitido.</param>
public sealed record ReglasDesglose(
    int? Minimo, int? Maximo, int Puntuan, int? AnoMin, int? AnoMax, bool Comunitarios, bool Residentes, bool Extranjeros);

/// <summary>
/// Reglas de los equipos de Camp_Equipos_Equipo_Modificar.asp y sus ayudantes (datoobs.asp, datocategoria.asp,
/// datotecnicoobs.asp, datocapitanobs.asp). Aquí se comprueban en el servidor; el ASP se fiaba de lo que mandaba el navegador.
/// </summary>
public static class ReglasEquipo
{
    /// <summary>Máximo de jugadores del formulario de la web actual, si el torneo no tiene <c>NumJugMax</c>.</summary>
    public const int MaximoFormulario = 25;

    /// <summary>Técnicos/as por equipo.</summary>
    public const int MaximoTecnicos = 5;

    /// <summary>
    /// Junta las filas del desglose del género del equipo (en menores hay una por categoría): el máximo mayor, y las
    /// restricciones solo si todas las filas las tienen (el ASP miraba solo la primera fila).
    /// </summary>
    public static ReglasDesglose Desglose(IEnumerable<DesgloseEquipoFila> filas)
    {
        var f = filas.ToList();
        int? Mayor(Func<DesgloseEquipoFila, int?> campo) => f.Select(campo).Where(x => x is > 0).Max();
        static bool Si(string? v) => Texto.Limpio(v)?.ToUpperInvariant() != "N";
        return new(
            Mayor(x => x.NumJugMin), Mayor(x => x.NumJugMax), Mayor(x => x.NumJugadoresPuntuan) ?? 0,
            f.Count > 0 && f.All(x => x.AnoMin is > 0) ? f.Min(x => x.AnoMin) : null,
            f.Count > 0 && f.All(x => x.AnoMax is > 0) ? f.Max(x => x.AnoMax) : null,
            f.Count == 0 || f.Any(x => Si(x.Comunitarios)), f.Count == 0 || f.Any(x => Si(x.Residentes)),
            f.Count == 0 || f.Any(x => Si(x.Extranjeros)));
    }

    /// <summary>
    /// Por qué un jugador/a nuevo no puede entrar en el equipo, o <c>null</c> si puede (datoobs.asp). Los textos son los de la
    /// web actual.
    /// </summary>
    /// <param name="f">Su ficha y licencia; <c>null</c> si no existe.</param>
    /// <param name="anio">Año en curso.</param>
    /// <param name="generoEquipo">M, F o X.</param>
    /// <param name="d">Lo que pide el desglose del torneo.</param>
    /// <param name="claseEquipos">CLUBES, AUTONOMICA o PROVINCIAL.</param>
    /// <param name="clubEquipo">Club del equipo (en CLUBES).</param>
    /// <param name="comunidadFederacion">Comunidad de la federación del equipo (en AUTONOMICA o PROVINCIAL).</param>
    /// <param name="empresas">Torneo de empresas: el ASP no comprobaba nada.</param>
    /// <param name="federacionCopa">
    /// Copa (datoobsCELA.asp): la federación del equipo. Las licencias C y S no valen y, en los torneos de clubes, la licencia tiene
    /// que ser de esa federación; el club no se mira.
    /// </param>
    public static string? ErrorJugador(
        FichaJugadorFila? f, int anio, string? generoEquipo, ReglasDesglose d, string? claseEquipos, string? clubEquipo,
        int? comunidadFederacion, bool empresas, int? federacionCopa = null)
    {
        if (f is null)
        {
            return "No existe esta licencia";
        }

        if (empresas)
        {
            return null;
        }

        if (f.AnioLicencia is null)
        {
            return "No existe esta licencia";
        }

        if (f.AnioLicencia != anio || Si(f.Tramitado) == false)
        {
            return "Licencia No Renovada";
        }

        if (f.EnOtroEquipo)
        {
            return "Inscrito en otro equipo";
        }

        if (f.FechaNac is null)
        {
            return "Fecha Nacimiento no disponible";
        }

        var genero = Texto.Limpio(f.Genero)?.ToUpperInvariant();
        if ((Texto.Limpio(generoEquipo)?.ToUpperInvariant(), genero) is ("M", "F") or ("F", "M"))
        {
            return "Error de género";
        }

        if (federacionCopa is not null && Texto.Limpio(f.OpcionLicencia)?.ToUpperInvariant() is "C" or "S")
        {
            return "Error tipo licencia";
        }

        if (f.Sancionado)
        {
            return "Jugador Sancionado";
        }

        var espanol = Si(f.Espanol);
        var comunitario = Si(f.Comunitario) == true;
        var residente = Si(f.Residente) == true;
        if ((!d.Comunitarios && comunitario) || (!d.Residentes && residente)
            || (!d.Extranjeros && espanol == false && Si(f.Comunitario) == false && Si(f.Residente) == false))
        {
            return "Error de Nacionalidad";
        }

        if (espanol == false && Si(f.AutorizadoFep) == false)
        {
            return "No autorizado FEP";
        }

        var nacido = f.FechaNac.Value.Year;
        if ((d.AnoMin is { } min && min > nacido) || (d.AnoMax is { } max && max < nacido))
        {
            return "Error de Edad";
        }

        if (federacionCopa is { } federacion)
        {
            return Texto.Limpio(claseEquipos)?.ToUpperInvariant() == "CLUBES" && f.FederacionLicencia != federacion ? "Licencia por otra Federación" : null;
        }

        return Texto.Limpio(claseEquipos)?.ToUpperInvariant() switch
        {
            "CLUBES" => ErrorClub(f, Club(clubEquipo)),
            "AUTONOMICA" or "PROVINCIAL" => comunidadFederacion is { } c && f.ComunidadClub == c ? null : "Licencia por otra Federación",
            _ => null,
        };
    }

    /// <summary>Club por el que juega (el nacional o, si no tiene, el de la licencia), como datoobs.asp.</summary>
    private static string? ErrorClub(FichaJugadorFila f, string? club)
    {
        if (Club(f.ClubNacional) is { } nacional)
        {
            if (!Igual(nacional, club))
            {
                return "Club Nacional distinto";
            }
        }
        else if (Club(f.ClubLicencia) is not { } licencia)
        {
            return "Club no disponible";
        }
        else if (!Igual(licencia, club))
        {
            return "Club Competición distinto";
        }

        return f.Vinculado && !Igual(Club(f.ClubVinculado), club) ? "Vinculado a otro club" : null;
    }

    private static string? Club(string? id) => Texto.Limpio(id) is { } c && c != "--" ? c : null;

    private static bool Igual(string? a, string? b) => a is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>S → true, N → false, otro → null.</summary>
    private static bool? Si(string? v) => Texto.Limpio(v)?.ToUpperInvariant() switch
    {
        "S" => true,
        "N" => false,
        _ => null,
    };

    /// <summary>Categoría como datocategoria.asp: la de menores por año de nacimiento o, si no, por edad.</summary>
    public static string? Categoria(DateTime? fechaNac, string? categoriaMenores, int anio)
    {
        if (fechaNac is not { } nac)
        {
            return null;
        }

        if (Texto.Limpio(categoriaMenores) is { } menores)
        {
            return menores;
        }

        return (anio - nac.Year) switch
        {
            >= 55 => "CAT55",
            >= 50 => "CAT50",
            >= 45 => "CAT45",
            >= 40 => "CAT40",
            >= 35 => "CAT35",
            _ => "SEN",
        };
    }

    /// <summary>
    /// Por qué no vale la licencia del capitán/a o de un técnico/a, o <c>null</c> si vale (datocapitanobs.asp y
    /// datotecnicoobs.asp): que exista de ese tipo, renovada este año y, si es técnico/a, en el Registro de Técnicos.
    /// </summary>
    public static string? ErrorPersona(LicenciaPersonaFila? l, bool tecnico) =>
        l is null ? (tecnico ? "No existe ningún técnico con este número" : "No existe esta licencia")
        : !l.Renovada ? "Licencia no renovada"
        : tecnico && !l.RegistroTecnicos ? "No está inscrito en el Registro Nacional de Técnicos"
        : null;
}
