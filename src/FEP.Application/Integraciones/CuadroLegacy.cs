using System.Globalization;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Legacy;

namespace FEP.Application.Integraciones;

/// <summary>
/// Fachada Legacy de Cuadro y Enfrentamientos (Partidos.asp): el cuadro de una categoría con sus líneas, cabezas de serie,
/// clasificación de liguilla, horarios y resultados, con la MISMA respuesta que la API antigua (ver
/// docs/api-antigua/competicion-cuadros.md), incluidos los valores que el ASP arrastraba de una fila a otra (ronda,
/// letra de previa, pareja de las cabezas de serie, incidencia). Enfrentamientos añade ids y cambia el formato del horario.
/// Los parámetros ya llegan limpios (variante G) y no vacíos.
/// </summary>
public sealed class CuadroLegacy(ICuadrosRepository repositorio)
{
    public const string Correcto = "100";
    public const string NoExiste = "046";
    public const string NoVisible = "047";

    /// <summary>Federación que en Enfrentamientos ve también los horarios no visibles (regla fija del ASP).</summary>
    public const int FederacionHorariosOcultos = 1;

    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly int[] NivelesPrevia = [21, 31, 201, 301, 401, 501];

    public static CuadroErrorLegacy Error(string estado) => new(estado, []);

    /// <summary>
    /// Estado de las comprobaciones de Cuadro.asp: se evalúan TODAS y gana la ÚLTIMA que falla (credenciales, id, nivel,
    /// género, categoría, fase), así que con credenciales malas y sin fase el estado es 006, no 001.
    /// </summary>
    public static string Comprobar(bool credenciales, string id, string nivel, string genero, string categoria, string fase) =>
        fase.Length == 0 ? "006"
        : categoria.Length == 0 ? "005"
        : genero.Length == 0 ? "004"
        : nivel.Length == 0 ? "003"
        : id.Length == 0 ? "002"
        : !credenciales ? "001"
        : Correcto;

    /// <summary>El cuadro (Cuadro) o el cuadro con ids (Enfrentamientos). Cuadro inexistente → 046; oculto → 047.</summary>
    public async Task<Resultado<object>> CuadroAsync(
        string id, string nivel, string genero, string categoria, string fase, bool enfrentamientos, int federacion, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(id, out var idPrueba) || !CompeticionLegacy.Numero(nivel, out var numNivel))
        {
            return Resultado<object>.Invalido("id", "id y Nivel deben ser números.");
        }

        var clave = new ClaveCuadro(idPrueba, genero, categoria, fase, numNivel);
        if (!await repositorio.ExisteAsync(clave, ct).ConfigureAwait(false))
        {
            return Resultado<object>.Ok(Error(NoExiste));
        }

        var desglose = await repositorio.DesgloseAsync(clave, ct).ConfigureAwait(false);
        if (ColumnaVisible(numNivel, fase) is { } columna && desglose is not null
            && desglose.GetValueOrDefault(columna) is string ver && ver.TrimEnd(' ') == "N")
        {
            return Resultado<object>.Ok(Error(NoVisible));
        }

        int? idCatLiga = (enfrentamientos || categoria[0] is '1' or '2') && CompeticionLegacy.Numero(categoria, out var cat) ? cat : null;
        var datos = await repositorio.DatosAsync(clave, idCatLiga, enfrentamientos && federacion == FederacionHorariosOcultos, ct).ConfigureAwait(false);

        var titulo = Titulo(clave, datos, enfrentamientos);
        var textoCuadros = (desglose?.GetValueOrDefault("TextoCuadros") as string)?.Replace("\"", "", StringComparison.Ordinal);
        var observaciones = string.IsNullOrEmpty(textoCuadros) ? string.Empty
            : enfrentamientos ? textoCuadros
            : Limpia2(DatosTorneoLegacy.Escape(textoCuadros));

        // Variables del ASP que NO se reinician: la ronda (compartida por líneas, horarios y resultados), la letra de
        // previa, la pareja (también la de las cabezas de serie) y la incidencia.
        var estado = new Arrastre();
        var lineas = datos.Lineas.Select(l => Linea(l, clave, datos, estado)).ToList();
        var cabezas = CabezasSerie(datos, estado);
        var clasificacion = clave.EsLiguilla ? Clasificacion(datos) : [];
        var horarios = datos.Horarios.Select(h => Horario(h, clave, estado)).ToList();
        var resultados = datos.Resultados.Select(r => Resultado(r, clave, estado)).ToList();
        var faseTexto = fase.TrimEnd(' ');

