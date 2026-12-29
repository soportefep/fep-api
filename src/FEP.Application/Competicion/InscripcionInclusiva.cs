using System.Globalization;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using FEP.Application.Comun;
using FEP.Application.Contenidos;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Ficha de quien se apunta en silla, buscada por su DNI o por su nombre y su fecha de nacimiento.</summary>
/// <param name="Licencia">Su licencia de jugador/a; 0 si no la tiene.</param>
/// <param name="Sancionada">Con una inhabilitación nacional vigente.</param>
public sealed record FichaInclusivaFila(
    int IdFicha, string? Dni, string? Nombre, string? Apellido1, string? Apellido2, DateTime? FechaNac, int Licencia, bool Sancionada = false);

/// <summary>Licencia pendiente que se crea a quien no la tiene y, si tampoco la hay, su ficha.</summary>
/// <param name="IdFicha">Su ficha, si ya la hay.</param>
public sealed record AltaLicenciaInclusiva(int? IdFicha, int Anio, int Comunidad, string Genero, bool Menor);

/// <summary>Lo que se guarda en <c>SFEP_Inscripciones</c>: en silla es el jugador/a 1 y, si no, el 2; el otro queda sin licencia.</summary>
/// <param name="Licencia">0 si hay que crearla (<paramref name="Alta"/>).</param>
/// <param name="Sufijo">Número aleatorio del final del código de inscripción.</param>
public sealed record NuevaInscripcionInclusiva(
    int IdTorneo, bool Silla, int Licencia, string Dni, string Nombre, string Apellido1, string? Apellido2, DateOnly FechaNacimiento,
    string? Movil, string? Email, decimal Puntos, string Categoria, int Sufijo, DateTime Ahora, AltaLicenciaInclusiva? Alta = null);

/// <summary>Inscripción guardada.</summary>
/// <param name="Id">0 si no se ha guardado: ya estaba en el torneo, o su ficha o su licencia se han creado mientras tanto.</param>
public sealed record InscripcionInclusivaGuardada(int Id, string Codigo);

/// <summary>Inscripción en los torneos del circuito inclusivo.</summary>
public interface IInscripcionInclusivaRepository
{
    /// <summary>Comunidades autónomas.</summary>
    Task<IReadOnlyList<ComunidadInclusivoDto>> ComunidadesAsync(CancellationToken ct);

    /// <summary>Fichas con ese DNI (sin mirar guiones, puntos, espacios ni ceros de delante) o con ese nombre y esa fecha de nacimiento.</summary>
    Task<IReadOnlyList<FichaInclusivaFila>> FichasAsync(string dni, string nombre, string apellido1, string? apellido2, DateOnly fechaNacimiento, CancellationToken ct);

    /// <summary>Si está entre los primeros del ranking de la FEP, que no pueden jugar como federados/as.</summary>
    Task<bool> EntreLosPrimerosAsync(int licencia, CancellationToken ct);

    /// <summary>Guarda la inscripción, que cuenta desde ese momento, y antes la ficha y la licencia si hay que crearlas.</summary>
    Task<InscripcionInclusivaGuardada> GuardarAsync(NuevaInscripcionInclusiva n, CancellationToken ct);
}

/// <summary>Resultado de inscribirse.</summary>
public sealed record RespuestaInclusiva(EstadoAltaInscripcion Estado, InscripcionInclusivaDto? Valor = null, string? Mensaje = null, string? Motivo = null);

