using System.Globalization;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Legacy;

namespace FEP.Application.Integraciones;

/// <summary>
/// Fachada Legacy del calendario, las eliminatorias y las actas de las ligas por equipos: Ligas_Calendario,
/// Ligas_DetalleEliminatoria, Ligas_EquiposEliminatoria, Ligas_ActaEliminatoria y Ligas_AccesoActa, con la MISMA
/// respuesta que la API antigua (ver docs/api-antigua/ligas.md). Los parámetros ya llegan limpios (variante A) y
/// comprobados por el controlador. Donde hoy hay un error 500, se responde vacío; un número en texto, 400.
/// </summary>
public sealed class EliminatoriasLigaLegacy(IEliminatoriasLigaRepository repositorio, IReloj reloj)
{
    public const string Calendario = "100";
    public const string Correcto = "OK";
    public const string PendienteDeAsignar = "Pendiente de Asignar";

    private const string UrlPlantilla = "https://www.padelfederacion.es/gESTION/Liga_Acta_Pdf.asp";
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Resultado<T> NoNumero<T>(string campo) => Resultado<T>.Invalido(campo, campo + " debe ser un número.");

    private static int? NumeroONulo(string texto) => CompeticionLegacy.Numero(texto, out var n) ? n : null;

    // ── Ligas_Calendario ──────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// El error que pretendía el ASP (hoy siempre acaba en 500): liga vacía y grupo y jornada tal como llegan (si no son
    /// números, <c>null</c>).
    /// </summary>
    public static CalendarioLigaErrorLegacy CalendarioError(string estado, string grupo, string jornada) =>
        new(estado, string.Empty, NumeroONulo(grupo), NumeroONulo(jornada), []);

    /// <summary>
    /// Calendario de una jornada de un grupo. Sin grupo: el primero de la liga. Sin jornada (o «--»): la primera que
    /// empieza después de ahora, o la 1. <paramref name="jornadaCruda"/> es el parámetro sin limpiar (el ASP lo usaba así).
    /// </summary>
    public async Task<Resultado<CalendarioLigaLegacy>> CalendarioAsync(string liga, string grupo, string jornada, string jornadaCruda, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(liga, out var idPrueba))
        {
            return NoNumero<CalendarioLigaLegacy>("liga");
        }

        int? idGrupo;
        if (grupo.Length == 0)
        {
            idGrupo = await repositorio.GrupoPorDefectoAsync(idPrueba, ct).ConfigureAwait(false);   // null: liga sin grupos (hoy, 500)
        }
        else if (CompeticionLegacy.Numero(grupo, out var g))
        {
            idGrupo = g;
        }
        else
        {
            return NoNumero<CalendarioLigaLegacy>("grupo");
        }

        int numJornada;
        if (jornada.Length == 0 || jornada == "--")
        {
            numJornada = idGrupo is { } ig
                ? await repositorio.JornadaProximaAsync(idPrueba, ig, reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false) ?? 1
                : 1;
        }
        else if (!CompeticionLegacy.Numero(jornadaCruda, out numJornada))
        {
            return NoNumero<CalendarioLigaLegacy>("jornada");
        }

        var f = await repositorio.CalendarioAsync(idPrueba, idGrupo ?? 0, numJornada, ct).ConfigureAwait(false);

        var genero = string.Empty;   // no se reinicia: un género desconocido repite el anterior, como hoy
        var grupos = new List<GrupoLigaLegacy>(f.Grupos.Count);
        foreach (var gr in f.Grupos)
        {
            genero = gr.Genero switch { "M" => "Masculino", "F" => "Femenino", "X" => "Mixto", _ => genero };
            grupos.Add(new GrupoLigaLegacy(null, null, genero, gr.IdCat, LimpiarAsp.Rtrim(gr.Categoria)));
        }

        var fechasJornada = FechasJornada(f.InicioJornada, f.FinJornada);
        var calendario = f.Avances.Select(avance =>
        {
            var equipos = f.Emparejamientos.Where(e => e.Avance == avance).ToList();
            var local = equipos.LastOrDefault(e => e.Posicion == 1);
            var visitante = equipos.LastOrDefault(e => e.Posicion != 1);
            var r = f.Resultados.FirstOrDefault(x => x.Avance == avance);
            var horario = f.Horarios.FirstOrDefault(x => x.Avance == avance);
            return new PartidoCalendarioLegacy(
                avance,
                local?.NumEquipo ?? 0, local is null ? "-" : local.Equipo ?? string.Empty,
                r is null ? "--/--" : Texto(r.PartidosEquipo1) + "/" + Texto(r.PartidosEquipo2),
                visitante?.NumEquipo ?? 0, visitante is null ? "-" : visitante.Equipo ?? string.Empty,
                FechaCalendario(horario, fechasJornada));
        }).ToList();

