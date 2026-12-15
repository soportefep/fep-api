using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Equipo inscrito con lo necesario para sus alineaciones (el código nunca sale de la API).</summary>
/// <param name="Codigo">Código del equipo (<c>SFEP_Inscripciones_Equipos.Aleatorio</c>).</param>
/// <param name="Anio">Año del torneo (<c>[Año]</c>), para las edades.</param>
public sealed record EquipoAlineacionFila(
    int Id, int IdTorneo, string? Torneo, string? Codigo, string? NombreEquipo, string? Capitan, int? Anio,
    IReadOnlyList<JugadorAlineacionFila> Jugadores);

/// <summary>Pareja ya guardada de un equipo en un partido de una eliminatoria.</summary>
public sealed record ParejaGuardadaFila(
    string? Genero, string? Categoria, string? Cuadro, int? Nivel, int? Avance, int? Posicion, int? Partido, int? Licencia1, int? Licencia2);

/// <summary>Alineación comprobada que se guarda.</summary>
/// <param name="Posicion">Partido del cuadro (líneas 2p-1 y 2p).</param>
/// <param name="Lado">1 si el equipo es el de arriba del cruce; 2 si es el de abajo.</param>
/// <param name="Rival">Número del equipo rival, si se conoce.</param>
public sealed record GuardadoAlineacion(
    int IdEquipo, int IdTorneo, string Genero, string Categoria, string Cuadro, int Nivel, int Avance, int Posicion, int Lado, int? Rival,
    DateTime Ahora, IReadOnlyList<(JugadorAlineacionFila Jugador1, JugadorAlineacionFila Jugador2)> Parejas);

/// <summary>Datos de las alineaciones de un equipo.</summary>
public interface IAlineacionesEquiposRepository
{
    /// <summary>El equipo inscrito (no eliminado) de un torneo no borrado; <c>null</c> si no existe.</summary>
    Task<EquipoAlineacionFila?> EquipoAsync(int id, CancellationToken ct);

    /// <summary>Las parejas que ya tiene puestas el equipo (solo las suyas, nunca las del rival).</summary>
    Task<IReadOnlyList<ParejaGuardadaFila>> GuardadasAsync(int idEquipo, int idTorneo, CancellationToken ct);

    /// <summary>Guarda las parejas en su lado de cada partido, sin tocar el del rival ni los resultados, y el histórico.</summary>
    Task GuardarAsync(GuardadoAlineacion alineacion, CancellationToken ct);
}

/// <summary>
/// Códigos equivocados al poner alineaciones. Cuenta aparte de modificar o eliminar el equipo y con más margen: si bastaran
/// cinco fallos, un rival podría dejar al capitán/a sin poner la alineación justo antes del partido.
/// </summary>
public sealed class IntentosCodigoAlineacion(IReloj reloj)
{
    /// <summary>Fallos permitidos por equipo en la ventana.</summary>
    public const int Maximo = 30;

    public IntentosClave Intentos { get; } = new(reloj, Maximo);
}