/// <summary>
/// Inscripción en un torneo del circuito inclusivo: sustituye a Camp_Parejas_Inclusivo.asp (formulario) y
/// Camp_Parejas_Inclusivo_intro.asp (alta). Como allí, se apunta una persona cada vez, «en silla» o «federado/a», no se cobra
/// y a quien va en silla y no está en la FEP se le crean la ficha y una licencia de 0 €, pendiente de tramitar, en la
/// federación de su comunidad. A diferencia del ASP: el DNI se compara sin guiones ni espacios (creaba otra ficha), nadie se
/// apunta dos veces, la fecha de nacimiento tiene que ser la de la ficha, el género se pregunta (ponía siempre «M»), no se
/// para si la comunidad no tiene club «Independiente» y la licencia es la del año del torneo.
/// </summary>
public sealed class InscripcionInclusiva(
    IInscripcionInclusivaRepository repositorio, IAltaInscripcionesRepository inscripciones, IEnvioCorreo correo, IHtmlSeguro html,
    IReloj reloj)
{
    /// <summary>«En silla» en <see cref="InscribirInclusivoDto.Tipo"/>.</summary>
    public const string Silla = "silla";

    /// <summary>«Federado/a» en <see cref="InscribirInclusivoDto.Tipo"/>.</summary>
    public const string Federado = "federado";

    private const string YaInscrito = "Ya está inscrito/a en este torneo.";

    /// <summary>Datos del formulario; <c>null</c> si el torneo no existe o no es visible.</summary>
    public async Task<FormularioInclusivoDto?> FormularioAsync(int idTorneo, CancellationToken ct)
    {
        if (await TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t)
        {
            return null;
        }

        var motivo = Motivo(t);
        return new(idTorneo, Nombre(t), t.FinInscripcion, motivo is null, motivo, Html(t.InfoInscripcion), Html(t.InfFormulario),
            motivo is null ? await repositorio.ComunidadesAsync(ct).ConfigureAwait(false) : []);
    }

    /// <summary>De quién es una licencia, para verlo al escribirla; <c>null</c> si el torneo no existe o no está abierto.</summary>
    public async Task<NombreLicenciaDto?> NombreAsync(int idTorneo, int licencia, CancellationToken ct)
    {
        if (licencia < 1 || await TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t || Motivo(t) is not null)
        {
            return null;
        }

        return await inscripciones.JugadorAsync(licencia, Anio(t), ct).ConfigureAwait(false) is { } f
            ? new(true, NombreCompleto(f.Nombre, f.Apellido1, f.Apellido2))
            : new(false, null, Anio: Anio(t));
    }

    /// <summary>Comprueba a la persona y la inscribe.</summary>
    public async Task<RespuestaInclusiva> InscribirAsync(int idTorneo, InscribirInclusivoDto? p, CancellationToken ct)
    {
        if (await TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t)
        {
            return new(EstadoAltaInscripcion.NoExiste, Mensaje: "No hay ningún torneo con ese número.");
        }

        if (Motivo(t) is { } motivo)
        {
            return new(EstadoAltaInscripcion.NoDisponible, Mensaje: motivo switch
            {
                TorneoCancelado.Motivo => TorneoCancelado.SinInscripciones,
                "cerrada" => "La inscripción de este torneo está cerrada.",
                _ => "Este torneo no es del circuito inclusivo.",
            }, Motivo: motivo);
        }

        var tipo = Texto.Limpio(p?.Tipo)?.ToLowerInvariant();
        if (p is null || tipo is not (Silla or Federado))
        {
            return Mal("Elige si te inscribes como jugador/a en silla de ruedas o como jugador/a federado/a.");
        }

        if (!p.AceptaPrivacidad)
        {
            return Mal("Tienes que aceptar la política de privacidad.");
        }

        var dni = Dni(p.Dni);
        if (dni.Length < 5)
        {
            return Mal("Escribe el DNI o NIE.");
        }

        var hoy = DateOnly.FromDateTime(reloj.AhoraMadrid.DateTime);
        if (p.FechaNacimiento is not { } nacimiento || nacimiento.Year < 1900 || nacimiento >= hoy)
        {
            return Mal("Escribe la fecha de nacimiento.");
        }

        if (Campo(p.Email, 150) is { } e && !EmailValido(e))
        {
            return Mal("El email no es válido.");
        }

        // Como el ASP, en la categoría absoluta mixta; si el torneo la llama de otra manera, en la mixta que tenga.
        var mixtas = (await inscripciones.DesglosesAsync(idTorneo, ct).ConfigureAwait(false)).Where(d => Es(d.Genero, "X")).ToList();
        var desglose = mixtas.Find(d => Es(d.Tipo, AltaInscripcionPareja.Categoria)) ?? mixtas.Find(d => Si(d.Visible)) ?? mixtas.FirstOrDefault();
        var (nueva, error) = tipo == Silla
            ? await EnSillaAsync(t, p, dni, nacimiento, ct).ConfigureAwait(false)
            : await FederadoAsync(t, p, dni, nacimiento, desglose, ct).ConfigureAwait(false);
        if (nueva is null)
        {
            return Mal(error!);
        }

        if (nueva.Licencia > 0 && await inscripciones.YaInscritoAsync(idTorneo, nueva.Licencia, "X", ct).ConfigureAwait(false))
        {
            return Mal(YaInscrito);
        }

        nueva = nueva with
        {
            Categoria = Texto.Limpio(desglose?.Tipo) ?? AltaInscripcionPareja.Categoria,
            Puntos = nueva.Licencia > 0 && desglose?.RankingSorteo is > 0 and var ranking
                ? await inscripciones.PuntosAsync(nueva.Licencia, t.IdFederacion, ranking, ct).ConfigureAwait(false) : 0,
        };
        var guardada = await repositorio.GuardarAsync(nueva, ct).ConfigureAwait(false);
        if (guardada.Id < 1)
        {
            return Mal(YaInscrito);
        }

        var jugador = NombreCompleto(nueva.Nombre, nueva.Apellido1, nueva.Apellido2);
        return new(EstadoAltaInscripcion.Creada, new InscripcionInclusivaDto(guardada.Id, idTorneo, Nombre(t), jugador,
            nueva.Alta is not null, await ResguardoAsync(Nombre(t), jugador, nueva, ct).ConfigureAwait(false)));
    }

    private const string Incidencia = "Tiene una incidencia en un torneo anterior. Ponte en contacto con tu federación para aclararlo.";

    /// <summary>En silla: por su DNI, con la licencia que tenga en la FEP (el ASP no miraba de qué año era) o con una nueva.</summary>
    private async Task<(NuevaInscripcionInclusiva? Nueva, string? Error)> EnSillaAsync(
        TorneoAltaFila t, InscribirInclusivoDto p, string dni, DateOnly nacimiento, CancellationToken ct)
    {
        if (Campo(p.Nombre, 50) is not { } nombre || Campo(p.Apellido1, 50) is not { } apellido1)
        {
            return (null, "Escribe el nombre y el primer apellido.");
        }

        var apellido2 = Campo(p.Apellido2, 50);
        var genero = Texto.Limpio(p.Genero)?.ToUpperInvariant();
        if (genero is not ("M" or "F"))
        {
            return (null, "Elige el género.");
        }

        if (p.IdComunidad is not > 0 || !(await repositorio.ComunidadesAsync(ct).ConfigureAwait(false)).Any(c => c.Id == p.IdComunidad))
        {
            return (null, "Elige la comunidad autónoma.");
        }

        var fichas = await repositorio.FichasAsync(dni, nombre, apellido1, apellido2, nacimiento, ct).ConfigureAwait(false);
        var suya = fichas.Where(f => Texto.MismoDni(f.Dni, dni)).OrderByDescending(f => f.Licencia > 0).ThenBy(f => f.IdFicha).FirstOrDefault();
        // La letra solo se exige para crear la ficha: en la FEP hay fichas con pasaporte o con el DNI mal apuntado.
        if (suya is null && !MiClub.MiClub.DniONie(dni))
        {
            return (null, "El DNI o NIE no es correcto: revisa los números y la letra.");
        }

        if (suya is null && fichas.Count > 0)
        {
            return (null, "En la FEP ya hay una ficha con ese nombre y esa fecha de nacimiento y otro DNI. Escribe a competicion@padelfederacion.es para revisarlo.");
        }

        if (suya is not null && (suya.FechaNac is not { } f1 || DateOnly.FromDateTime(f1) != nacimiento))
        {
            return (null, "La fecha de nacimiento no coincide con la de la ficha que la FEP tiene con ese DNI.");
        }

        // Por su ficha: puede no tener licencia todavía.
        if (fichas.Any(f => f.Sancionada && Texto.MismoDni(f.Dni, dni)))
        {
            return (null, Incidencia);
        }

        var menor = nacimiento.AddYears(18) > DateOnly.FromDateTime(reloj.AhoraMadrid.DateTime);
        return (Nueva(t, p, true, suya?.Licencia ?? 0, dni, Texto.Limpio(suya?.Nombre) ?? nombre, Texto.Limpio(suya?.Apellido1) ?? apellido1,
            suya is null ? apellido2 : Texto.Limpio(suya.Apellido2), nacimiento,
            suya is { Licencia: > 0 } ? null : new(suya?.IdFicha, Anio(t), p.IdComunidad!.Value, genero, menor)), null);
    }

    /// <summary>Federado/a: licencia tramitada del año del torneo, su DNI y su fecha, y las restricciones del torneo.</summary>
    private async Task<(NuevaInscripcionInclusiva? Nueva, string? Error)> FederadoAsync(
        TorneoAltaFila t, InscribirInclusivoDto p, string dni, DateOnly nacimiento, DesgloseAltaFila? d, CancellationToken ct)
    {
        if (p.Licencia is not > 0)
        {
            return (null, "Escribe el número de licencia.");
        }

        if (await inscripciones.JugadorAsync(p.Licencia.Value, Anio(t), ct).ConfigureAwait(false) is not { } f)
        {
            return (null, $"No encontramos esa licencia de jugador/a de {Anio(t).ToString(CultureInfo.InvariantCulture)} en la FEP. Comprueba el número y que esté renovada para ese año. Si no, ponte en contacto con la FEP o con tu federación autonómica.");
        }

        if (Dni(f.Dni).Length == 0 || f.FechaNac is not { } nacido)
        {
            return (null, "En la FEP no tenemos su DNI o su fecha de nacimiento para comprobar la inscripción. Ponte en contacto con la FEP.");
        }

        if (DateOnly.FromDateTime(nacido) != nacimiento)
        {
            return (null, "La fecha de nacimiento no coincide con la de su ficha en la FEP.");
        }

        if (!Texto.MismoDni(f.Dni, dni))
        {
            return (null, "El DNI no coincide con el de su ficha en la FEP.");
        }

        if (Es(f.Tramitado, "N"))
        {
            return (null, $"Tenemos una incidencia en la renovación de su licencia de {Anio(t).ToString(CultureInfo.InvariantCulture)}. Ponte en contacto con tu federación autonómica.");
        }

        if (await inscripciones.SancionadoAsync(f.Licencia, ct).ConfigureAwait(false))
        {
            return (null, Incidencia);
        }

        if (d is not null && Restriccion(f, d) is { } error)
        {
            return (null, error);
        }

        return await repositorio.EntreLosPrimerosAsync(f.Licencia, ct).ConfigureAwait(false)
            ? (null, "No cumple las restricciones de ranking del torneo.")
            : (Nueva(t, p, false, f.Licencia, Texto.Limpio(f.Dni)!, Texto.Requerido(f.Nombre), Texto.Requerido(f.Apellido1), Texto.Limpio(f.Apellido2), nacimiento, null), null);
    }

    /// <summary>Las del ASP: nacionalidad, comunidad y provincia del club y provincia de residencia.</summary>
    private static string? Restriccion(JugadorAltaFila f, DesgloseAltaFila d)
    {
        var sinClub = Texto.Limpio(f.ClubLicencia) is null;
        return (Es(d.Comunitarios, "N") && Si(f.Comunitario)) || (Es(d.Residentes, "N") && Si(f.Residente))
                || (Es(d.Extranjeros, "N") && Es(f.Espanol, "N") && Es(f.Comunitario, "N") && Es(f.Residente, "N"))
                ? "No cumple las restricciones de nacionalidad del torneo. Ponte en contacto con tu federación para aclararlo."
            : d.ClubAutonomia is > 0 and var ca && (sinClub || f.ClubComunidad != ca) ? "El club de su licencia no es de la comunidad autónoma que admite el torneo."
            : d.ResidenciaProvincia is > 0 and var rp && f.Provincia != rp ? "Su provincia de residencia no es la que admite el torneo."
            : d.ClubProvincia is > 0 and var cp && (sinClub || f.ClubProvincia != cp) ? "El club de su licencia no es de la provincia que admite el torneo."
            : null;
    }

    private NuevaInscripcionInclusiva Nueva(TorneoAltaFila t, InscribirInclusivoDto p, bool silla, int licencia, string dni, string nombre,
        string apellido1, string? apellido2, DateOnly nacimiento, AltaLicenciaInclusiva? alta) =>
        new(t.IdTorneo, silla, licencia, dni, nombre, apellido1, apellido2, nacimiento, Campo(p.Movil, 30), Campo(p.Email, 150), 0,
            AltaInscripcionPareja.Categoria, RandomNumberGenerator.GetInt32(1000, 10_000), reloj.AhoraMadrid.DateTime, alta);

    /// <summary>El resguardo, sin código: como no se cobra en la web, para eliminarla se llama a la FEP.</summary>
    private async Task<bool> ResguardoAsync(string torneo, string jugador, NuevaInscripcionInclusiva n, CancellationToken ct)
    {
        if (n.Email is null || !correo.Configurado)
        {
            return false;
        }

        var inv = CultureInfo.InvariantCulture;
        var texto = new StringBuilder()
            .AppendLine(inv, $"Inscripción en el torneo {torneo}")
            .AppendLine()
            .AppendLine(inv, $"Jugador/a: {jugador}")
            .AppendLine()
            .AppendLine("Para eliminar o cambiar la inscripción, llama a la federación: 91 510 34 00.");

        return await correo.EnviarAsync(new CorreoSaliente(n.Email, null, $"Resguardo inscripción Torneo {torneo}", texto.ToString()), ct).ConfigureAwait(false);
    }

    private async Task<TorneoAltaFila?> TorneoAsync(int idTorneo, CancellationToken ct) =>
        idTorneo > 0 && await inscripciones.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is { } t && Si(t.Visible) ? t : null;

    /// <summary>Por qué no se puede inscribir ahora (<c>null</c> si se puede). Camp_Parejas.asp mandaba aquí los de <c>Circuito = 'INCLUSIVO'</c>.</summary>
    private string? Motivo(TorneoAltaFila t) =>
        !Es(t.Circuito, "INCLUSIVO") || !Es(t.TipoTorneo, "PAREJAS") ? "no-inclusivo"
        : TorneoCancelado.Es(t.Torneo) ? TorneoCancelado.Motivo
        : t.FinInscripcion is not { } fin || reloj.AhoraMadrid.DateTime >= fin ? "cerrada"
        : null;

    private int Anio(TorneoAltaFila t) => t.Anio is > 2000 ? t.Anio.Value : reloj.AhoraMadrid.Year;

    private static string Nombre(TorneoAltaFila t) => Texto.Limpio(t.Torneo) ?? "Torneo";

    private static RespuestaInclusiva Mal(string mensaje) => new(EstadoAltaInscripcion.DatosIncorrectos, Mensaje: mensaje);

    private string? Html(string? valor) => html.Sanear(valor) is { } h && Texto.Limpio(Regex.Replace(h, "<[^>]*>|&nbsp;", " ")) is not null ? h : null;

    private static bool Si(string? valor) => Es(valor, "S");

    private static bool Es(string? valor, string esperado) => string.Equals(Texto.Limpio(valor), esperado, StringComparison.OrdinalIgnoreCase);

    private static string NombreCompleto(params string?[] partes) => string.Join(' ', partes.Select(Texto.Limpio).OfType<string>());

    /// <summary>DNI/NIE sin espacios, guiones ni puntos, en mayúsculas.</summary>
    private static string Dni(string? valor) => new string([.. (valor ?? "").Where(char.IsLetterOrDigit)]).ToUpperInvariant();

    private static string? Campo(string? valor, int maximo) =>
        Texto.Limpio(valor) is { } v ? (v.Length > maximo ? v[..maximo] : v).Replace('\r', ' ').Replace('\n', ' ') : null;

    private static bool EmailValido(string email) =>
        MailAddress.TryCreate(email, out var m) && m.Address == email && email.Contains('.', StringComparison.Ordinal);
}
