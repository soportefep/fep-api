using System.Globalization;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Torneo con su plazo para elegir quién puntúa (<c>FechaFijarPuntua</c>, hora de Madrid).</summary>
public sealed record PlazoPuntuaFila(int IdTorneo, DateTime? FechaLimite);

/// <summary>Equipo inscrito con lo necesario para elegir quién puntúa (el código nunca sale de la API).</summary>
/// <param name="Codigo">Código del equipo (<c>SFEP_Inscripciones_Equipos.Aleatorio</c>).</param>
/// <param name="FechaLimite">Plazo del torneo (<c>FechaFijarPuntua</c>), hora de Madrid.</param>
/// <param name="Puntuan">Cuántos puntúan según el desglose del género del equipo (<c>NumJugadoresPuntuan</c>); 0 o nulo si no lo dice.</param>
public sealed record EquipoPuntuaFila(
    int Id, int IdTorneo, string? Torneo, string? Codigo, string? NombreEquipo, string? ClaseEquipos, string? Club, string? Federacion,
    int? NumEquipo, DateTime? FechaLimite, int? Puntuan, IReadOnlyList<JugadorPuntuaFila> Jugadores);

/// <summary>Jugador/a del equipo (no borrado) con <c>Puntua</c> y <c>PuntuaVariable</c> tal como están.</summary>
public sealed record JugadorPuntuaFila(int Licencia, string? Nombre, decimal? Puntos, string? Puntua, string? Variable);

/// <summary>Datos para elegir quién puntúa en un equipo.</summary>
public interface IPuntuaEquiposRepository
{
    /// <summary>El plazo de un torneo visible y no borrado; <c>null</c> si no existe.</summary>
    Task<PlazoPuntuaFila?> PlazoAsync(int idTorneo, CancellationToken ct);

    /// <summary>El equipo inscrito (no eliminado) de un torneo no borrado, con sus jugadores/as; <c>null</c> si no existe.</summary>
    Task<EquipoPuntuaFila?> EquipoAsync(int id, CancellationToken ct);

    /// <summary>
    /// De los jugadores/as que se pueden cambiar (<c>PuntuaVariable = 'S'</c>), pone <c>Puntua = 'S'</c> a esas licencias y
    /// <c>'N'</c> al resto; los fijos no se tocan.
    /// </summary>
    Task GuardarAsync(int idEquipo, IReadOnlyCollection<int> licencias, CancellationToken ct);
}

/// <summary>
/// Elegir qué jugadores/as puntúan en un equipo, con su código, hasta la fecha límite del torneo. Sustituye a
/// Camp_Equipos_Puntua.asp y Camp_Equipos_Puntua_Ok.asp. Como allí, solo se cambian los que tienen <c>PuntuaVariable = 'S'</c>
/// y los demás quedan como estén. Diferencias: la fecha límite y cuántos tienen que puntuar se comprueban al guardar (el ASP
/// guardaba aunque hubiera pasado el plazo y solo el navegador exigía 10); cuántos salen del desglose del torneo
/// (<c>NumJugadoresPuntuan</c>) y, si no lo dice, son los que ya puntúan; y no salen los jugadores/as borrados del equipo.
/// Los puntos del equipo no se recalculan, igual que en el ASP.
/// </summary>
public sealed class PuntuaEquipo(IPuntuaEquiposRepository repositorio, IntentosCodigoEquipo intentos, IReloj reloj)
{
    public const string PlazoCerrado = "plazo-cerrado", SinPlazo = "sin-plazo", Fijados = "fijados";

    /// <summary>El plazo de un torneo; <c>null</c> si no existe o no es visible.</summary>
    public async Task<PlazoPuntuaDto?> PlazoAsync(int idTorneo, CancellationToken ct)
    {
        if (idTorneo < 1 || await repositorio.PlazoAsync(idTorneo, ct).ConfigureAwait(false) is not { } p)
        {
            return null;
        }

        return new(p.IdTorneo, p.FechaLimite is { } f ? HoraMadrid.ConDesfase(f) : null, Abierto(p.FechaLimite));
    }

    /// <summary>Los jugadores/as del equipo y quiénes puntúan, con el código del equipo (también con el plazo cerrado, para verlo).</summary>
    public async Task<RespuestaAccesoEquipo<PuntuaEquipoDto>> ConsultarAsync(int id, string? codigo, CancellationToken ct)
    {
        var (e, fallo) = await AccesoAsync<PuntuaEquipoDto>(id, codigo, ct).ConfigureAwait(false);
        return e is null ? fallo! : new(EstadoAccesoEquipo.Correcto, Dto(e));
    }

