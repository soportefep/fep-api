using System.Security.Cryptography;
using System.Text;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Pareja inscrita con su código de inscripción (el código nunca sale de la API).</summary>
/// <param name="Codigo">Código de inscripción que se mandó por email (<c>SFEP_Inscripciones.Aleatorio</c>).</param>
/// <param name="FinInscripcion">Cierre de la inscripción del torneo (hora de Madrid).</param>
public sealed record InscripcionParejaFila(
    int Id, int IdTorneo, string? Torneo, DateTime? FechaInicio, DateTime? FinInscripcion, string? Codigo, IReadOnlyList<string> Jugadores);

/// <summary>Inscripciones de parejas: leer una y darla de baja.</summary>
public interface IInscripcionesParejasRepository
{
    /// <summary>La pareja inscrita (no eliminada); <c>null</c> si no existe.</summary>
    Task<InscripcionParejaFila?> ParejaAsync(int id, CancellationToken ct);

    /// <summary>
    /// La da de baja como Camp_Parejas_ModInscripcionOK.asp (<c>Borrado = 'S'</c>, fecha y quién), con lo que en SFEP pasa a
    /// las parejas eliminadas para devolver la inscripción. <c>false</c> si ya no estaba.
    /// </summary>
    Task<bool> EliminarAsync(int id, DateTime ahora, CancellationToken ct);
}

/// <summary>Qué ha pasado al eliminar (el controlador lo traduce a un código HTTP).</summary>
public enum EstadoEliminacion
{
    /// <summary>Eliminada (204).</summary>
    Eliminada,

    /// <summary>No existe esa pareja inscrita, o ya se eliminó (404).</summary>
    NoExiste,

    /// <summary>Ya ha cerrado la inscripción (409, <c>motivo</c> <c>inscripcion-cerrada</c>).</summary>
    Cerrada,

    /// <summary>Falta el código (400).</summary>
    DatosIncorrectos,

    /// <summary>El código no es el de esta pareja (403).</summary>
    CodigoIncorrecto,

    /// <summary>Demasiados códigos equivocados para esta pareja (429).</summary>
    Bloqueado,
}

/// <summary>Resultado de eliminar.</summary>
public sealed record RespuestaEliminacion(EstadoEliminacion Estado, string? Mensaje = null, string? Motivo = null);

/// <summary>
/// Códigos de inscripción equivocados por pareja, aparte de las claves personales (<see cref="IntentosClave"/>, por
/// licencia): mismo máximo y misma ventana.
/// </summary>
public sealed class IntentosCodigoInscripcion(IReloj reloj)
{
    public IntentosClave Intentos { get; } = new(reloj);
}

/// <summary>
/// Eliminar la inscripción de una pareja (lesión, cambio de pareja…): sustituye a Camp_Parejas_ModInscripcion.asp +
/// Camp_Parejas_ModInscripcionOK.asp. Solo hasta el cierre de la inscripción y con el código de inscripción de esa
/// pareja. El ASP aceptaba el código de cualquier inscripción y además la página de eliminar no pedía nada; aquí el código
/// tiene que ser el de la pareja y hay un máximo de códigos equivocados por pareja. Para cambiar de pareja se elimina y se
/// vuelve a inscribir (pagando de nuevo); la devolución la gestiona la FEP en SFEP.
/// </summary>
public sealed class EliminacionInscripcion(IInscripcionesParejasRepository repositorio, IntentosCodigoInscripcion intentos, IReloj reloj)
{
    /// <summary>Longitud máxima del código.</summary>
    public const int MaximoCodigo = 50;

    /// <summary>La pareja inscrita; <c>null</c> si no existe o ya se eliminó.</summary>
    public async Task<InscripcionParejaDto?> ParejaAsync(int id, CancellationToken ct) =>
        id > 0 && await repositorio.ParejaAsync(id, ct).ConfigureAwait(false) is { } p ? Dto(p) : null;

    /// <summary>Elimina la inscripción con su código.</summary>
    public async Task<RespuestaEliminacion> EliminarAsync(int id, EliminarInscripcionDto? peticion, CancellationToken ct)
    {
        var p = id > 0 ? await repositorio.ParejaAsync(id, ct).ConfigureAwait(false) : null;
        if (p is null)
        {
            return new(EstadoEliminacion.NoExiste, "No hay ninguna pareja inscrita con ese número.");
        }

        if (!Abierta(p))
        {
            return new(EstadoEliminacion.Cerrada,
                "La inscripción del torneo ya está cerrada: ya no se puede eliminar. Si es por una lesión, ponte en contacto con la federación.",
                "inscripcion-cerrada");
        }

        var codigo = peticion?.Codigo?.Trim();
        if (string.IsNullOrEmpty(codigo) || codigo.Length > MaximoCodigo)
        {
            return new(EstadoEliminacion.DatosIncorrectos, "Escribe el código de inscripción que te mandamos por email al inscribiros.");
        }

        if (intentos.Intentos.Bloqueada(id))
        {
            return new(EstadoEliminacion.Bloqueado,
                $"Demasiados intentos con un código equivocado. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos.");
        }

        if (!Igual(codigo, p.Codigo))
        {
            intentos.Intentos.Fallo(id);
            return new(EstadoEliminacion.CodigoIncorrecto, "El código no es el de la inscripción de esta pareja.");
        }

        intentos.Intentos.Acierto(id);
        return await repositorio.EliminarAsync(id, reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false)
            ? new(EstadoEliminacion.Eliminada)
            : new(EstadoEliminacion.NoExiste, "Esta inscripción ya estaba eliminada.");
    }

    private bool Abierta(InscripcionParejaFila p) => p.FinInscripcion is { } fin && reloj.AhoraMadrid.DateTime < fin;

    /// <summary>Mismo código, sin distinguir mayúsculas ni espacios a los lados, en tiempo constante.</summary>
    private static bool Igual(string escrito, string? guardado) =>
        !string.IsNullOrWhiteSpace(guardado) && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(escrito.ToUpperInvariant()), Encoding.UTF8.GetBytes(guardado.Trim().ToUpperInvariant()));

    private InscripcionParejaDto Dto(InscripcionParejaFila p) =>
        new(p.Id, p.IdTorneo, p.Torneo?.Trim() ?? "", p.FechaInicio is { } f ? DateOnly.FromDateTime(f) : null, p.FinInscripcion, Abierta(p),
            [.. p.Jugadores.Where(j => !string.IsNullOrWhiteSpace(j)).Select(j => j.Trim())]);
}
