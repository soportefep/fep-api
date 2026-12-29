using System.Text.RegularExpressions;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Qué ha pasado al firmar las autorizaciones (el controlador lo traduce a un código HTTP).</summary>
public enum EstadoFirma
{
    /// <summary>Firmadas.</summary>
    Ok,

    /// <summary>No existe esa inscripción (404).</summary>
    NoExiste,

    /// <summary>Fuera de plazo (409).</summary>
    NoDisponible,

    /// <summary>Faltan datos o no son válidos (400).</summary>
    DatosIncorrectos,

    /// <summary>La licencia no es de la inscripción o la clave no es la suya (403).</summary>
    ClaveIncorrecta,

    /// <summary>Demasiadas claves equivocadas para esa licencia (429).</summary>
    Bloqueado,
}

/// <summary>Resultado de firmar: el estado y, si es <see cref="EstadoFirma.Ok"/>, la inscripción ya firmada.</summary>
/// <param name="Motivo">Si no se puede: <c>inscripcion-abierta</c> o <c>plazo-cerrado</c>.</param>
public sealed record RespuestaFirma(EstadoFirma Estado, AutorizacionesInscripcionDto? Valor = null, string? Mensaje = null, string? Motivo = null);

/// <summary>
/// Firma de las autorizaciones de la inscripción (LOPD y cesión de imágenes), sin las que no se descarga el certificado
/// de participación. Sustituye a Camp_Equipos_Firmar_Acceso.asp + Camp_Equipos_Firmar.asp (equipos) y a
/// Camp_Parejas_AccesoClausulas.asp + Aceptar_Clausulas.asp (parejas; esta última firmaba sin clave con solo cambiar el
/// número de la dirección). Aquí siempre con la clave personal de la licencia del jugador, con el mismo máximo de claves
/// equivocadas que los certificados (<see cref="IntentosClave"/>), y hasta 24 horas antes del inicio del torneo. En los
/// equipos, como en el ASP, solo cuando ha cerrado la inscripción (hasta entonces el equipo puede cambiar).
/// </summary>
public sealed partial class AutorizacionesInscripcion(ICertificadosRepository repositorio, IntentosClave intentos, IReloj reloj)
{
    /// <summary>Longitud máxima del nombre del tutor y de su DNI (los del formulario del ASP).</summary>
    public const int MaximoTutor = 50, MaximoDniTutor = 20;

    /// <summary>Un jugador de un equipo (<c>IdTJ</c>); <c>null</c> si no existe.</summary>
    public async Task<AutorizacionesInscripcionDto?> EquipoAsync(int id, CancellationToken ct) =>
        id > 0 && await repositorio.JugadorAsync(id, ct).ConfigureAwait(false) is { } j ? Dto([j], equipos: true) : null;

    /// <summary>Una pareja (<c>IdInsc</c>); <c>null</c> si no existe.</summary>
    public async Task<AutorizacionesInscripcionDto?> ParejaAsync(int id, CancellationToken ct)
    {
        var jugadores = id > 0 ? await repositorio.ParejaAsync(id, ct).ConfigureAwait(false) : [];
        return jugadores.Count == 0 ? null : Dto(jugadores, equipos: false);
    }

    /// <summary>Firma las autorizaciones de un jugador de un equipo con la clave de su licencia.</summary>
    public async Task<RespuestaFirma> FirmarEquipoAsync(int id, FirmaAutorizacionesDto? firma, CancellationToken ct)
    {
        var j = id > 0 ? await repositorio.JugadorAsync(id, ct).ConfigureAwait(false) : null;
        if (j is null)
        {
            return new(EstadoFirma.NoExiste, Mensaje: "No hay ningún jugador inscrito con ese número.");
        }

        var (tutor, dniTutor) = TutorDe(firma);
        if (Comprobar([j], equipos: true, firma) is { } error)
        {
            return error;
        }

        if (j.Menores && FaltaTutor(tutor, dniTutor) is { } sinTutor)
        {
            return sinTutor;
        }

        if (await ClaveAsync(j, firma!.Clave, ct).ConfigureAwait(false) is { } fallo)
        {
            return fallo;
        }

        await repositorio.FirmarEquipoAsync(j.Id, firma.AceptaImagenes!.Value, j.Menores ? tutor : null, j.Menores ? dniTutor : null,
            reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false);
        return new(EstadoFirma.Ok, await EquipoAsync(id, ct).ConfigureAwait(false));
    }

    /// <summary>
    /// Firma las cláusulas de uno de los dos jugadores de una pareja, el de la licencia que dice, con su clave. En menores, como
    /// Autorizaciones-Firmar.asp de la web del circuito, firma su padre, madre o tutor legal, con su nombre y su DNI.
    /// </summary>
    public async Task<RespuestaFirma> FirmarParejaAsync(int id, FirmaAutorizacionesDto? firma, CancellationToken ct)
    {
        var jugadores = id > 0 ? await repositorio.ParejaAsync(id, ct).ConfigureAwait(false) : [];
        if (jugadores.Count == 0)
        {
            return new(EstadoFirma.NoExiste, Mensaje: "No hay ninguna pareja inscrita con ese número.");
        }

        if (Comprobar(jugadores, equipos: false, firma) is { } error)
        {
            return error;
        }

        var (tutor, dniTutor) = TutorDe(firma);
        var menores = jugadores[0].Menores;
        if (menores && FaltaTutor(tutor, dniTutor) is { } sinTutor)
        {
            return sinTutor;
        }

        if (firma!.Licencia is not > 0 || jugadores.FirstOrDefault(x => x.Licencia == firma.Licencia) is not { } j)
        {
            return new(EstadoFirma.ClaveIncorrecta, Mensaje: CertificadoParticipacion.LicenciaOClave);
        }

        if (await ClaveAsync(j, firma.Clave, ct).ConfigureAwait(false) is { } fallo)
        {
            return fallo.Estado == EstadoFirma.ClaveIncorrecta ? fallo with { Mensaje = CertificadoParticipacion.LicenciaOClave } : fallo;
        }

        await repositorio.FirmarParejaAsync(id, j.Num, firma.AceptaImagenes!.Value, menores ? tutor : null, menores ? dniTutor : null, ct).ConfigureAwait(false);
        return new(EstadoFirma.Ok, await ParejaAsync(id, ct).ConfigureAwait(false));
    }

