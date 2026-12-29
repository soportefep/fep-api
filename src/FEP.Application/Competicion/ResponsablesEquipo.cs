using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Resultado de firmar o de pedir el certificado de un capitán/a, coach o juez-árbitro.</summary>
public sealed record RespuestaResponsable<T>(EstadoFirma Estado, T? Valor = default, string? Mensaje = null, string? Motivo = null)
    where T : class;

/// <summary>
/// Firma de las autorizaciones y certificado de participación del capitán/a y de los coach de un equipo y de los
/// jueces-árbitros de un torneo por equipos. Sustituye a Camp_Equipos_Firmar_Capitan_Acceso.asp +
/// Camp_Equipos_Capitan_Firmar.asp, Camp_Equipos_Firmar_Coach_Acceso.asp + Camp_Equipos_Coach_Firmar.asp,
/// Camp_Equipos_Firmar_Arbitros_Acceso.asp + Camp_Equipos_Arbitros_Firmar.asp, sus páginas de acceso al certificado y los
/// PDF de gestion/ (CertificadoCapitan/Coach/Arbitro_Torneo_Equipos_PDF.asp), que daban el certificado con el DNI a
/// cualquiera que cambiara el número de la dirección.
/// <list type="bullet">
/// <item>El capitán/a entra con el código del equipo, como en el ASP (con un máximo de códigos equivocados por equipo).</item>
/// <item>El coach y el juez-árbitro, con la clave personal de su licencia de técnico o de juez-árbitro (máximo de fallos por licencia).</item>
/// <item>Las mismas reglas que los jugadores/as: se firma cuando se cierra la inscripción de equipos y hasta 24 horas antes del inicio, y
/// el certificado sale después de firmar y del sorteo.</item>
/// </list>
/// El coach firma de una vez en todos los equipos del torneo donde es coach, como el ASP.
/// <para>
/// También el coach de un torneo de parejas (Camp_Parejas_Coach_AccesoClausulas.asp + Aceptar_Coach_Clausulas.asp): con la
/// clave de su licencia de técnico, en todas sus parejas del torneo y, como los jugadores/as de parejas, desde que se
/// inscribe hasta 24 horas antes del inicio. Su certificado (Camp_Parejas_DescargarCertificado.asp, que lo daba con solo el DNI),
/// como el del coach de un equipo: cerrada la inscripción, firmado, sorteado y con su clave.
/// </para>
/// </summary>
public sealed class ResponsablesEquipo(
    IResponsablesEquipoRepository repositorio, IntentosClave intentos, IntentosCodigoEquipo intentosEquipo, IReloj reloj)
{
    /// <summary>Huecos de coach por equipo (Coach a Coach5).</summary>
    public const int MaximoCoach = 5;

    /// <summary>El responsable sin datos personales; <c>null</c> si no existe.</summary>
    public async Task<AutorizacionesResponsableDto?> ConsultarAsync(RolResponsable rol, int id, int hueco, CancellationToken ct) =>
        await FilaAsync(rol, id, hueco, ct).ConfigureAwait(false) is { } r ? Dto(r) : null;

    /// <summary>Firma las autorizaciones si está en plazo, acepta la protección de datos y la clave o el código es el bueno.</summary>
    public async Task<RespuestaResponsable<AutorizacionesResponsableDto>> FirmarAsync(
        RolResponsable rol, int id, int hueco, FirmaResponsableDto? firma, CancellationToken ct)
    {
        if (await FilaAsync(rol, id, hueco, ct).ConfigureAwait(false) is not { } r)
        {
            return new(EstadoFirma.NoExiste, Mensaje: NoExiste(rol));
        }

        switch (Estado(r))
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

        if (firma.AceptaImagenes is not { } imagenes)
        {
            return new(EstadoFirma.DatosIncorrectos, Mensaje: "Indica si autorizas o no la cesión de imágenes.");
        }

        if (await AccesoAsync<AutorizacionesResponsableDto>(r, firma.Clave, ct).ConfigureAwait(false) is { } fallo)
        {
            return fallo;
        }

        var ahora = reloj.AhoraMadrid.DateTime;
        switch (r.Rol)
        {
            case RolResponsable.Capitan:
                await repositorio.FirmarCapitanAsync(r.Id, imagenes, ahora, ct).ConfigureAwait(false);
                break;
            case RolResponsable.CoachPareja:
                await repositorio.FirmarCoachParejaAsync(r.IdTorneo, r.Licencia!.Value, imagenes, ct).ConfigureAwait(false);
                break;
            case RolResponsable.Coach:
                await repositorio.FirmarCoachAsync(r.IdTorneo, r.Licencia!.Value, imagenes, ahora, ct).ConfigureAwait(false);
                break;
            default:
                await repositorio.FirmarArbitroAsync(r.IdTorneo, r.Licencia!.Value, imagenes, ahora, ct).ConfigureAwait(false);
                break;
        }

        return new(EstadoFirma.Ok, Dto(r with { Firmado = true }));
    }

    /// <summary>Los datos del certificado, con la clave o el código, cuando ha firmado y el torneo está sorteado.</summary>
    public async Task<RespuestaResponsable<CertificadoResponsableDto>> CertificadoAsync(
        RolResponsable rol, int id, int hueco, string? clave, CancellationToken ct)
    {
        if (await FilaAsync(rol, id, hueco, ct).ConfigureAwait(false) is not { } r)
        {
            return new(EstadoFirma.NoExiste, Mensaje: NoExiste(rol));
        }

        if (TorneoCancelado.Es(r.Torneo))
        {
            return new(EstadoFirma.NoDisponible, Mensaje: TorneoCancelado.SinCertificado, Motivo: TorneoCancelado.Motivo);
        }

        if (r.FinInscripcion is not { } fin || fin > reloj.AhoraMadrid.DateTime)
        {
            return new(EstadoFirma.NoDisponible, Mensaje: "El certificado se puede descargar cuando se cierre la inscripción del torneo.",
                Motivo: "inscripcion-abierta");
        }

        if (!r.Firmado)
        {
            return CertificadoParticipacion.FirmaAbierta(r.FechaInicio, reloj.AhoraMadrid.DateTime)
                ? new(EstadoFirma.NoDisponible,
                    Mensaje: "Antes de descargar el certificado tienes que firmar las autorizaciones.", Motivo: "sin-firmar")
                : new(EstadoFirma.NoDisponible,
                    Mensaje: "No se firmaron las autorizaciones y el plazo para firmarlas terminó 24 horas antes del inicio del torneo, " +
                             "así que no se puede descargar el certificado.",
                    Motivo: "plazo-firma-cerrado");
        }

        if (!r.Sorteado)
        {
            return new(EstadoFirma.NoDisponible, Mensaje: "El certificado se puede descargar cuando se haya hecho el sorteo del torneo.",
                Motivo: "sin-sorteo");
        }

        if (await AccesoAsync<CertificadoResponsableDto>(r, clave, ct).ConfigureAwait(false) is { } fallo)
        {
            return fallo;
        }

        var lugar = string.IsNullOrWhiteSpace(r.Club) ? null
            : string.IsNullOrWhiteSpace(r.Localidad) ? r.Club.Trim() : $"{r.Club.Trim()} ({r.Localidad.Trim()})";
        return new(EstadoFirma.Ok, new CertificadoResponsableDto(
            Rol(r.Rol), Texto.Requerido(r.Nombre), Texto.Limpio(r.Dni), r.Rol == RolResponsable.Capitan ? null : r.Licencia,
            r.IdTorneo, Texto.Requerido(r.Torneo), r.Anio, lugar,
            r.FechaInicio is { } a ? DateOnly.FromDateTime(a) : null, r.FechaFin is { } b ? DateOnly.FromDateTime(b) : null,
            r.Rol == RolResponsable.Capitan ? Texto.Limpio(r.Equipo) : null));
    }

    /// <summary>El nombre del rol en la API.</summary>
    public static string Rol(RolResponsable rol) => rol switch
    {
        RolResponsable.Capitan => "capitan",
        RolResponsable.Coach => "coach",
        RolResponsable.CoachPareja => "coach-pareja",
        _ => "arbitro",
    };

    private Task<ResponsableFila?> FilaAsync(RolResponsable rol, int id, int hueco, CancellationToken ct) => rol switch
    {
        _ when id < 1 => Task.FromResult<ResponsableFila?>(null),
        RolResponsable.Capitan => repositorio.CapitanAsync(id, ct),
        RolResponsable.Coach when hueco is >= 1 and <= MaximoCoach => repositorio.CoachAsync(id, hueco, ct),
        RolResponsable.Coach => Task.FromResult<ResponsableFila?>(null),
        RolResponsable.CoachPareja when hueco is 1 or 2 => repositorio.CoachParejaAsync(id, hueco, ct),
        RolResponsable.CoachPareja => Task.FromResult<ResponsableFila?>(null),
        _ => repositorio.ArbitroAsync(id, ct),
    };

    /// <summary>Capitán/a: el código del equipo; coach y juez-árbitro: la clave de su licencia. <c>null</c> si vale.</summary>
    private async Task<RespuestaResponsable<T>?> AccesoAsync<T>(ResponsableFila r, string? clave, CancellationToken ct) where T : class
    {
        var c = clave?.Trim();
        if (r.Rol == RolResponsable.Capitan)
        {
            if (string.IsNullOrEmpty(c) || c.Length > EliminacionEquipo.MaximoCodigo)
            {
                return new(EstadoFirma.DatosIncorrectos, Mensaje: "Escribe el código del equipo.");
            }

            if (intentosEquipo.Intentos.Bloqueada(r.Id))
            {
                return new(EstadoFirma.Bloqueado,
                    Mensaje: $"Demasiados intentos con un código equivocado. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos.");
            }

            if (!EliminacionEquipo.Igual(c, r.Codigo))
            {
                intentosEquipo.Intentos.Fallo(r.Id);
                return new(EstadoFirma.ClaveIncorrecta, Mensaje: "El código no es el de este equipo.");
            }

            intentosEquipo.Intentos.Acierto(r.Id);
            return null;
        }

        if (r.Licencia is not { } licencia)
        {
            return new(EstadoFirma.NoDisponible, Mensaje: "No encontramos la licencia: pídelo a la federación.");
        }

        if (intentos.Bloqueada(licencia))
        {
            return new(EstadoFirma.Bloqueado,
                Mensaje: $"Demasiados intentos con una clave equivocada. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos.");
        }

        var valida = !string.IsNullOrEmpty(c) && c.Length <= CertificadoParticipacion.MaximoClave
            && await repositorio.ClaveCorrectaAsync(r.Rol, licencia, c, ct).ConfigureAwait(false);
        if (!valida)
        {
            intentos.Fallo(licencia);
            return new(EstadoFirma.ClaveIncorrecta, Mensaje: r.Rol is RolResponsable.Coach or RolResponsable.CoachPareja
                ? "La clave no es la de la licencia de técnico de este coach."
                : "La clave no es la de la licencia de juez-árbitro.");
        }

        intentos.Acierto(licencia);
        return null;
    }

    private string Estado(ResponsableFila r) =>
        r.Rol != RolResponsable.CoachPareja && (r.FinInscripcion is not { } fin || fin > reloj.AhoraMadrid.DateTime) ? "inscripcion-abierta"
        : CertificadoParticipacion.FirmaAbierta(r.FechaInicio, reloj.AhoraMadrid.DateTime) ? "abierta"
        : "plazo-cerrado";

    private AutorizacionesResponsableDto Dto(ResponsableFila r) => new(
        Rol(r.Rol), r.Id, r.Rol == RolResponsable.Coach ? r.Hueco : null, r.IdTorneo, Texto.Requerido(r.Torneo), Texto.Limpio(r.Equipo),
        Texto.Requerido(r.Nombre), r.FechaInicio is { } a ? DateOnly.FromDateTime(a) : null, Estado(r), r.Firmado);

    private static string NoExiste(RolResponsable rol) => rol switch
    {
        RolResponsable.Capitan => "No hay ningún equipo inscrito con ese número.",
        RolResponsable.Coach => "Ese equipo no tiene ese coach.",
        RolResponsable.CoachPareja => "Esa inscripción no tiene coach.",
        _ => "No hay ningún juez-árbitro asignado con ese número.",
    };
}
