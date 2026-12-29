using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Qué ha pasado al pedir un certificado (el controlador lo traduce a un código HTTP).</summary>
public enum EstadoCertificado
{
    /// <summary>Clave correcta: los datos del certificado.</summary>
    Ok,

    /// <summary>No existe ese jugador inscrito (404).</summary>
    NoExiste,

    /// <summary>Aún no se puede descargar: la inscripción sigue abierta o falta firmar la aceptación (409).</summary>
    NoDisponible,

    /// <summary>La clave no es la de su licencia (403).</summary>
    ClaveIncorrecta,

    /// <summary>Demasiadas claves equivocadas para esa licencia: hay que esperar (429).</summary>
    Bloqueado,
}

/// <summary>Resultado de pedir un certificado: el estado y, si es <see cref="EstadoCertificado.Ok"/>, los datos.</summary>
/// <param name="Motivo">
/// Si no está disponible, por qué: <c>inscripcion-abierta</c>, <c>sin-firmar</c> (faltan las autorizaciones y aún se
/// pueden firmar) <c>plazo-firma-cerrado</c> (no las firmó y ya pasó el plazo), <c>sin-sorteo</c> (la FEP aún no ha hecho el sorteo)
/// o <c>cancelado</c> (el torneo se ha cancelado).
/// </param>
public sealed record RespuestaCertificado(
    EstadoCertificado Estado, CertificadoParticipacionDto? Valor = null, string? Mensaje = null, string? Motivo = null);

/// <summary>
/// Certificado de participación de un jugador inscrito en un torneo por equipos. Sustituye a
/// Camp_Equipos_Certificado_Acceso.asp (que pedía la clave) y a gestion/Certificado_Torneo_Equipos_PDF.asp (que daba el
/// PDF de cualquiera con solo cambiar el número de la dirección, con su DNI). Aquí los datos solo salen con la clave
/// personal de la licencia del jugador, comparada en la BD, y con un máximo de fallos por licencia
/// (<see cref="IntentosClave"/>). Es el certificado de que el jugador «va a participar» (se pide antes del torneo). Como
/// en la web antigua, solo cuando ha cerrado la inscripción y el jugador ha firmado las autorizaciones
/// (Camp_Equipos_Firmar_Acceso.asp, que deja <c>FechaAceptacion</c>). El PDF lo compone la web.
/// </summary>
public sealed class CertificadoParticipacion(ICertificadosRepository repositorio, IntentosClave intentos, IReloj reloj)
{
    /// <summary>Longitud máxima de la clave personal (como en «Busco pareja»).</summary>
    public const int MaximoClave = BuscoPareja.MaximoClave;

    /// <summary>Las autorizaciones se firman como mucho estas horas antes del inicio del torneo (decisión del 09/12/2026).</summary>
    public const int HorasFirmaAntesDelInicio = 24;

    /// <summary>
    /// Si aún se pueden firmar las autorizaciones: hasta <see cref="HorasFirmaAntesDelInicio"/> horas antes del inicio del
    /// torneo. El torneo solo guarda el día, así que se cuenta desde las 00:00 (hora de Madrid) del día que empieza. Sin
    /// fecha de inicio, no se cierra.
    /// </summary>
    public static bool FirmaAbierta(DateTime? inicio, DateTime ahoraMadrid) =>
        inicio is not { } i || ahoraMadrid < i.Date.AddHours(-HorasFirmaAntesDelInicio);

