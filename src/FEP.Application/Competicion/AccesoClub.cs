using System.Security.Cryptography;
using System.Text;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Una preinscripción de club (o federación) en un torneo por equipos, con su clave.</summary>
public sealed record PreinscripcionClubFila(int IdAcceso, string? Club, string? Clave);

/// <summary>Un torneo no borrado con sus preinscripciones no borradas. <c>FinInscripcion</c> es el cierre de inscribir equipos.</summary>
public sealed record PreinscripcionesTorneo(
    string? Torneo, string? Visible, DateTime? FechaInicio, DateTime? FinInscripcion, IReadOnlyList<PreinscripcionClubFila> Clubes);

/// <summary>Las preinscripciones de un torneo y los equipos que creó cada una.</summary>
public interface IAccesoClubRepository
{
    /// <summary>El torneo con sus preinscripciones; <c>null</c> si el torneo no existe o está borrado.</summary>
    Task<PreinscripcionesTorneo?> PreinscripcionesAsync(int idTorneo, CancellationToken ct);

    /// <summary>Los equipos (no eliminados) que se crearon con esa preinscripción (<c>idacceso</c>), por número de equipo.</summary>
    Task<IReadOnlyList<InscripcionEquipoFila>> EquiposAsync(int idTorneo, int idAcceso, CancellationToken ct);
}

/// <summary>
/// Claves de club equivocadas por torneo. Más margen que las claves personales (varios clubes pueden equivocarse a la vez
/// en el mismo torneo), pero con tope: además está el límite de peticiones por IP.
/// </summary>
public sealed class IntentosClaveClub(IReloj reloj)
{
    /// <summary>Fallos permitidos por torneo en la ventana.</summary>
    public const int Maximo = 30;

    public IntentosClave Intentos { get; } = new(reloj, Maximo);
}

/// <summary>Qué ha pasado al entrar con la clave del club.</summary>
public enum EstadoAccesoClub
{
    /// <summary>Correcta (200).</summary>
    Correcto,

    /// <summary>No existe el torneo o no es visible (404).</summary>
    NoExiste,

    /// <summary>Falta la clave (400).</summary>
    DatosIncorrectos,

    /// <summary>No es la clave de ningún club preinscrito en este torneo (403).</summary>
    ClaveIncorrecta,

    /// <summary>Demasiadas claves equivocadas en este torneo (429).</summary>
    Bloqueado,
}

/// <summary>Resultado de entrar con la clave del club.</summary>
public sealed record RespuestaAccesoClub(EstadoAccesoClub Estado, EquiposClubDto? Valor = null, string? Mensaje = null);

