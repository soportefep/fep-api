using System.Globalization;
using FEP.Application.Comun;

namespace FEP.Application.Competicion;

/// <summary>Un equipo inscrito que, al cierre de la inscripción, no llega al mínimo de jugadores/as de su género.</summary>
/// <param name="Jugadores">Jugadores/as que tiene (no borrados).</param>
/// <param name="Minimo">El mínimo del desglose del torneo para su género (el mayor <c>NumJugMin</c> de sus filas visibles).</param>
/// <param name="Email">El email de contacto del equipo.</param>
/// <param name="EmailResponsable">El del responsable del club o federación que lo creó, si se sabe.</param>
public sealed record EquipoIncompletoFila(
    int Id, int IdTorneo, string? Torneo, DateTime? FinInscripcion, string? Genero, string? NombreEquipo, string? Club,
    string? Federacion, int? NumEquipo, string? ClaseEquipos, int Jugadores, int Minimo, string? Email, string? EmailResponsable);

/// <summary>Busca los equipos que no llegan al mínimo al cierre.</summary>
public interface IEquiposIncompletosRepository
{
    /// <summary>
    /// Los equipos no eliminados de torneos no borrados cuya inscripción cerró en [<paramref name="desde"/>,
    /// <paramref name="hasta"/>) y que tienen menos jugadores/as que el mínimo del desglose de su género.
    /// </summary>
    Task<IReadOnlyList<EquipoIncompletoFila>> IncompletosAsync(DateTime desde, DateTime hasta, CancellationToken ct);
}

/// <summary>
/// Norma de la FEP (21/12/2026): el equipo se puede crear y completar hasta el cierre de la inscripción, pero si entonces no
/// llega al mínimo de jugadores/as que pide el torneo se cancela: pasa a eliminados (como si lo eliminara el propio equipo, y
/// así lo ve la FEP en su gestión) y se avisa por email al equipo y al responsable, con copia a competición. Vale para todos
/// los torneos de equipos con mínimo en su desglose. La web actual solo miraba un mínimo fijo de 10, y solo en el navegador.
/// </summary>
public sealed class CancelacionEquiposIncompletos(
    IEquiposIncompletosRepository incompletos, IInscripcionesEquiposRepository equipos, IEnvioCorreo correo,
    OpcionesPreinscripcion opciones, IReloj reloj)
{
    /// <summary>Desde cuándo vale la norma: los torneos que cerraron antes no se tocan.</summary>
    public static readonly DateTime InicioNorma = new(2026, 12, 21);

    /// <summary>Hasta cuánto tiempo después del cierre se recogen (por si la API estuvo parada al cerrar).</summary>
    public static readonly TimeSpan Ventana = TimeSpan.FromDays(7);

    /// <summary>Cancela los equipos incompletos de los torneos recién cerrados y devuelve cuáles.</summary>
    public async Task<IReadOnlyList<int>> EjecutarAsync(CancellationToken ct)
    {
        var ahora = reloj.AhoraMadrid.DateTime;
        var desde = ahora - Ventana > InicioNorma ? ahora - Ventana : InicioNorma;
        if (desde >= ahora)
        {
            return [];
        }

        List<int> cancelados = [];
        foreach (var e in await incompletos.IncompletosAsync(desde, ahora, ct).ConfigureAwait(false))
        {
            // Torneo cancelado: ni se eliminan ni se avisa de que es por no llegar al mínimo.
            if (TorneoCancelado.Es(e.Torneo) || e.Minimo <= 0 || e.Jugadores >= e.Minimo || !await equipos.EliminarAsync(e.Id, ahora, ct).ConfigureAwait(false))
            {
                continue;
            }

            cancelados.Add(e.Id);
            await AvisarAsync(e, ct).ConfigureAwait(false);
        }

        return cancelados;
    }

    private async Task AvisarAsync(EquipoIncompletoFila e, CancellationToken ct)
    {
        if (!correo.Configurado)
        {
            return;
        }

        var competicion = Texto.Limpio(opciones.EmailCompeticion);
        var equipo = Texto.Limpio(e.Email);
        var responsable = Texto.Limpio(e.EmailResponsable);
        var nombre = EliminacionEquipo.NombreEquipo(e.Id, e.NombreEquipo, e.ClaseEquipos, e.Club, e.Federacion, e.NumEquipo);
        var torneo = Texto.Limpio(e.Torneo) ?? $"Torneo {e.IdTorneo}";
        var genero = EliminacionEquipo.Genero(e.Genero);
        var cierre = e.FinInscripcion?.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
        var texto = $"""
            El equipo {nombre}{(genero is null ? "" : $" ({genero.ToLowerInvariant()})")} del torneo {torneo} se ha cancelado: al cierre de la inscripción{(cierre is null ? "" : $" ({cierre})")} tenía {e.Jugadores} jugadores/as y el torneo pide al menos {e.Minimo}.

            El equipo pasa a la lista de equipos eliminados. Si crees que es un error, ponte en contacto con la federación respondiendo a este correo.

            Federación Española de Pádel
            """;
        var asunto = $"Equipo cancelado por no llegar al mínimo de jugadores/as: {nombre} · {torneo}";

        var para = equipo ?? responsable;
        if (para is not null)
        {
            var copia = responsable is not null && !string.Equals(responsable, para, StringComparison.OrdinalIgnoreCase) ? responsable : null;
            await correo.EnviarAsync(new CorreoSaliente(para, competicion, asunto, texto, copia), ct).ConfigureAwait(false);
        }

        if (competicion is not null)
        {
            await correo.EnviarAsync(new CorreoSaliente(competicion, para, asunto, texto), ct).ConfigureAwait(false);
        }
    }
}