/// <summary>
/// Alineaciones de las eliminatorias por equipos: el capitán/a las pone con el código de su equipo hasta 30 minutos antes de
/// cada partido. Sustituye a EquiposAlineaciones.asp, Equipos-Alineaciones-*.asp y Equipos-Alineaciones_Intro.asp. El ASP
/// solo escondía el botón al pasar la hora; aquí el plazo y las normas se comprueban al guardar.
/// </summary>
public sealed class AlineacionesEquipo(
    IAlineacionesEquiposRepository repositorio, ITorneoCompeticionRepository torneos, IntentosCodigoAlineacion intentos, IReloj reloj)
{
    public const string Abierta = "abierta", Cerrada = "cerrada", SinHorario = "sin-horario", Jugada = "jugada", NoDisponible = "no-disponible";

    private static readonly StringComparer Igual = StringComparer.OrdinalIgnoreCase;

    private sealed record Eliminatoria(
        string Clave, string Genero, string Categoria, string Cuadro, int Nivel, int Avance, int Posicion, int Lado, int? Rival, string? NombreRival,
        string Titulo, string Ronda, HorarioTorneoFila? Horario, string Estado, IReadOnlyList<int?> Topes);

    /// <summary>Las eliminatorias del equipo con su alineación, con el código del equipo.</summary>
    public async Task<RespuestaAccesoEquipo<AlineacionesEquipoDto>> ConsultarAsync(int id, string? codigo, CancellationToken ct)
    {
        var (e, fallo) = await AccesoAsync<AlineacionesEquipoDto>(id, codigo, ct).ConfigureAwait(false);
        if (e is null)
        {
            return fallo!;
        }

        var datos = await CuadrosAsync(e, ct).ConfigureAwait(false);
        var guardadas = (await repositorio.GuardadasAsync(e.Id, e.IdTorneo, ct).ConfigureAwait(false))
            .Where(g => g.Partido is > 0)
            .GroupBy(g => Clave(g.Genero, g.Categoria, g.Cuadro, g.Nivel, g.Avance, g.Posicion))
            .ToDictionary(g => g.Key, g => g.GroupBy(x => x.Partido!.Value).ToDictionary(x => x.Key, x => x.Last()), Igual);
        var modalidad = datos?.Torneo.ModalidadTorneo;
        var veteranos = ReglasAlineacion.EsVeteranos(modalidad);
        var anio = Anio(e);
        var eliminatorias = Eliminatorias(e, datos)
            .OrderBy(x => x.Horario?.Dia is null).ThenBy(x => x.Horario?.Dia).ThenByDescending(x => x.Avance)
            .Select(x => new EliminatoriaEquipoDto(
                x.Clave, x.Titulo, x.Ronda, x.NombreRival, x.Horario?.Dia is { } dia ? HoraMadrid.ConDesfase(dia) : null,
                Texto.Limpio(x.Horario?.Lugar), Texto.Limpio(x.Horario?.Pista),
                x.Horario?.Dia is { } d ? HoraMadrid.ConDesfase(ReglasAlineacion.Tope(d)) : null, x.Estado,
                [.. x.Topes.Select((tope, i) =>
                {
                    var g = guardadas.GetValueOrDefault(x.Clave)?.GetValueOrDefault(i + 1);
                    return new ParejaAlineacionDto(i + 1, g?.Licencia1 is > 0 ? g.Licencia1 : null, g?.Licencia2 is > 0 ? g.Licencia2 : null,
                        ReglasAlineacion.Requisito(modalidad, x.Topes.Count, tope));
                })]))
            .ToList();
        return new(EstadoAccesoEquipo.Correcto, new AlineacionesEquipoDto(
            e.Id, e.IdTorneo, Texto.Requerido(e.Torneo), Nombre(e, datos), Texto.Limpio(e.Capitan), ReglasAlineacion.MinutosAntes,
            [.. e.Jugadores.Select(j => new JugadorAlineacionDto(
                j.Licencia, Texto.Requerido(j.Nombre), Texto.Limpio(j.Categoria), j.Puntos ?? 0,
                veteranos && j.AnioNacimiento is { } nac ? anio - nac : null, j.Firmado))],
            eliminatorias));
    }

    /// <summary>Comprueba la alineación de una eliminatoria y, si vale (y no es solo comprobar), la guarda.</summary>
    public async Task<RespuestaAccesoEquipo<ResultadoAlineacionDto>> GuardarAsync(int id, GuardarAlineacionDto? peticion, CancellationToken ct)
    {
        var (e, fallo) = await AccesoAsync<ResultadoAlineacionDto>(id, peticion?.Codigo, ct).ConfigureAwait(false);
        if (e is null)
        {
            return fallo!;
        }

        var datos = await CuadrosAsync(e, ct).ConfigureAwait(false);
        if (Eliminatorias(e, datos).FirstOrDefault(x => Igual.Equals(x.Clave, peticion!.Clave?.Trim())) is not { } x)
        {
            return new(EstadoAccesoEquipo.DatosIncorrectos, Mensaje: "Ese partido no es de este equipo. Vuelve a cargar la lista de partidos.");
        }

        if (x.Estado != Abierta)
        {
            return new(EstadoAccesoEquipo.Cerrada, Motivo: x.Estado, Mensaje: x.Estado switch
            {
                Cerrada => $"La alineación se cierra {ReglasAlineacion.MinutosAntes} minutos antes del partido y ya ha pasado la hora. Habla con el juez árbitro.",
                SinHorario => "Este partido todavía no tiene horario publicado. Podrás poner la alineación cuando lo tenga.",
                Jugada => "Este partido ya tiene resultado: la alineación no se puede cambiar.",
                _ => "La alineación de este partido no se puede poner desde la web. Ponte en contacto con la federación.",
            });
        }

        var parejas = (peticion!.Parejas ?? []).Select(p => (p?.Licencia1, p?.Licencia2)).ToList();
        var (errores, avisos) = ReglasAlineacion.Comprobar(datos!.Torneo.ModalidadTorneo, Anio(e), x.Topes, e.Jugadores, parejas);
        if (errores.Count > 0 || peticion.SoloComprobar)
        {
            return new(EstadoAccesoEquipo.Correcto, new ResultadoAlineacionDto(false, errores.Count == 0, errores, avisos));
        }

        var porLicencia = e.Jugadores.GroupBy(j => j.Licencia).ToDictionary(g => g.Key, g => g.First());
        await repositorio.GuardarAsync(new GuardadoAlineacion(
            e.Id, e.IdTorneo, x.Genero, x.Categoria, x.Cuadro, x.Nivel, x.Avance, x.Posicion, x.Lado, x.Rival, reloj.AhoraMadrid.DateTime,
            [.. parejas.Select(p => (porLicencia[p.Item1!.Value], porLicencia[p.Item2!.Value]))]), ct).ConfigureAwait(false);
        return new(EstadoAccesoEquipo.Correcto, new ResultadoAlineacionDto(true, true, errores, avisos));
    }

    /// <summary>
    /// En qué lado de una fila ya guardada va el equipo. Suele ser el del cuadro, pero hay filas puestas al revés desde la
    /// gestión: si la fila ya dice dónde está el equipo o su rival, manda la fila, para no pisar nunca la pareja del otro.
    /// </summary>
    public static int LadoEnFila(int idEquipo, int? rival, int lado, int? equipo1, int? equipo2) =>
        equipo1 == idEquipo ? 1
        : equipo2 == idEquipo ? 2
        : rival is > 0 && equipo1 == rival ? 2
        : rival is > 0 && equipo2 == rival ? 1
        : lado;

    private async Task<CuadrosTorneoDatos?> CuadrosAsync(EquipoAlineacionFila e, CancellationToken ct) =>
        await torneos.CuadrosAsync(e.IdTorneo, ct).ConfigureAwait(false) is { } d
        && Texto.Limpio(d.Torneo.Visible) == "S" && Texto.Limpio(d.Torneo.VerCuadros) != "N" ? d : null;

    /// <summary>Los cruces del equipo en los cuadros publicados (con las mismas reglas de visibilidad que la web).</summary>
    private List<Eliminatoria> Eliminatorias(EquipoAlineacionFila e, CuadrosTorneoDatos? datos)
    {
        List<Eliminatoria> lista = [];
        if (datos is null)
        {
            return lista;
        }

        var ahora = reloj.AhoraMadrid.DateTime;
        foreach (var l in datos.Lineas.Where(l => l.Pareja == e.Id && l.Avance is >= 1 && l.Posicion is >= 1))
        {
            var (genero, categoria, cuadro, nivel) = (Texto.Requerido(l.Genero), Texto.Requerido(l.Categoria), Texto.Requerido(l.Cuadro), l.Nivel ?? 0);
            var desglose = datos.Desgloses.FirstOrDefault(d => Igual.Equals(d.Texto("Genero"), genero) && Igual.Equals(d.Texto("Tipo"), categoria));
            if (!ConsultarCompeticionTorneo.Visible(desglose, cuadro, nivel, equipos: true))
            {
                continue;
            }

            var avance = l.Avance!.Value;
            var lado = l.Posicion!.Value % 2 == 1 ? 1 : 2;
            var posicion = (l.Posicion.Value + 1) / 2;
            var claveCuadro = ConsultarCompeticionTorneo.Clave(l.Genero, l.Categoria, l.Cuadro, l.Nivel);
            bool MismoCuadro(string? g, string? c, string? q, int? n) => ConsultarCompeticionTorneo.Clave(g, c, q, n) == claveCuadro;
            var delCuadro = datos.Lineas.Where(o => MismoCuadro(o.Genero, o.Categoria, o.Cuadro, o.Nivel)).ToList();
            var otra = delCuadro.FirstOrDefault(o => o.Avance == avance && o.Posicion == (lado == 1 ? l.Posicion + 1 : l.Posicion - 1));
            if (otra is not null && otra.Pareja is not > 0 && Texto.Limpio(otra.Exento) == "E" && Texto.Limpio(otra.Letra) is null)
            {
                continue;   // exento: no hay partido
            }

            var clave = Clave(genero, categoria, cuadro, l.Nivel, avance, posicion);
            if (lista.Any(x => Igual.Equals(x.Clave, clave)))
            {
                continue;
            }

            var rival = otra?.Pareja is > 0 ? otra.Pareja : null;
            var horario = datos.Horarios.FirstOrDefault(h => MismoCuadro(h.Genero, h.Categoria, h.Cuadro, h.Nivel) && h.Avance == avance && h.Posicion == posicion);
            var resultado = datos.Resultados.FirstOrDefault(r => MismoCuadro(r.Genero, r.Categoria, r.Cuadro, r.Nivel) && r.Avance == avance && r.Posicion == posicion);
            var partidos = (datos.PartidosEquipos ?? []).Where(p => MismoCuadro(p.Genero, p.Categoria, p.Cuadro, p.Nivel) && p.Avance == avance && p.Posicion == posicion);
            var numero = desglose?.Entero("NumPartidos") is >= 1 and <= ReglasAlineacion.MaximoPartidos and var n ? n : 0;
            var estado = ConsultarCompeticionTorneo.Jugada(resultado, partidos) ? Jugada
                : numero == 0 ? NoDisponible
                : horario?.Dia is not { } dia ? SinHorario
                : ReglasAlineacion.Cerrada(dia, ahora) ? Cerrada
                : Abierta;
            lista.Add(new Eliminatoria(
                clave, genero, categoria, cuadro, nivel, avance, posicion, lado, rival, rival is { } otro ? NombreDe(otro, datos) : null,
                ConsultarCompeticionTorneo.Titulo(datos, desglose, new(l.Genero, l.Categoria, l.Cuadro, l.Nivel), categoria, genero, cuadro, nivel),
                ConsultarCompeticionTorneo.EsGrupo(cuadro)
                    ? ConsultarCompeticionTorneo.NombreJornada(avance, delCuadro.Select(o => o.Pareja ?? 0).Distinct().Count())
                    : ConsultarCompeticionTorneo.NombreRonda(avance),
                horario, estado,
                [.. Enumerable.Range(1, numero).Select(i => desglose!.Entero("TopeEdadElim" + i.ToString(CultureInfo.InvariantCulture)))]));
        }

        return lista;
    }

    private static string Clave(string? genero, string? categoria, string? cuadro, int? nivel, int? avance, int? posicion) =>
        string.Create(CultureInfo.InvariantCulture, $"{ConsultarCompeticionTorneo.Clave(genero, categoria, cuadro, nivel ?? 0)}|{avance}|{posicion}");

    private static string? NombreDe(int equipo, CuadrosTorneoDatos? datos) =>
        datos?.Equipos.Where(q => q.NumEquipo == equipo).Select(q => Texto.Limpio(q.Equipo)).FirstOrDefault(q => q is not null);

    private static string Nombre(EquipoAlineacionFila e, CuadrosTorneoDatos? datos) =>
        Texto.Limpio(e.NombreEquipo) ?? NombreDe(e.Id, datos) ?? "Equipo " + e.Id.ToString(CultureInfo.InvariantCulture);

    private int Anio(EquipoAlineacionFila e) => e.Anio is > 1900 ? e.Anio.Value : reloj.HoyMadrid.Year;

    private async Task<(EquipoAlineacionFila? Equipo, RespuestaAccesoEquipo<T>? Fallo)> AccesoAsync<T>(int id, string? codigo, CancellationToken ct)
        where T : class
    {
        var e = id > 0 ? await repositorio.EquipoAsync(id, ct).ConfigureAwait(false) : null;
        if (e is null)
        {
            return (null, new(EstadoAccesoEquipo.NoExiste, Mensaje: "No hay ningún equipo inscrito con ese número."));
        }

        var c = codigo?.Trim();
        if (string.IsNullOrEmpty(c) || c.Length > EliminacionEquipo.MaximoCodigo)
        {
            return (null, new(EstadoAccesoEquipo.DatosIncorrectos,
                Mensaje: "Escribe el código del equipo que mandamos por email al responsable del club y al capitán/a."));
        }

        if (intentos.Intentos.Bloqueada(id))
        {
            return (null, new(EstadoAccesoEquipo.Bloqueado,
                Mensaje: $"Demasiados intentos con un código equivocado. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos."));
        }

        if (string.IsNullOrWhiteSpace(e.Codigo) || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(c.ToUpperInvariant()), Encoding.UTF8.GetBytes(e.Codigo.Trim().ToUpperInvariant())))
        {
            intentos.Intentos.Fallo(id);
            return (null, new(EstadoAccesoEquipo.CodigoIncorrecto, Mensaje: "El código no es el de este equipo."));
        }

        intentos.Intentos.Acierto(id);
        return (e, null);
    }
}