/// <summary>
/// Zona del club en un torneo por equipos: con la clave que se le mandó al preinscribirse (antes Camp_Equipos_Nuevo.asp +
/// Camp_Equipos_Equipo.asp), cada club ve sus equipos inscritos aunque la inscripción siga abierta y el listado público aún
/// no se vea. Solo los suyos. Para modificar o eliminar uno sigue haciendo falta el código de ese equipo.
/// </summary>
public sealed class AccesoClub(
    IAccesoClubRepository repositorio, IntentosClaveClub intentos, IReloj reloj, PagoEquipos? pagos = null)
{
    /// <summary>Longitud máxima de la clave.</summary>
    public const int MaximoClave = 50;

    /// <summary>Los equipos del club cuya clave es esa.</summary>
    public async Task<RespuestaAccesoClub> EquiposAsync(int idTorneo, AccesoClubDto? peticion, CancellationToken ct)
    {
        var (torneo, club, fallo) = await EntrarAsync(idTorneo, peticion?.Clave, ct).ConfigureAwait(false);
        if (torneo is null || club is null)
        {
            return fallo!;
        }

        var cierre = torneo.FinInscripcion;
        var abierta = cierre is { } c && reloj.AhoraMadrid.DateTime < c;
        var equipos = await repositorio.EquiposAsync(idTorneo, club.IdAcceso, ct).ConfigureAwait(false);
        PreinscripcionPagoDto? preinscripcion = null;
        IReadOnlyDictionary<int, EquipoPagoFila> cuotas = new Dictionary<int, EquipoPagoFila>();
        if (pagos is not null)
        {
            (preinscripcion, cuotas) = await pagos.ClubAsync(club.IdAcceso, [.. equipos.Select(e => e.Id)], ct).ConfigureAwait(false);
        }

        return new(EstadoAccesoClub.Correcto, new EquiposClubDto(
            idTorneo, Texto.Limpio(torneo.Torneo) ?? "Torneo", Texto.Limpio(club.Club) ?? "Club", cierre, abierta,
            [.. equipos.Select(e => new EquipoClubDto(
                e.Id,
                EliminacionEquipo.NombreEquipo(e.Id, e.NombreEquipo, e.ClaseEquipos, e.Club, e.Federacion, e.NumEquipo),
                EliminacionEquipo.Genero(e.Genero), Texto.Limpio(e.Capitan),
                [.. e.Jugadores.Select(Texto.Limpio).OfType<string>()], abierta,   // también en la Copa: se modifica aquí (no se elimina)
                cuotas.GetValueOrDefault(e.Id)?.Cuota is > 0 and var cuota ? cuota : null,
                cuotas.GetValueOrDefault(e.Id) is { } f && PagoEquipos.EquipoPagado(f.ResultadoTpv, f.Transferencia),
                cuotas.GetValueOrDefault(e.Id) is { } g && pagos!.SePuedePagar(g)))],
            preinscripcion));
    }

    /// <summary>De qué club es esa clave en el torneo, o por qué no vale (con el límite de claves equivocadas).</summary>
    internal async Task<(PreinscripcionesTorneo? Torneo, PreinscripcionClubFila? Club, RespuestaAccesoClub? Fallo)> EntrarAsync(
        int idTorneo, string? escrita, CancellationToken ct)
    {
        var torneo = idTorneo > 0 ? await repositorio.PreinscripcionesAsync(idTorneo, ct).ConfigureAwait(false) : null;
        if (torneo is null || Texto.Limpio(torneo.Visible)?.ToUpperInvariant() != "S")
        {
            return (null, null, new(EstadoAccesoClub.NoExiste, Mensaje: "No hay ningún torneo con ese número."));
        }

        var clave = escrita?.Trim();
        if (string.IsNullOrEmpty(clave) || clave.Length > MaximoClave)
        {
            return (null, null, new(EstadoAccesoClub.DatosIncorrectos, Mensaje: "Escribe la clave que te mandamos al preinscribir el club."));
        }

        if (intentos.Intentos.Bloqueada(idTorneo))
        {
            return (null, null, new(EstadoAccesoClub.Bloqueado,
                Mensaje: $"Demasiados intentos con una clave equivocada. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos."));
        }

        // Se comparan todas (en tiempo constante cada una) para no dar pistas por el tiempo de respuesta.
        PreinscripcionClubFila? club = null;
        foreach (var p in torneo.Clubes)
        {
            if (Igual(clave, p.Clave) && club is null)
            {
                club = p;
            }
        }

        if (club is null)
        {
            intentos.Intentos.Fallo(idTorneo);
            return (null, null, new(EstadoAccesoClub.ClaveIncorrecta, Mensaje: "Esa clave no es la de ningún club preinscrito en este torneo."));
        }

        return (torneo, club, null);
    }

    /// <summary>Misma clave, sin distinguir mayúsculas ni espacios a los lados, en tiempo constante.</summary>
    private static bool Igual(string escrita, string? guardada) =>
        !string.IsNullOrWhiteSpace(guardada) && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(escrita.ToUpperInvariant()), Encoding.UTF8.GetBytes(guardada.Trim().ToUpperInvariant()));
}