        return Resultado<CalendarioLigaLegacy>.Ok(new(
            Calendario, LimpiarAsp.Rtrim(f.Torneo), idGrupo, numJornada, grupos,
            [.. f.Jornadas.Select(j => new JornadaLigaLegacy(j))], calendario, Descansa(f.EquiposGrupo)));
    }

    /// <summary>
    /// «Descansa», como hoy: solo con 1, 3 … 19 equipos; y solo mira el ÚLTIMO equipo del grupo (su nombre si no juega
    /// esta jornada; si juega, vacío).
    /// </summary>
    public static string Descansa(IReadOnlyList<EquipoJornadaFila> equipos) =>
        equipos.Count is > 0 and <= 19 && equipos.Count % 2 == 1 && !equipos[^1].Juega ? equipos[^1].Equipo ?? string.Empty : string.Empty;

    /// <summary>Fechas de la jornada: «7 - 9 Nov» (el mismo mes) o «30 Nov - 2 Dic». Sin fila o sin fechas: vacío.</summary>
    public static string FechasJornada(DateTime? inicio, DateTime? fin) =>
        inicio is not { } i || fin is not { } f ? string.Empty
        : i.Month == f.Month ? $"{i.Day} - {f.Day} {FormatoVb.Mes(i.Month)}"
        : $"{i.Day} {FormatoVb.Mes(i.Month)} - {f.Day} {FormatoVb.Mes(f.Month)}";

    /// <summary>
    /// Fecha de una eliminatoria en el calendario: sin horario, las fechas de la jornada (o «Pendiente de Asignar»); sin
    /// día, las dos propuestas («7 Nov 18:30 ó 8 Nov 10:00»); con día, «07/11/2026 - 18:30».
    /// </summary>
    public static string FechaCalendario(HorarioEliminatoriaFila? horario, string fechasJornada)
    {
        if (horario is null)
        {
            return fechasJornada.Length > 0 ? fechasJornada : PendienteDeAsignar;
        }

        if (horario.Dia is { } dia)
        {
            return FormatoVb.FechaCorta(dia) + " - " + dia.ToString("HH:mm", Es);
        }

        // Sin día y sin alguna de las dos propuestas: hoy, 500.
        return horario.Opcion1 is { } o1 && horario.Opcion2 is { } o2
            ? $"{o1.Day} {FormatoVb.Mes(o1.Month)} {o1.ToString("HH:mm", Es)} ó {o2.Day} {FormatoVb.Mes(o2.Month)} {o2.ToString("HH:mm", Es)}"
            : PendienteDeAsignar;
    }

    // ── Ligas_DetalleEliminatoria ─────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Detalle de una eliminatoria con las licencias y el nombre de los jugadores de cada partido (de cualquier liga, como
    /// hoy). Un partido con una licencia sin ficha no sale, como hoy. Grupo inexistente (hoy, 500): grupo vacío.
    /// </summary>
    public async Task<Resultado<DetalleEliminatoriaLegacy>> DetalleAsync(string liga, string jornada, string partido, string grupo, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(liga, out var idPrueba) || !CompeticionLegacy.Numero(jornada, out var numJornada)
            || !CompeticionLegacy.Numero(partido, out var avance) || !CompeticionLegacy.Numero(grupo, out var idGrupo))
        {
            return Resultado<DetalleEliminatoriaLegacy>.Invalido("partido", "liga, jornada, partido y Grupo deben ser números.");
        }

        var f = await repositorio.DetalleEliminatoriaAsync(idPrueba, numJornada, avance, idGrupo, ct).ConfigureAwait(false);
        var local = f.Equipos.LastOrDefault(e => e.Posicion == 1);
        var visitante = f.Equipos.LastOrDefault(e => e.Posicion != 1);
        var partidos = new List<object>();
        for (var n = 1; n <= 6 && (n == 1 || f.PartidosElim > n - 1); n++)
        {
            var p = f.Partidos.LastOrDefault(x => x.Partido == n);
            var (j1, j2, j3, j4) = (Licencia(p?.Lic1Local), Licencia(p?.Lic2Local), Licencia(p?.Lic1Visitante), Licencia(p?.Lic2Visitante));
            var pareja1 = p?.Jugador1Local + " - " + p?.Jugador2Local;
            var pareja2 = p?.Jugador1Visitante + " - " + p?.Jugador2Visitante;
            var resultado = p is null ? "-/-" : ResultadoPartido(p);
            partidos.Add(n == 2
                ? new PartidoDetalle2Legacy(n, j1, j2, j3, j4, pareja1, pareja2, resultado)
                : new PartidoDetalleLegacy(n, j1, j2, pareja1, j3, j4, pareja2, resultado));
        }

        return Resultado<DetalleEliminatoriaLegacy>.Ok(new(
            Correcto,
            new DatosEliminatoriaLegacy(LimpiarAsp.Rtrim(f.Grupo), f.Dia is { } dia ? FechaLarga(dia) + " - " + dia.ToString("HH:mm", Es) : PendienteDeAsignar),
            new ResultadoEliminatoriaLegacy(
                LimpiarAsp.Rtrim(local?.Equipo), LimpiarAsp.Rtrim(visitante?.Equipo),
                f.Resultado is { } r ? Texto(r.PartidosEquipo1) + " / " + Texto(r.PartidosEquipo2) : "-- / --"),
            partidos));
    }

    /// <summary>«6-4/6-3», con el tercer set solo si alguno de sus dos valores no es 0.</summary>
    public static string ResultadoPartido(PartidoEliminatoriaFila p)
    {
        var texto = $"{Texto(p.Set1Local)}-{Texto(p.Set1Visitante)}/{Texto(p.Set2Local)}-{Texto(p.Set2Visitante)}";
        return p.Set3Local is { } and not 0 || p.Set3Visitante is { } and not 0
            ? texto + $"/{Texto(p.Set3Local)}-{Texto(p.Set3Visitante)}"
            : texto;
    }

    /// <summary>Fecha larga regional (VBScript <c>FormatDateTime(x, 1)</c> en español): «domingo, 9 de febrero de 2020».</summary>
    public static string FechaLarga(DateTime fecha) => fecha.ToString("dddd, d 'de' MMMM 'de' yyyy", Es);

    // ── Ligas_EquiposEliminatoria ─────────────────────────────────────────────────────────────────────

    /// <summary>Los dos equipos de una eliminatoria (nombres sin recortar, como hoy). Sin equipo (hoy, JSON roto): número <c>null</c>.</summary>
    public async Task<Resultado<EquiposEliminatoriaLegacy>> EquiposAsync(string liga, string jornada, string partido, string grupo, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(liga, out var idPrueba) || !CompeticionLegacy.Numero(jornada, out var numJornada)
            || !CompeticionLegacy.Numero(partido, out var avance))
        {
            return Resultado<EquiposEliminatoriaLegacy>.Invalido("partido", "liga, jornada y partido deben ser números.");
        }

        var equipos = await repositorio.EquiposEliminatoriaAsync(idPrueba, numJornada, avance, grupo, ct).ConfigureAwait(false);
        var local = equipos.LastOrDefault(e => e.Posicion == 1);
        var visitante = equipos.LastOrDefault(e => e.Posicion != 1);
        return Resultado<EquiposEliminatoriaLegacy>.Ok(new(
            Correcto,
            new EquipoLocalLegacy(local?.NumEquipo, local?.Equipo ?? string.Empty),
            new EquipoVisitanteLegacy(visitante?.NumEquipo, visitante?.Equipo ?? string.Empty)));
    }

    // ── Ligas_AccesoActa ──────────────────────────────────────────────────────────────────────────────

    /// <summary>Respuesta de <c>Ligas_AccesoActa</c> con un error: sin equipos (hoy, JSON roto).</summary>
    public static AccesoActaLegacy AccesoActaError(string estado) => new(estado, string.Empty, null, string.Empty, null, string.Empty);

    /// <summary>Los dos equipos de una eliminatoria (pese al nombre, no comprueba ningún acceso, como hoy).</summary>
    public async Task<Resultado<AccesoActaLegacy>> AccesoActaAsync(string liga, string jornada, string partido, string grupo, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(liga, out var idPrueba) || !CompeticionLegacy.Numero(jornada, out var numJornada)
            || !CompeticionLegacy.Numero(partido, out var avance))
        {
            return Resultado<AccesoActaLegacy>.Invalido("Partido", "Liga, Jornada y Partido deben ser números.");
        }

        var equipos = await repositorio.EquiposEliminatoriaAsync(idPrueba, numJornada, avance, grupo, ct).ConfigureAwait(false);
        var local = equipos.LastOrDefault(e => e.Posicion == 1);
        var visitante = equipos.LastOrDefault(e => e.Posicion != 1);
        var nombreLocal = local?.Equipo ?? string.Empty;
        var nombreVisitante = visitante?.Equipo ?? string.Empty;
        return Resultado<AccesoActaLegacy>.Ok(new(
            Correcto, nombreLocal + " vs" + nombreVisitante, local?.NumEquipo, nombreLocal, visitante?.NumEquipo, nombreVisitante));
    }

    // ── Ligas_ActaEliminatoria ────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Acta de una eliminatoria (de cualquier liga y para cualquier equipo, como hoy) con las licencias de los jugadores.
    /// <paramref name="idEquipo"/> solo decide qué equipo sale como «el contrario» en un acta pendiente. Eliminatoria,
    /// liga o grupo inexistentes (hoy, 500): datos vacíos.
    /// </summary>
    public async Task<Resultado<ActaEliminatoriaLegacy>> ActaAsync(
        string liga, string idEquipo, string grupo, string jornada, string partido, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(liga, out var idPrueba) || !CompeticionLegacy.Numero(idEquipo, out var equipo)
            || !CompeticionLegacy.Numero(grupo, out var idGrupo) || !CompeticionLegacy.Numero(jornada, out var numJornada)
            || !CompeticionLegacy.Numero(partido, out var avance))
        {
            return Resultado<ActaEliminatoriaLegacy>.Invalido("Partido", "liga, IdEquipo, Grupo, Jornada y Partido deben ser números.");
        }

        var f = await repositorio.ActaAsync(idPrueba, avance, idGrupo, ct).ConfigureAwait(false);
        var contrario = (equipo == f.NumLocal ? f.EquipoVisitante : f.EquipoLocal) ?? string.Empty;
        var r = f.Resultado;
        var ganaLocal = r is not null && r.GanaPareja1 == "S";

        var partidos = new List<PartidoActaLegacy>();
        for (var n = 1; n <= 6 && (n == 1 || f.PartidosElim > n - 1); n++)
        {
            var p = f.Partidos.LastOrDefault(x => x.Partido == n);
            var gana = p is null ? 0 : p.GanaPareja1 == 1 ? 1 : 2;
            var jug1Visitante = p is null ? "-" : Licencia(p.Lic1Visitante);
            partidos.Add(new PartidoActaLegacy(
                n,
                p is null ? "-" : Licencia(p.Lic1Local), p is null ? "-" : Licencia(p.Lic2Local),
                p is null ? 0 : p.Set1Local, p is null ? 0 : p.Set2Local, p is null ? 0 : p.Set3Local,
                LimpiarAsp.Rtrim(p?.ObsLocal), gana == 1 ? "S" : "-",
                n == 1 ? jug1Visitante : null, n == 1 ? null : jug1Visitante,
                p is null ? "-" : Licencia(p.Lic2Visitante),
                p is null ? 0 : p.Set1Visitante, p is null ? 0 : p.Set2Visitante, p is null ? 0 : p.Set3Visitante,
                LimpiarAsp.Rtrim(p?.ObsVisitante), gana == 2 ? "S" : "-"));
        }

        return Resultado<ActaEliminatoriaLegacy>.Ok(new(
            Correcto,
            LimpiarAsp.Rtrim(f.Torneo),
            LimpiarAsp.Rtrim(f.Grupo),
            numJornada,
            (f.EquipoLocal ?? string.Empty) + " vs " + (f.EquipoVisitante ?? string.Empty),
            f.PartidosElim,
            $"{UrlPlantilla}?Liga={liga}&Grupo={grupo}&NumLocal={f.NumLocal?.ToString(Inv)}&NumVisitante={f.NumVisitante?.ToString(Inv)}&Partido={partido}&Jornada={jornada}",
            EstadoActa(r, contrario),
            new EliminatoriaActaLegacy(
                LimpiarAsp.Rtrim(f.EquipoLocal), r is null ? "--" : Texto(r.PartidosEquipo1), "N", r is not null && ganaLocal ? "S" : "N",
                LimpiarAsp.Rtrim(f.EquipoVisitante), r is null ? "--" : Texto(r.PartidosEquipo2), "N", r is not null && !ganaLocal ? "S" : "N"),
            partidos));
    }

    /// <summary>
    /// Estado del acta, como hoy (con el doble espacio y las entidades HTML): confirmada (por el sistema si la confirmó el
    /// usuario 48), denegada o pendiente del equipo contrario. Confirmada o denegada sin fecha (hoy, 500): vacío.
    /// </summary>
    public static string EstadoActa(ResultadoEliminatoriaFila? resultado, string equipoContrario)
    {
        var estado = LimpiarAsp.Rtrim(resultado?.VerificadoEstado);
        var fecha = resultado?.VerificadoFecha is { } v ? FechaLarga(v) + " a las " + v.ToString("HH:mm", Es) : null;
        return estado switch
        {
            "A" when fecha is not null && resultado!.VerificadoQuien == 48 => "El acta ha sido confirmada por el sistema el " + fecha,
            "A" when fecha is not null => "El acta ha sido confirmada el " + fecha,
            "D" when fecha is not null => "El acta ha sido  denegada el " + fecha
                + ". La Federaci&oacute;n se pondr&aacute; en contacto con vosotros para aclarar el acta.",
            "P" => "El equipo " + equipoContrario + " a&uacute;n no ha confirmado el acta",
            _ => string.Empty,
        };
    }

    private static string Texto(int? valor) => valor?.ToString(Inv) ?? string.Empty;

    private static string Licencia(int? licencia) => licencia?.ToString(Inv) ?? string.Empty;
}