        return enfrentamientos
            ? Resultado<object>.Ok(new CuadroLegacy<LineaEnfrentamientoLegacy, HorarioEnfrentamientoLegacy, ResultadoEnfrentamientoLegacy>(
                Correcto, titulo, observaciones, datos.AvanceMaxTitulo ?? 0,
                [.. lineas.Select(l => new LineaEnfrentamientoLegacy(faseTexto, l.NumAvance, l.Avance, l.Linea, l.Cs, l.Previa, l.IdPareja, l.Jug1, l.Jug2, l.Pareja))],
                cabezas, clasificacion,
                [.. horarios.Select(h => new HorarioEnfrentamientoLegacy(faseTexto, h.IdPartido, h.NumAvance, h.Avance, h.Posicion, h.Lugar, h.HorarioFecha, h.Streaming))],
                [.. resultados.Select(r => new ResultadoEnfrentamientoLegacy(faseTexto, r.IdPartido, r.NumAvance, r.Avance, r.Posicion, r.Gana, r.Resultado, r.Incidencia))]))
            : Resultado<object>.Ok(new CuadroLegacy<LineaCuadroLegacy, HorarioCuadroLegacy, ResultadoCuadroLegacy>(
                Correcto, titulo, observaciones, datos.AvanceMaxTitulo ?? 0,
                [.. lineas.Select(l => new LineaCuadroLegacy(faseTexto, l.NumAvance, l.Avance, l.Linea, l.Cs, l.Previa, l.Pareja))],
                cabezas, clasificacion,
                [.. horarios.Select(h => new HorarioCuadroLegacy(faseTexto, h.NumAvance, h.Avance, h.Posicion, h.Lugar, h.HorarioTexto, h.Streaming))],
                [.. resultados.Select(r => new ResultadoCuadroLegacy(faseTexto, r.NumAvance, r.Avance, r.Posicion, r.Gana, r.Resultado, r.Incidencia))]));
    }

    /// <summary>Columna del desglose que oculta el cuadro (si vale «N»), o <c>null</c> si su nivel no se comprueba.</summary>
    public static string? ColumnaVisible(int nivel, string fase)
    {
        var liguilla = fase == "LIGUILLA";   // solo «LIGUILLA» exacto usa las columnas de liguilla
        return nivel switch
        {
            1 => liguilla ? "VerLiguilla" : "VerPrimera",
            2 => liguilla ? "VerLiguilla2" : "VerSegunda",
            3 => liguilla ? "VerLiguilla3" : "VerTercera",
            4 => liguilla ? "VerLiguilla4" : "VerCuarta",
            5 => liguilla ? "VerLiguilla5" : "VerQuinta",
            6 => "VerSexta",
            7 => "VerSeptima",
            8 => "VerOctava",
            9 => "VerNovena",
            10 => "VerDecima",
            21 => "VerPrevia",
            31 => "VerPreprevia",
            _ => null,
        };
    }

    private static string Titulo(ClaveCuadro clave, CuadroDatos datos, bool enfrentamientos)
    {
        // Categoría de liga (por su id) si el torneo es de liga; si no existe (hoy, error 500), la categoría tal cual.
        var deLiga = datos.Liga == "S" && (enfrentamientos || clave.Categoria[0] is '1' or '2');
        var titulo = deLiga && datos.CategoriaLiga is not null ? datos.CategoriaLiga.TrimEnd(' ') : clave.Categoria;
        titulo += clave.Genero switch { "M" => " - MASCULINO", "F" => " - FEMENINO", "X" => " - MIXTO", _ => string.Empty };
        if (datos.TieneNombre)
        {
            return titulo + " - " + datos.Nombre?.TrimEnd(' ');
        }

        return titulo + clave.Nivel switch
        {
            >= 1 and <= 10 => $" - {clave.Nivel}ª Categoría",
            21 => " - CUADRO PREVIA",
            31 => " - CUADRO PRE-PREVIA",
            201 or 301 or 401 or 501 => $" - PREVIA {clave.Nivel / 100}ª Categoría",
            _ => string.Empty,
        };
    }

    /// <summary><c>limpia2()</c> de Cuadro.asp: solo quita «0D0A09» y «0D0A» (la de Datos_Torneo además quita «09» y cambia «22»).</summary>
    public static string Limpia2(string valor) =>
        valor.Replace("0D0A09", "", StringComparison.Ordinal).Replace("0D0A", "", StringComparison.Ordinal);

    private sealed class Arrastre
    {
        public string Avance { get; set; } = string.Empty;
        public string Previa { get; set; } = string.Empty;
        public string Pareja { get; set; } = string.Empty;
        public string Incidencia { get; set; } = string.Empty;
    }

    private sealed record LineaCalculada(int? NumAvance, string Avance, int? Linea, string Cs, string Previa, int IdPareja, int? Jug1, int? Jug2, string Pareja);

    private static LineaCalculada Linea(LineaCuadroFila l, ClaveCuadro clave, CuadroDatos datos, Arrastre estado)
    {
        var pareja = string.Empty;
        var idPareja = 0;
        int? jug1 = 0, jug2 = 0;
        if (l.Pareja is null or 0)
        {
            if (LimpiarAsp.Rtrim(l.Exento) == "E")
            {
                pareja = "BYE";
            }

            if (LimpiarAsp.Rtrim(l.Letra) is { Length: > 0 } letra)
            {
                pareja = "PREVIA " + letra;
            }
        }
        else if (LimpiarAsp.Rtrim(datos.TipoTorneo) == "PAREJAS")
        {
            foreach (var j in datos.Jugadores.Where(j => j.NumPareja == l.Pareja))
            {
                idPareja = j.NumPareja;
                if (j.OrdenPareja == 1)
                {
                    pareja = j.Jugador ?? string.Empty;
                    jug1 = j.IdFicha;
                }
                else
                {
                    pareja += "/" + j.Jugador;
                    jug2 = j.IdFicha;
                }
            }
        }
        else if (datos.Equipos.FirstOrDefault(e => e.NumEquipo == l.Pareja) is { } equipo)   // sin equipo: hoy, error 500
        {
            pareja = equipo.Equipo ?? string.Empty;
            idPareja = equipo.NumEquipo;
        }

        estado.Pareja = pareja;
        estado.Avance = l.Avance switch
        {
            0 => "Campeón", 1 => "Final", 2 => "Semifinales", 3 => "Cuartos", 4 => "Octavos",
            5 => "16s", 6 => "32s", 7 => "64s", 8 => "128s",
            _ => estado.Avance,
        };

        if (clave.EsLiguilla && l.Avance is { } a && Jornada(datos.ParejasDistintas, a) is { } jornada)
        {
            estado.Avance = jornada;
        }

        if (NivelesPrevia.Contains(clave.Nivel))
        {
            estado.Previa = datos.AvanceMinFase == l.Avance
                ? l.Posicion is >= 1 and <= 16 ? ((char)('A' + l.Posicion.Value - 1)).ToString() : estado.Previa
                : string.Empty;
        }
        else
        {
            estado.Previa = string.Empty;
        }

        return new LineaCalculada(l.Avance, estado.Avance, l.Posicion, LimpiarAsp.Rtrim(l.Cds), estado.Previa, idPareja, jug1, jug2, pareja);
    }

    /// <summary>
    /// Jornada de una liguilla según cuántas parejas tiene el grupo y la ronda (avance): con 3 parejas, una por ronda;
    /// con 4 o 5, de dos en dos rondas; con 6, de tres en tres. Fuera de esos casos, <c>null</c> (se queda la anterior).
    /// </summary>
    public static string? Jornada(int parejas, int avance) => parejas switch
    {
        3 => "Jornada " + avance.ToString(Inv),
        4 when avance is >= 1 and <= 12 => "Jornada " + ((avance + 1) / 2).ToString(Inv),
        5 when avance is >= 1 and <= 20 => "Jornada " + ((avance + 1) / 2).ToString(Inv),
        6 when avance is >= 1 and <= 15 => "Jornada " + ((avance + 2) / 3).ToString(Inv),
        _ => null,
    };

    private static List<CabezaSerieLegacy> CabezasSerie(CuadroDatos datos, Arrastre estado)
    {
        var lista = new List<CabezaSerieLegacy>();
        foreach (var cs in datos.CabezasSerie)
        {
            // La pareja arrastra la de la fila anterior (la primera, la de la última línea del cuadro) si no hay jugador 1.
            foreach (var j in datos.JugadoresCabezas.Where(j => string.Equals(j.Cds?.TrimEnd(' '), cs.Cds?.TrimEnd(' '), StringComparison.OrdinalIgnoreCase)))
            {
                estado.Pareja = j.OrdenPareja == 1 ? j.Jugador ?? string.Empty : estado.Pareja + "/" + j.Jugador;
            }

            object? numero = long.TryParse(cs.Cds?.Trim(), NumberStyles.AllowLeadingSign, Inv, out var n) ? n : cs.Cds;
            lista.Add(new CabezaSerieLegacy(numero, estado.Pareja, FormatoVb.SinDecimales(cs.Puntos)));
        }

        return lista;
    }

    private static List<ClasificacionLegacy> Clasificacion(CuadroDatos datos) =>
        [.. datos.Clasificacion.Select(c => new ClasificacionLegacy(
            c.Posicion, c.Pareja ?? string.Empty, FormatoVb.SinDecimales(c.Puntos), FormatoVb.SinDecimales(c.PG), FormatoVb.SinDecimales(c.PP),
            FormatoVb.SinDecimales(c.SetG), FormatoVb.SinDecimales(c.SetP), FormatoVb.SinDecimales(c.SetG - c.SetP),
            FormatoVb.SinDecimales(c.JG), FormatoVb.SinDecimales(c.JP), FormatoVb.SinDecimales(c.JG - c.JP)))];

    private sealed record HorarioCalculado(int IdPartido, int? NumAvance, string Avance, int? Posicion, string Lugar, string HorarioTexto, string HorarioFecha, bool Streaming);

    private static string AvancePartido(int? avance, ClaveCuadro clave, Arrastre estado)
    {
        estado.Avance = avance switch
        {
            1 => "Final", 2 => "Semifinal", 3 => "Cuartos", 4 => "Octavos", 5 => "16s", 6 => "32s", 7 => "64s", 8 => "128s",
            _ => estado.Avance,
        };
        if (clave.EsLiguilla)
        {
            estado.Avance = "Partido " + avance?.ToString(Inv);
        }

        return estado.Avance;
    }

    private static HorarioCalculado Horario(HorarioFila h, ClaveCuadro clave, Arrastre estado)
    {
        var avance = AvancePartido(h.Avance, clave, estado);
        var detalle = string.IsNullOrEmpty(h.Obs) ? null : h.Obs;
        string texto = string.Empty, fecha = string.Empty;   // sin día: hoy, error 500
        if (h.Dia is { } dia)
        {
            var hora = detalle ?? dia.ToString("HH:mm", Es);
            texto = $"{DiaSemana(dia.DayOfWeek)} {dia.Day.ToString(Inv)} {Mes(dia.Month)} - {hora}";
            fecha = $"{dia.ToString("dd/MM/yyyy", Es)} - {hora}";
        }

        return new HorarioCalculado(h.IdPartido ?? 0, h.Avance, avance, h.Posicion, h.Lugar ?? string.Empty, texto, fecha, h.Vs == "S");
    }

    private static string DiaSemana(DayOfWeek dia) => dia switch
    {
        DayOfWeek.Sunday => "Domingo",
        DayOfWeek.Monday => "Lunes",
        DayOfWeek.Tuesday => "Martes",
        DayOfWeek.Wednesday => "Miercoles",   // sin tilde, como el ASP
        DayOfWeek.Thursday => "Jueves",
        DayOfWeek.Friday => "Viernes",
        _ => "Sábado",
    };

    private static string Mes(int mes) => mes switch
    {
        1 => "Enero", 2 => "Febrero", 3 => "Marzo", 4 => "Abril", 5 => "Mayo", 6 => "Junio",
        7 => "Julio", 8 => "Agosto", 9 => "Septiembre", 10 => "Octubre", 11 => "Noviembre", _ => "Diciembre",
    };

    private sealed record ResultadoCalculado(int IdPartido, int? NumAvance, string Avance, int? Posicion, int Gana, string Resultado, string Incidencia);

    private static ResultadoCalculado Resultado(ResultadoFila r, ClaveCuadro clave, Arrastre estado)
    {
        var avance = AvancePartido(r.Avance, clave, estado);
        var gana = r.GanaPareja2 == "S" ? 2 : r.GanaPareja1 == "S" ? 1 : 0;
        if (LimpiarAsp.Rtrim(r.ObsEquipo1) is { Length: > 0 } obs1)
        {
            estado.Incidencia = obs1.Replace("--", "", StringComparison.Ordinal);
        }

        if (LimpiarAsp.Rtrim(r.ObsEquipo2) is { Length: > 0 } obs2)
        {
            estado.Incidencia = obs2.Replace("--", "", StringComparison.Ordinal);
        }

        var resultado = (r.Resultado ?? string.Empty).Replace("y lesión", "", StringComparison.Ordinal).Replace("y abandono", "", StringComparison.Ordinal);
        return new ResultadoCalculado(r.IdPartido ?? 0, r.Avance, avance, r.Posicion, gana, resultado, estado.Incidencia);
    }
}
