using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Equipo inscrito con su código de equipo (el código nunca sale de la API).</summary>
/// <param name="Codigo">Código del equipo que se mandó por email (<c>SFEP_Inscripciones_Equipos.Aleatorio</c>).</param>
/// <param name="FinInscripcion">Cierre de la inscripción del torneo (<c>FechaInscripcion</c>, hora de Madrid).</param>
/// <param name="ClaseEquipos">CLUBES, AUTONOMICA, PROVINCIAL…: si el equipo es de un club o de una federación.</param>
/// <param name="Copa">Si es de la Copa (por su número o el circuito COPA), que no se elimina desde la web.</param>
/// <param name="Email">Email del equipo (el que se puso al crearlo).</param>
/// <param name="EmailResponsable">Email del responsable del club que lo creó (su preinscripción).</param>
public sealed record InscripcionEquipoFila(
    int Id, int IdTorneo, string? Torneo, DateTime? FechaInicio, DateTime? FinInscripcion, string? Codigo, string? Genero,
    string? NombreEquipo, string? Club, string? Federacion, int? NumEquipo, string? ClaseEquipos, string? Capitan, bool Copa,
    IReadOnlyList<string> Jugadores, string? Email = null, string? EmailResponsable = null);

/// <summary>Club (o federación) preinscrito en un torneo por equipos (<c>SFEP_TorneosEquipos_Acesso</c>).</summary>
/// <param name="MandadoMail">Cuándo se le mandó la clave (la fecha, como la escribe la gestión); vacío si aún no.</param>
/// <param name="Federacion">La federación de la preinscripción (<c>IdFederacion</c>), para los torneos por federaciones.</param>
/// <param name="SinFinalizar">
/// La hizo el club en la web y no la pagó: está con <c>Borrado = 'S'</c> y el usuario de la web en <c>QuienMod</c> (las que
/// borra la gestión llevan el de quien las borra, y esas no se enseñan).
/// </param>
public sealed record ClubPreinscritoFila(
    string? Nombre, string? Comunidad, DateTime? Fecha, int? EquiposMasc, int? EquiposFem, int? EquiposMix, string? MandadoMail,
    string? Federacion = null, bool SinFinalizar = false);

/// <summary>Torneo por equipos con sus clubes preinscritos.</summary>
public sealed record ClubesPreinscritosDatos(
    int IdTorneo, string? Torneo, string? Visible, string? Modalidad, string? ClaseEquipos, IReadOnlyList<ClubPreinscritoFila> Clubes);

/// <summary>Inscripciones de equipos: leer una, darla de baja y los clubes preinscritos.</summary>
public interface IInscripcionesEquiposRepository
{
    /// <summary>El equipo inscrito (no eliminado) de un torneo no borrado; <c>null</c> si no existe.</summary>
    Task<InscripcionEquipoFila?> EquipoAsync(int id, CancellationToken ct);

    /// <summary>
    /// Lo da de baja como Camp_Equipos_Equipo_Intro.asp (<c>accion=eliminar</c>): el equipo y sus jugadores con
    /// <c>Borrado = 'S'</c>, <c>FechaMod</c> y <c>QuienMod = 48</c>. <c>false</c> si ya no estaba.
    /// </summary>
    Task<bool> EliminarAsync(int id, DateTime ahora, CancellationToken ct);

    /// <summary>
    /// Los clubes preinscritos (no borrados) y las solicitudes de la web sin pagar de un torneo no borrado; <c>null</c> si el
    /// torneo no existe.
    /// </summary>
    Task<ClubesPreinscritosDatos?> ClubesPreinscritosAsync(int idTorneo, CancellationToken ct);
}

/// <summary>
/// Códigos de equipo equivocados por equipo, aparte de las parejas (<see cref="IntentosCodigoInscripcion"/>) y de las
/// claves personales: mismo máximo y misma ventana.
/// </summary>
public sealed class IntentosCodigoEquipo(IReloj reloj)
{
    public IntentosClave Intentos { get; } = new(reloj);
}