    /// <summary>El nombre y el DNI del tutor que vienen en la firma, sin espacios de más.</summary>
    private static (string? Nombre, string? Dni) TutorDe(FirmaAutorizacionesDto? firma) =>
        (Limpio(firma?.Tutor), Limpio(firma?.DniTutor)?.Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant());

    /// <summary>En menores, el nombre y un DNI o NIE del tutor; <c>null</c> si están bien.</summary>
    private static RespuestaFirma? FaltaTutor(string? tutor, string? dni) =>
        tutor is { Length: >= 3 and <= MaximoTutor } && dni is not null && DniValido().IsMatch(dni) ? null
            : new(EstadoFirma.DatosIncorrectos,
                Mensaje: "Al ser un torneo de menores, las autorizaciones las firma su padre, madre o tutor legal: escribe su nombre y apellidos y su DNI o NIE.");

    /// <summary>Plazo y respuestas obligatorias (LOPD aceptada e imágenes sí o no).</summary>
    private RespuestaFirma? Comprobar(IReadOnlyList<JugadorCertificadoFila> jugadores, bool equipos, FirmaAutorizacionesDto? firma)
    {
        switch (Estado(jugadores[0], equipos))
        {
            case "inscripcion-abierta":
                return new(EstadoFirma.NoDisponible, Mensaje: "Las autorizaciones se firman cuando se cierra la inscripción del torneo.",
                    Motivo: "inscripcion-abierta");
            case "plazo-cerrado":
                return new(EstadoFirma.NoDisponible,
                    Mensaje: $"El plazo para firmar las autorizaciones terminó {CertificadoParticipacion.HorasFirmaAntesDelInicio} horas antes del inicio del torneo.",
                    Motivo: "plazo-cerrado");
        }

        if (firma?.AceptaLopd != true)
        {
            return new(EstadoFirma.DatosIncorrectos, Mensaje: "Para participar tienes que aceptar la cláusula de protección de datos.");
        }

        return firma.AceptaImagenes is null
            ? new(EstadoFirma.DatosIncorrectos, Mensaje: "Indica si autorizas o no la cesión de imágenes.")
            : null;
    }

    /// <summary>Bloqueo y clave personal de la licencia del jugador; <c>null</c> si es la buena.</summary>
    private async Task<RespuestaFirma?> ClaveAsync(JugadorCertificadoFila j, string? clave, CancellationToken ct)
    {
        if (j.Licencia is not { } licencia)
        {
            return new(EstadoFirma.NoDisponible, Mensaje: "Esta inscripción no tiene licencia: pide a la federación que firme por ti.");
        }

        if (intentos.Bloqueada(licencia))
        {
            return new(EstadoFirma.Bloqueado,
                Mensaje: $"Demasiados intentos con una clave equivocada. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos.");
        }

        var valida = !string.IsNullOrWhiteSpace(clave) && clave.Trim().Length <= CertificadoParticipacion.MaximoClave
            && await repositorio.ClaveCorrectaAsync(licencia, clave.Trim(), ct, j.Silla).ConfigureAwait(false);
        if (!valida)
        {
            intentos.Fallo(licencia);
            return new(EstadoFirma.ClaveIncorrecta, Mensaje: "La clave no es la de la licencia de este jugador.");
        }

        intentos.Acierto(licencia);
        return null;
    }

    private string Estado(JugadorCertificadoFila j, bool equipos) =>
        equipos && (j.FinInscripcion is not { } fin || fin > reloj.AhoraMadrid.DateTime) ? "inscripcion-abierta"
        : CertificadoParticipacion.FirmaAbierta(j.FechaInicio, reloj.AhoraMadrid.DateTime) ? "abierta"
        : "plazo-cerrado";

    private AutorizacionesInscripcionDto Dto(IReadOnlyList<JugadorCertificadoFila> jugadores, bool equipos)
    {
        var j = jugadores[0];
        return new(j.Id, equipos ? "equipos" : "parejas", j.IdTorneo, j.Torneo?.Trim() ?? "", j.Equipo,
            j.FechaInicio is { } a ? DateOnly.FromDateTime(a) : null, j.Menores, Estado(j, equipos),
            [.. jugadores.Select(x => new JugadorAutorizacionesDto(x.NombreCompleto, x.Aceptado))], j.Silla);
    }

    private static string? Limpio(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : MultiplesEspacios().Replace(texto.Trim(), " ");

    /// <summary>DNI (8 cifras y letra) o NIE (X/Y/Z, 7 cifras y letra), sin comprobar la letra.</summary>
    [GeneratedRegex("^([0-9]{8}|[XYZ][0-9]{7})[A-Z]$")]
    private static partial Regex DniValido();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiplesEspacios();
}