    /// <param name="id">Jugador inscrito (<c>IdTJ</c>).</param>
    /// <param name="clave">Clave personal de su licencia.</param>
    /// <param name="ct">Cancelación.</param>
    public async Task<RespuestaCertificado> ObtenerAsync(int id, string? clave, CancellationToken ct)
    {
        var j = id > 0 ? await repositorio.JugadorAsync(id, ct).ConfigureAwait(false) : null;
        if (j is null)
        {
            return new(EstadoCertificado.NoExiste, Mensaje: "No hay ningún jugador inscrito con ese número.");
        }

        return await ComprobarAsync(j, clave, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Parejas: el mismo aviso si falla la licencia o la clave. Decir cuál de las dos permitiría averiguar la licencia de cada jugador.
    /// </summary>
    public const string LicenciaOClave =
        "La licencia o la clave no son correctas. Revisa las dos: la licencia tiene que ser la de uno de los dos jugadores/as de la pareja.";

    /// <summary>
    /// Certificado de uno de los dos jugadores de una pareja inscrita (antes Camp_Parejas_DescargarCertificado.asp, que lo
    /// daba con solo el DNI, y gestion/Certificado_Torneo_PDF.asp). Como la inscripción es de los dos, el jugador dice su
    /// número de licencia y su clave personal. Las mismas reglas que en equipos: inscripción cerrada, autorizaciones
    /// (cláusulas de Aceptar_Clausulas.asp) firmadas a tiempo y la clave buena.
    /// </summary>
    /// <param name="idInscripcion">Pareja inscrita (<c>IdInsc</c>).</param>
    /// <param name="licencia">Número de licencia del jugador que pide su certificado.</param>
    /// <param name="clave">Clave personal de esa licencia.</param>
    /// <param name="ct">Cancelación.</param>
    public async Task<RespuestaCertificado> ObtenerParejaAsync(int idInscripcion, int? licencia, string? clave, CancellationToken ct)
    {
        var jugadores = idInscripcion > 0 ? await repositorio.ParejaAsync(idInscripcion, ct).ConfigureAwait(false) : [];
        if (jugadores.Count == 0)
        {
            return new(EstadoCertificado.NoExiste, Mensaje: "No hay ninguna pareja inscrita con ese número.");
        }

        if (licencia is not > 0 || jugadores.FirstOrDefault(x => x.Licencia == licencia) is not { } j)
        {
            return new(EstadoCertificado.ClaveIncorrecta, Mensaje: LicenciaOClave);
        }

        var r = await ComprobarAsync(j, clave, ct).ConfigureAwait(false);
        return r.Estado == EstadoCertificado.ClaveIncorrecta ? r with { Mensaje = LicenciaOClave } : r;
    }

    /// <summary>Reglas comunes: torneo sin cancelar, inscripción cerrada, autorizaciones firmadas (o plazo cerrado), bloqueo y clave.</summary>
    private async Task<RespuestaCertificado> ComprobarAsync(JugadorCertificadoFila j, string? clave, CancellationToken ct)
    {
        if (TorneoCancelado.Es(j.Torneo))
        {
            return new(EstadoCertificado.NoDisponible, Mensaje: TorneoCancelado.SinCertificado, Motivo: TorneoCancelado.Motivo);
        }

        if (j.FinInscripcion is not { } fin || fin > reloj.AhoraMadrid.DateTime)
        {
            return new(EstadoCertificado.NoDisponible, Mensaje: "El certificado se puede descargar cuando se cierre la inscripción del torneo.",
                Motivo: "inscripcion-abierta");
        }

        if (!j.Aceptado)
        {
            return FirmaAbierta(j.FechaInicio, reloj.AhoraMadrid.DateTime)
                ? new(EstadoCertificado.NoDisponible,
                    Mensaje: "Antes de descargar el certificado de participación tienes que firmar las autorizaciones de la inscripción.",
                    Motivo: "sin-firmar")
                : new(EstadoCertificado.NoDisponible,
                    Mensaje: "No firmaste las autorizaciones de la inscripción y el plazo para firmarlas terminó 24 horas antes del inicio " +
                             "del torneo, así que no se puede descargar el certificado de participación.",
                    Motivo: "plazo-firma-cerrado");
        }

        // El certificado sale después del sorteo (24 o 48 h después del cierre, o el día que se indique; lo hace la FEP en SFEP).
        if (!j.Sorteado)
        {
            return new(EstadoCertificado.NoDisponible,
                Mensaje: "El certificado de participación se puede descargar cuando se haya hecho el sorteo del torneo.",
                Motivo: "sin-sorteo");
        }

        if (j.Licencia is not { } licencia)
        {
            return new(EstadoCertificado.NoDisponible, Mensaje: "Esta inscripción no tiene licencia: pide el certificado a la federación.");
        }

        if (intentos.Bloqueada(licencia))
        {
            return new(EstadoCertificado.Bloqueado,
                Mensaje: $"Demasiados intentos con una clave equivocada. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos.");
        }

        var valida = !string.IsNullOrWhiteSpace(clave) && clave.Trim().Length <= MaximoClave
            && await repositorio.ClaveCorrectaAsync(licencia, clave.Trim(), ct, j.Silla).ConfigureAwait(false);
        if (!valida)
        {
            intentos.Fallo(licencia);
            return new(EstadoCertificado.ClaveIncorrecta, Mensaje: "La clave no es la de la licencia de este jugador.");
        }

        intentos.Acierto(licencia);
        var nombre = j.NombreCompleto;
        var lugar = string.IsNullOrWhiteSpace(j.Club) ? null
            : string.IsNullOrWhiteSpace(j.Localidad) ? j.Club.Trim() : $"{j.Club.Trim()} ({j.Localidad.Trim()})";
        return new(EstadoCertificado.Ok, new CertificadoParticipacionDto(
            j.Id, nombre, string.IsNullOrWhiteSpace(j.Dni) ? null : j.Dni.Trim(), licencia, j.IdTorneo, j.Torneo?.Trim() ?? "", j.Anio, lugar,
            j.FechaInicio is { } a ? DateOnly.FromDateTime(a) : null, j.FechaFin is { } b ? DateOnly.FromDateTime(b) : null));
    }
}