/// <summary>
/// Eliminar un equipo inscrito: sustituye a la parte «Eliminar equipo» de Camp_Equipos_ModificarEquipo.asp +
/// Camp_Equipos_Equipo_Modificar.asp (y sus variantes de silla y selecciones) + Camp_Equipos_Equipo_Intro.asp. Solo hasta el
/// cierre de la inscripción y con el código de ese equipo. El ASP solo miraba el plazo en la página del código y no ponía
/// límite a los códigos equivocados; aquí se mira todo al eliminar y hay un máximo de códigos equivocados por equipo.
/// En la Copa (su propio proceso de inscripción) no se elimina desde la web, como en el ASP.
/// </summary>
public sealed class EliminacionEquipo(
    IInscripcionesEquiposRepository repositorio, IntentosCodigoEquipo intentos, IReloj reloj, IEnvioCorreo correo,
    OpcionesPreinscripcion opciones)
{
    /// <summary>Longitud máxima del código.</summary>
    public const int MaximoCodigo = 50;

    /// <summary>El equipo inscrito; <c>null</c> si no existe o ya se eliminó.</summary>
    public async Task<InscripcionEquipoDto?> EquipoAsync(int id, CancellationToken ct) =>
        id > 0 && await repositorio.EquipoAsync(id, ct).ConfigureAwait(false) is { } e ? Dto(e) : null;

    /// <summary>Elimina el equipo con su código.</summary>
    public async Task<RespuestaEliminacion> EliminarAsync(int id, EliminarInscripcionDto? peticion, CancellationToken ct)
    {
        var e = id > 0 ? await repositorio.EquipoAsync(id, ct).ConfigureAwait(false) : null;
        if (e is null)
        {
            return new(EstadoEliminacion.NoExiste, "No hay ningún equipo inscrito con ese número.");
        }

        if (e.Copa)
        {
            return new(EstadoEliminacion.Cerrada,
                "Los equipos de la Copa no se eliminan desde la web: ponte en contacto con la federación.", "copa");
        }

        if (!Abierta(e))
        {
            return new(EstadoEliminacion.Cerrada,
                "La inscripción del torneo ya está cerrada: el equipo ya no se puede eliminar. Ponte en contacto con la federación.",
                "inscripcion-cerrada");
        }

        var codigo = peticion?.Codigo?.Trim();
        if (string.IsNullOrEmpty(codigo) || codigo.Length > MaximoCodigo)
        {
            return new(EstadoEliminacion.DatosIncorrectos,
                "Escribe el código del equipo que mandamos por email al responsable del club y al capitán/a.");
        }

        if (intentos.Intentos.Bloqueada(id))
        {
            return new(EstadoEliminacion.Bloqueado,
                $"Demasiados intentos con un código equivocado. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos.");
        }

        if (!Igual(codigo, e.Codigo))
        {
            intentos.Intentos.Fallo(id);
            return new(EstadoEliminacion.CodigoIncorrecto, "El código no es el de este equipo.");
        }

        intentos.Intentos.Acierto(id);
        if (!await repositorio.EliminarAsync(id, reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false))
        {
            return new(EstadoEliminacion.NoExiste, "Este equipo ya estaba eliminado.");
        }

        await AvisarAsync(e, ct).ConfigureAwait(false);
        return new(EstadoEliminacion.Eliminada);
    }

    /// <summary>
    /// Avisa de la baja al email del equipo, con copia al responsable del club que lo creó (la web actual no avisaba). Si
    /// el correo falla, el equipo queda eliminado igual.
    /// </summary>
    private async Task AvisarAsync(InscripcionEquipoFila e, CancellationToken ct)
    {
        var equipo = Texto.Limpio(e.Email);
        var responsable = Texto.Limpio(e.EmailResponsable);
        var para = equipo ?? responsable;
        if (!correo.Configurado || para is null)
        {
            return;
        }

        var nombre = Nombre(e);
        var torneo = Texto.Limpio(e.Torneo) ?? $"Torneo {e.IdTorneo}";
        var genero = Genero(e.Genero);
        var cierre = e.FinInscripcion?.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
        var texto = new StringBuilder()
            .AppendLine(CultureInfo.InvariantCulture, $"El equipo {nombre}{(genero is null ? "" : $" ({genero.ToLowerInvariant()})")} se ha eliminado de {torneo} con su código de equipo.")
            .AppendLine("El equipo y sus jugadores/as ya no figuran en la inscripción.")
            .AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"Mientras siga abierta la inscripción{(cierre is null ? "" : $" (hasta el {cierre})")}, el club puede crear otro equipo con su clave.")
            .AppendLine("Si no habéis sido vosotros, escribid a la federación respondiendo a este correo.")
            .AppendLine()
            .AppendLine("Federación Española de Pádel")
            .ToString();
        var copia = responsable is not null && !string.Equals(responsable, para, StringComparison.OrdinalIgnoreCase) ? responsable : null;
        await correo.EnviarAsync(new CorreoSaliente(para, Texto.Limpio(opciones.EmailCompeticion), $"Equipo eliminado: {nombre} · {torneo}", texto, copia), ct)
            .ConfigureAwait(false);
    }

    /// <summary>Clubes preinscritos de un torneo; <c>null</c> si no existe o no es visible.</summary>
    public async Task<ClubesPreinscritosDto?> ClubesPreinscritosAsync(int idTorneo, CancellationToken ct)
    {
        if (idTorneo < 1 || await repositorio.ClubesPreinscritosAsync(idTorneo, ct).ConfigureAwait(false) is not { } d
            || Texto.Limpio(d.Visible)?.ToUpperInvariant() != "S")
        {
            return null;
        }

        // En los torneos por federaciones el nombre es el de la federación, como en el ASP (la gestión las da de alta sin
        // NombreClub); en los provinciales, una federación lleva varias: manda el nombre, si lo tiene.
        var federaciones = PorFederacion(d.ClaseEquipos);
        var autonomica = Texto.Limpio(d.ClaseEquipos)?.ToUpperInvariant() == "AUTONOMICA";
        var clubes = d.Clubes
            .Select(c => (Fila: c, Nombre: autonomica ? Texto.Limpio(c.Federacion) ?? Texto.Limpio(c.Nombre)
                : Texto.Limpio(c.Nombre) ?? (federaciones ? Texto.Limpio(c.Federacion) : null)))
            .Where(c => c.Nombre is not null)
            .Select(c => new ClubPreinscritoDto(
                c.Nombre!, Texto.Limpio(c.Fila.Comunidad), c.Fila.Fecha is { } f ? DateOnly.FromDateTime(f) : null,
                Math.Max(c.Fila.EquiposMasc ?? 0, 0), Math.Max(c.Fila.EquiposFem ?? 0, 0), Math.Max(c.Fila.EquiposMix ?? 0, 0),
                Enviado(c.Fila.MandadoMail),
                c.Fila.SinFinalizar ? "sin-finalizar" : Enviado(c.Fila.MandadoMail) ? "codigo-enviado" : "en-verificacion"))
            .OrderBy(c => c.Comunidad ?? "￿", StringComparer.CurrentCulture).ThenBy(c => c.Nombre, StringComparer.CurrentCulture)
            .ThenBy(c => c.Fecha)   // un club puede tener varias solicitudes
            .ToList();
        return new(idTorneo, Texto.Requerido(d.Torneo), Texto.Limpio(d.Modalidad)?.ToUpperInvariant(), federaciones, clubes);
    }

    /// <summary>
    /// Si ya se ha mandado la clave: la gestión (Torneos_AccesoEquipos_MandarMail.asp) escribe en <c>MandadoMail</c> la fecha
    /// del envío y Camp_Equipos_Clubes.asp da por enviado todo lo que no esté vacío.
    /// </summary>
    private static bool Enviado(string? mandadoMail) => Texto.Limpio(mandadoMail) is { } m && !string.Equals(m, "N", StringComparison.OrdinalIgnoreCase);


    private bool Abierta(InscripcionEquipoFila e) => e.FinInscripcion is { } fin && reloj.AhoraMadrid.DateTime < fin;

    internal static bool PorFederacion(string? clase) => Texto.Limpio(clase)?.ToUpperInvariant() is "AUTONOMICA" or "PROVINCIAL";

    /// <summary>Mismo código, sin distinguir mayúsculas ni espacios a los lados, en tiempo constante.</summary>
    internal static bool Igual(string escrito, string? guardado) =>
        !string.IsNullOrWhiteSpace(guardado) && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(escrito.ToUpperInvariant()), Encoding.UTF8.GetBytes(guardado.Trim().ToUpperInvariant()));

    /// <summary>
    /// Como Camp_Equipos_ModificarEquipo.asp: el nombre propio del equipo o, si no tiene, el de su club (o federación, en las
    /// ligas autonómicas o provinciales) con « - Equipo N» si tiene número.
    /// </summary>
    private static string Nombre(InscripcionEquipoFila e) => NombreEquipo(e.Id, e.NombreEquipo, e.ClaseEquipos, e.Club, e.Federacion, e.NumEquipo);

    internal static string NombreEquipo(int id, string? propio, string? clase, string? club, string? federacion, int? numEquipo)
    {
        if (Texto.Limpio(propio) is { } nombre)
        {
            return nombre;
        }

        var baseNombre = Texto.Limpio(PorFederacion(clase) ? federacion ?? club : club ?? federacion) ?? $"Equipo {id}";
        return numEquipo is > 0 ? $"{baseNombre} - Equipo {numEquipo}" : baseNombre;
    }

    internal static string? Genero(string? g) => Texto.Limpio(g)?.ToUpperInvariant() switch
    {
        "M" => "Masculino",
        "F" => "Femenino",
        "X" => "Mixto",
        _ => null,
    };

    private InscripcionEquipoDto Dto(InscripcionEquipoFila e) =>
        new(e.Id, e.IdTorneo, Texto.Requerido(e.Torneo), e.FechaInicio is { } f ? DateOnly.FromDateTime(f) : null, e.FinInscripcion,
            Abierta(e), Nombre(e), Genero(e.Genero), Texto.Limpio(e.Capitan),
            Abierta(e) ? [] : [.. e.Jugadores.Select(Texto.Limpio).OfType<string>()], !e.Copa, JugadoresOcultos: Abierta(e));
}