    /// <summary>Guarda quién puntúa si sigue abierto el plazo y salen las cuentas.</summary>
    public async Task<RespuestaAccesoEquipo<PuntuaEquipoDto>> GuardarAsync(int id, GuardarPuntuaDto? peticion, CancellationToken ct)
    {
        var (e, fallo) = await AccesoAsync<PuntuaEquipoDto>(id, peticion?.Codigo, ct).ConfigureAwait(false);
        if (e is null)
        {
            return fallo!;
        }

        if (e.FechaLimite is null)
        {
            return new(EstadoAccesoEquipo.Cerrada, Motivo: SinPlazo,
                Mensaje: "En este torneo no se elige quién puntúa: no tiene fecha límite para hacerlo.");
        }

        if (!Abierto(e.FechaLimite))
        {
            return new(EstadoAccesoEquipo.Cerrada, Motivo: PlazoCerrado,
                Mensaje: string.Create(CultureInfo.InvariantCulture, $"El plazo para cambiar quién puntúa terminó el {e.FechaLimite.Value:dd/MM/yyyy} a las {e.FechaLimite.Value:HH:mm}."));
        }

        var variables = e.Jugadores.Where(Variable).Select(j => j.Licencia).ToHashSet();
        if (variables.Count == 0)
        {
            return new(EstadoAccesoEquipo.Cerrada, Motivo: Fijados,
                Mensaje: "Por la configuración de tu equipo ya están fijados todos los jugadores/as que puntúan y no se puede cambiar.");
        }

        var marcadas = (peticion!.Licencias ?? []).Distinct().ToList();
        if (marcadas.Any(l => !variables.Contains(l)))
        {
            return new(EstadoAccesoEquipo.DatosIncorrectos,
                Mensaje: "Algún jugador/a marcado no es del equipo o no se puede cambiar. Vuelve a cargar la lista.");
        }

        var requeridos = Requeridos(e);
        var total = e.Jugadores.Count(j => !Variable(j) && Puntua(j)) + marcadas.Count;
        if (total != requeridos)
        {
            return new(EstadoAccesoEquipo.DatosIncorrectos,
                Mensaje: string.Create(CultureInfo.InvariantCulture, $"Tienen que puntuar {requeridos} jugadores/as en el equipo y has dejado {total}."));
        }

        await repositorio.GuardarAsync(e.Id, marcadas, ct).ConfigureAwait(false);
        var marcados = marcadas.ToHashSet();
        var guardado = e with
        {
            Jugadores = [.. e.Jugadores.Select(j => Variable(j) ? j with { Puntua = marcados.Contains(j.Licencia) ? "S" : "N" } : j)],
        };
        return new(EstadoAccesoEquipo.Correcto, Dto(guardado));
    }

    private bool Abierto(DateTime? limite) => limite is { } f && reloj.AhoraMadrid.DateTime < f;

    private PuntuaEquipoDto Dto(EquipoPuntuaFila e) => new(
        e.Id, e.IdTorneo, Texto.Requerido(e.Torneo),
        EliminacionEquipo.NombreEquipo(e.Id, e.NombreEquipo, e.ClaseEquipos, e.Club, e.Federacion, e.NumEquipo),
        e.FechaLimite is { } f ? HoraMadrid.ConDesfase(f) : null, Abierto(e.FechaLimite), e.Jugadores.Any(Variable), Requeridos(e),
        [.. e.Jugadores
            .OrderByDescending(j => j.Puntos ?? 0).ThenBy(j => j.Nombre, StringComparer.CurrentCulture)
            .Select(j => new JugadorPuntuaDto(j.Licencia, Texto.Requerido(j.Nombre), j.Puntos ?? 0, Puntua(j), Variable(j)))]);

    /// <summary>Los del desglose (como mucho, los que tiene el equipo); si el desglose no lo dice, los que ya puntúan.</summary>
    private static int Requeridos(EquipoPuntuaFila e) =>
        e.Puntuan is > 0 and var n ? Math.Min(n, e.Jugadores.Count) : e.Jugadores.Count(Puntua);

    private static bool Puntua(JugadorPuntuaFila j) => string.Equals(Texto.Limpio(j.Puntua), "S", StringComparison.OrdinalIgnoreCase);

    private static bool Variable(JugadorPuntuaFila j) => string.Equals(Texto.Limpio(j.Variable), "S", StringComparison.OrdinalIgnoreCase);

    private async Task<(EquipoPuntuaFila? Equipo, RespuestaAccesoEquipo<T>? Fallo)> AccesoAsync<T>(int id, string? codigo, CancellationToken ct)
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
            return (null, new(EstadoAccesoEquipo.DatosIncorrectos, Mensaje: "Escribe el código del equipo."));
        }

        if (intentos.Intentos.Bloqueada(id))
        {
            return (null, new(EstadoAccesoEquipo.Bloqueado,
                Mensaje: $"Demasiados intentos con un código equivocado. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos."));
        }

        if (!EliminacionEquipo.Igual(c, e.Codigo))
        {
            intentos.Intentos.Fallo(id);
            return (null, new(EstadoAccesoEquipo.CodigoIncorrecto, Mensaje: "El código no es el de este equipo."));
        }

        intentos.Intentos.Acierto(id);
        return (e, null);
    }
}
