using System.Globalization;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Jugador/a que ya está en el equipo.</summary>
/// <param name="Opcion">Selección: su opción (<c>ObsSelecciones</c>).</param>
public sealed record JugadorEquipoActualFila(int Licencia, string? Nombre, string? Apellido1, string? Apellido2, string? Categoria, decimal? Puntos, string? Opcion = null)
{
    public string NombreCompleto => string.Join(' ', new[] { Nombre, Apellido1, Apellido2 }.Select(Texto.Limpio).OfType<string>());
}

/// <summary>Técnico/a del equipo (<c>Coach</c>…<c>Coach5</c>) con su nombre.</summary>
public sealed record TecnicoEquipoFila(int Licencia, string? Nombre);

/// <summary>Equipo inscrito con todo lo que hace falta para modificarlo (Camp_Equipos_Equipo_Modificar.asp).</summary>
/// <param name="Equipo">El club (<c>IdClub</c>) o la federación del equipo (<c>SFEP_Inscripciones_Equipos.Equipo</c>).</param>
/// <param name="ComunidadFederacion">Comunidad de la federación del equipo, si es de una federación.</param>
/// <param name="OtroProceso">Formulario propio en la web actual. Las selecciones ya no (<paramref name="Modalidad"/>).</param>
/// <param name="Silla">Circuito de silla de ruedas: sus jugadores/as van con la licencia de silla (Camp_Equipos_EquipoSilla_Modificar.asp).</param>
/// <param name="EmailResponsable">Email del responsable del club que hizo la preinscripción (copia del resguardo).</param>
/// <param name="Modalidad">Modalidad del torneo (<c>ModalidadTorneo</c>): SEL_ABS, SEL_MEN y SEL_VET son selecciones (<see cref="SeleccionEquipo"/>).</param>
/// <param name="CopaDatos">Copa: su federación, club y categoría; <c>null</c> fuera de la Copa.</param>
/// <param name="Modalidad">Modalidad del torneo (<c>ModalidadTorneo</c>): SEL_ABS, SEL_MEN y SEL_VET son selecciones (<see cref="SeleccionEquipo"/>).</param>
public sealed record EquipoEdicionFila(
    int Id, int IdTorneo, string? Torneo, DateTime? FinInscripcion, string? Codigo, string? Genero, string? NombreEquipo,
    string? Club, string? Federacion, int? NumEquipo, string? ClaseEquipos, bool Copa, bool OtroProceso, string? Empresas,
    string? TecnicoCapitan, string? Equipo, int? ComunidadFederacion, int? IdAcceso, string? TipoLicenciaCapitan,
    int? LicenciaCapitan, string? Capitan, string? Telefono, string? Email, string? Observaciones,
    IReadOnlyList<TecnicoEquipoFila> Tecnicos, IReadOnlyList<JugadorEquipoActualFila> Jugadores, IReadOnlyList<DesgloseEquipoFila> Desglose,
    string? EmailResponsable, bool Silla = false, string? Modalidad = null, CopaEquipoFila? CopaDatos = null);

/// <summary>Cuota de un equipo recién creado y el enlace de la web para pagarla con tarjeta.</summary>
public sealed record CuotaEquipo(decimal Importe, string Enlace);

/// <summary>Jugador/a que se da de alta en el equipo, con los datos de su ficha (como el INSERT de Camp_Equipos_Equipo_Intro.asp).</summary>
public sealed record JugadorNuevoFila(
    int Licencia, string? Nombre, string? Apellido1, string? Apellido2, string? Nacionalidad, string? Dni, DateTime? FechaNac,
    string? Telefono, string? Email, decimal Puntos, string? Categoria, string? Genero);

/// <summary>Cambios ya comprobados de un equipo.</summary>
/// <param name="PorClubes">Torneo de clubes: se recalculan los puntos del equipo y se renumeran los del club.</param>
/// <param name="JugadoresPuntuan">Cuántos jugadores suman puntos para el equipo.</param>
/// <param name="Tecnicos">Las 5 licencias de técnico (0 si no hay).</param>
/// <param name="Quitar">Licencias de los jugadores que se dan de baja.</param>
/// <param name="Selecciones">Selección: la opción y la categoría de juego de cada jugador/a que queda en el equipo.</param>
/// <param name="Copa">Copa: el club, la federación, la categoría y el nombre del equipo.</param>
public sealed record GuardadoEquipo(
    int Id, int IdTorneo, string? Equipo, string? Genero, bool PorClubes, int JugadoresPuntuan, DateTime Ahora,
    string TipoLicenciaCapitan, int LicenciaCapitan, string Capitan, string Telefono, string Email, string? Observaciones,
    IReadOnlyList<int> Tecnicos, IReadOnlyList<int> Quitar, IReadOnlyList<JugadorNuevoFila> Nuevos, int? IdAcceso,
    IReadOnlyList<JugadorSeleccionFila>? Selecciones = null, CopaGuardado? Copa = null);

/// <summary>Leer un equipo para modificarlo, comprobar licencias y guardar los cambios.</summary>
public interface IModificacionEquiposRepository
{
    /// <summary>El equipo inscrito (no eliminado) de un torneo no borrado; <c>null</c> si no existe.</summary>
    Task<EquipoEdicionFila?> EquipoAsync(int id, CancellationToken ct);

    /// <summary>Las licencias J, T y A (de cualquier año) de esos números, con su ficha y si están renovadas en <paramref name="anio"/>.</summary>
    Task<IReadOnlyList<LicenciaPersonaFila>> LicenciasAsync(IReadOnlyCollection<int> licencias, int anio, CancellationToken ct);

    /// <summary>
    /// La ficha y la licencia de jugador de cada uno, para comprobar si puede entrar en el equipo. En silla, por la licencia de silla
    /// y con sus puntos del ranking de silla.
    /// </summary>
    Task<IReadOnlyList<FichaJugadorFila>> JugadoresAsync(
        int idEquipo, int idTorneo, IReadOnlyCollection<int> licencias, int anio, bool silla, CancellationToken ct);

    /// <summary>
    /// Selecciones (datoobsSel.asp): de cada licencia, en cuántos de esos años ha tenido licencia de jugador tramitada por esa
    /// federación. Las que no tienen ninguna no salen.
    /// </summary>
    Task<IReadOnlyDictionary<int, int>> AniosLicenciaAsync(IReadOnlyCollection<int> licencias, int federacion, IReadOnlyList<int> anios, CancellationToken ct);

    /// <summary>Copa (Camp_Equipos_Copa_Nuevo.asp): los clubes renovados de esa comunidad, por nombre.</summary>
    Task<IReadOnlyList<ClubCopaFila>> ClubesCopaAsync(int comunidad, CancellationToken ct);

    /// <summary>Guarda los cambios en una transacción; <c>false</c> si el equipo ya no está.</summary>
    Task<bool> GuardarAsync(GuardadoEquipo cambios, CancellationToken ct);
}

/// <summary>Estado de un acceso a un equipo con su código.</summary>
public enum EstadoAccesoEquipo
{
    /// <summary>Correcto (200).</summary>
    Correcto,

    /// <summary>No existe ese equipo, o ya se eliminó (404).</summary>
    NoExiste,

    /// <summary>Inscripción cerrada, Copa o formulario propio (409, con <c>motivo</c>).</summary>
    Cerrada,

    /// <summary>Falta el código o los datos no se entienden (400).</summary>
    DatosIncorrectos,

    /// <summary>El código no es el de ese equipo (403).</summary>
    CodigoIncorrecto,

    /// <summary>Demasiados códigos equivocados (429).</summary>
    Bloqueado,
}

/// <summary>Respuesta de un acceso a un equipo con su código.</summary>
public sealed record RespuestaAccesoEquipo<T>(EstadoAccesoEquipo Estado, T? Valor = default, string? Mensaje = null, string? Motivo = null)
    where T : class;

/// <summary>
/// Modificar un equipo inscrito con su código: sustituye a Camp_Equipos_Equipo_Modificar.asp + Camp_Equipos_Equipo_Intro.asp
/// (<c>accion=modificar</c>) y sus ayudantes (datoobs, datocategoria, datotecnicoobs, datocapitanobs). Solo hasta el cierre
/// de la inscripción y con el código de ese equipo, con el mismo límite de códigos equivocados que al eliminarlo.
/// Diferencias con el ASP: todo se comprueba en el servidor (el ASP se fiaba del «OK» que mandaba el navegador), los
/// jugadores que siguen no se borran y vuelven a dar de alta (conservan sus puntos y sus autorizaciones firmadas) y el
/// resguardo sale por el correo configurado de la API, sin copias ocultas.
/// </summary>
public sealed partial class ModificacionEquipo(
    IModificacionEquiposRepository repositorio, IntentosCodigoEquipo intentos, IEnvioCorreo correo, EmailCapitan capitanes, IReloj reloj)
{
    /// <summary>Longitudes máximas.</summary>
    public const int MaximoTelefono = 30, MaximoEmail = 200, MaximoObservaciones = 1000;

    /// <summary>Los datos del equipo para modificarlo, con su código.</summary>
    public async Task<RespuestaAccesoEquipo<EquipoEdicionDto>> EdicionAsync(int id, string? codigo, CancellationToken ct)
    {
        var (e, fallo) = await AccesoAsync<EquipoEdicionDto>(id, codigo, ct).ConfigureAwait(false);
        if (e is null)
        {
            return fallo!;
        }

        var d = ReglasEquipo.Desglose(e.Desglose);
        var tecnicoCapitan = CapitanEsTecnico(e);
        return new(EstadoAccesoEquipo.Correcto, new EquipoEdicionDto(
            e.Id, e.IdTorneo, Texto.Requerido(e.Torneo), Nombre(e), EliminacionEquipo.Genero(e.Genero), e.FinInscripcion, tecnicoCapitan,
            new(tecnicoCapitan ? "T" : Texto.Limpio(e.TipoLicenciaCapitan)?.ToUpperInvariant(), e.LicenciaCapitan is > 0 ? e.LicenciaCapitan : null,
                Texto.Limpio(e.Capitan)),
            Texto.Limpio(e.Telefono), Texto.Limpio(e.Email), Texto.Limpio(e.Observaciones),
            [.. e.Tecnicos.Where(t => t.Licencia > 0).Select(t => new PersonaEquipoDto(t.Licencia, Texto.Limpio(t.Nombre)))],
            [.. e.Jugadores.Select(j => new JugadorEquipoEdicionDto(j.Licencia, j.NombreCompleto, Texto.Limpio(j.Categoria), j.Puntos, Texto.Limpio(j.Opcion)))],
            d.Minimo, d.Maximo, e.Silla, SeleccionEquipo.De(e.Modalidad, reloj.AhoraMadrid.Year),
            e.CopaDatos is { } copa ? await CopaAsync(copa, e.NombreEquipo, ct).ConfigureAwait(false) : null));
    }

    /// <summary>Comprueba los cambios y, si todo está bien (y no es solo comprobar), los guarda y manda el resguardo.</summary>
    public async Task<RespuestaAccesoEquipo<ResultadoModificacionEquipoDto>> ModificarAsync(int id, ModificarEquipoDto? peticion, CancellationToken ct)
    {
        var (e, fallo) = await AccesoAsync<ResultadoModificacionEquipoDto>(id, peticion?.Codigo, ct).ConfigureAwait(false);
        if (e is null)
        {
            return fallo!;
        }

        var (resultado, cambios) = await ComprobarAsync(e, peticion!, ct).ConfigureAwait(false);
        if (cambios is null || peticion!.SoloComprobar)
        {
            return new(EstadoAccesoEquipo.Correcto, resultado);
        }

        // Antes de guardar: si la consulta falla, no se queda el equipo cambiado y el capitán/a sin el código.
        var emailCapitan = await EmailCapitanAsync(cambios, ct).ConfigureAwait(false);
        if (!await repositorio.GuardarAsync(cambios, ct).ConfigureAwait(false))
        {
            return new(EstadoAccesoEquipo.NoExiste, Mensaje: "Este equipo ya no está inscrito.");
        }

        if (cambios.Copa is { } copa)
        {
            e = e with { NombreEquipo = copa.NombreEquipo };   // el resguardo, con el nombre nuevo
        }

        var enviado = await MandarResguardoAsync(e, cambios, resultado, emailCapitan, nuevo: false, ct).ConfigureAwait(false);
        return new(EstadoAccesoEquipo.Correcto, resultado with { Guardado = true, CorreoEnviado = enviado });
    }

    /// <summary>El email de la licencia del capitán/a, si lo tiene.</summary>
    internal async Task<string?> EmailCapitanAsync(GuardadoEquipo g, CancellationToken ct) =>
        (await capitanes.BuscarAsync(g.TipoLicenciaCapitan, g.LicenciaCapitan, g.Capitan, ct).ConfigureAwait(false))?.Email;

    /// <summary>
    /// Manda el resguardo con el código al equipo, al responsable del club y al capitán/a; <c>false</c> si no se ha podido. Con
    /// <paramref name="cuota"/>, también el importe y el enlace para pagarla con tarjeta.
    /// </summary>
    internal async Task<bool> MandarResguardoAsync(
        EquipoEdicionFila e, GuardadoEquipo g, ResultadoModificacionEquipoDto r, string? emailCapitan, bool nuevo, CancellationToken ct,
        CuotaEquipo? cuota = null)
    {
        if (!correo.Configurado)
        {
            return false;
        }

        var resguardo = Resguardo(e, g, r.Jugadores, r.Tecnicos, nuevo, cuota, r.Avisos);
        var enviado = await correo.EnviarAsync(resguardo, ct).ConfigureAwait(false);
        // También al email de la licencia del capitán/a: el del equipo suele ser el del responsable del club.
        if (enviado && emailCapitan is not null && !new[] { g.Email, Texto.Limpio(e.EmailResponsable) }.Contains(emailCapitan, StringComparer.OrdinalIgnoreCase))
        {
            await correo.EnviarAsync(resguardo with { Para = emailCapitan, Copia = null }, ct).ConfigureAwait(false);
        }
        return enviado;
    }

    /// <summary>
    /// Comprueba los datos de un equipo, ya inscrito o nuevo (<c>Id = 0</c>, sin jugadores). Si todo está bien devuelve también
    /// lo que hay que guardar.
    /// </summary>
    internal async Task<(ResultadoModificacionEquipoDto Resultado, GuardadoEquipo? Cambios)> ComprobarAsync(
        EquipoEdicionFila e, ModificarEquipoDto p, CancellationToken ct)
    {
        var ahora = reloj.AhoraMadrid.DateTime;
        var anio = ahora.Year;
        var d = ReglasEquipo.Desglose(e.Desglose);
        var maximo = Math.Min(d.Maximo ?? ReglasEquipo.MaximoFormulario, ReglasEquipo.MaximoFormulario);
        List<string> errores = [];
        List<string> avisos = [];

        var telefono = Texto.Limpio(p.Telefono);
        if (telefono is null || telefono.Length > MaximoTelefono || !TelefonoValido().IsMatch(telefono))
        {
            errores.Add("Escribe un teléfono de contacto válido.");
        }

        var email = Texto.Limpio(p.Email);
        if (email is null || email.Length > MaximoEmail || !EmailValido(email))
        {
            errores.Add("Escribe un email de contacto válido.");
        }

        var observaciones = Texto.Limpio(p.Observaciones);
        if (observaciones?.Length > MaximoObservaciones)
        {
            errores.Add($"Las observaciones no pueden pasar de {MaximoObservaciones} caracteres.");
        }

        // Capitán/a y técnicos/as.
        var tecnicoCapitan = CapitanEsTecnico(e);
        var tipoCapitan = tecnicoCapitan ? "T" : Texto.Limpio(p.TipoLicenciaCapitan)?.ToUpperInvariant();
        var tecnicos = (p.Tecnicos ?? []).Where(t => t != 0).ToList();
        if (tecnicos.Any(t => t < 0) || tecnicos.Count != tecnicos.Distinct().Count())
        {
            errores.Add("Revisa las licencias de los técnicos/as: hay alguna repetida o no válida.");
        }

        if (tecnicos.Count > ReglasEquipo.MaximoTecnicos)
        {
            errores.Add($"Como máximo {ReglasEquipo.MaximoTecnicos} técnicos/as por equipo.");
        }

        var personas = await repositorio.LicenciasAsync(
            [.. tecnicos.Where(t => t > 0).Append(p.LicenciaCapitan ?? 0).Where(l => l > 0).Distinct()], anio, ct).ConfigureAwait(false);
        LicenciaPersonaFila? Persona(int licencia, string? tipo) =>
            personas.FirstOrDefault(x => x.Licencia == licencia && string.Equals(Texto.Limpio(x.Tipo), tipo, StringComparison.OrdinalIgnoreCase));

        ComprobacionPersonaDto capitan;
        if (tipoCapitan is not ("J" or "T" or "A"))
        {
            capitan = new(p.LicenciaCapitan, null, "Elige el tipo de licencia del capitán/a.");
        }
        else if (p.LicenciaCapitan is not > 0)
        {
            capitan = new(null, null, "Escribe la licencia del capitán/a.");
        }
        else
        {
            var l = Persona(p.LicenciaCapitan.Value, tipoCapitan);
            capitan = new(p.LicenciaCapitan, Texto.Limpio(l?.Nombre), ReglasEquipo.ErrorPersona(l, tecnicoCapitan));
        }

        List<ComprobacionPersonaDto> comprobadosTecnicos = [.. tecnicos.Where(t => t > 0).Distinct().Select(t =>
        {
            var l = Persona(t, "T");
            return new ComprobacionPersonaDto(t, Texto.Limpio(l?.Nombre), ReglasEquipo.ErrorPersona(l, tecnico: true));
        })];

        // Jugadores/as: los que siguen no se vuelven a comprobar (ya los aceptó la inscripción); los nuevos, con las reglas
        // de datoobs.asp.
        var licencias = (p.Jugadores ?? []).ToList();
        if (licencias.Any(l => l <= 0))
        {
            errores.Add("Hay alguna licencia de jugador/a que no es un número válido.");
        }

        if (licencias.Count != licencias.Distinct().Count())
        {
            errores.Add("Hay algún jugador/a repetido.");
        }

        licencias = [.. licencias.Where(l => l > 0).Distinct()];
        if (licencias.Count > maximo)
        {
            errores.Add($"Como máximo {maximo} jugadores/as por equipo.");
        }

        var actuales = e.Jugadores.GroupBy(j => j.Licencia).ToDictionary(g => g.Key, g => g.First());
        var nuevas = licencias.Where(l => !actuales.ContainsKey(l)).ToList();
        var fichas = nuevas.Count == 0 ? []
            : (await repositorio.JugadoresAsync(e.Id, e.IdTorneo, nuevas, anio, e.Silla, ct).ConfigureAwait(false))
                .GroupBy(f => f.Licencia).ToDictionary(g => g.Key, g => g.First());
        var empresas = Texto.Limpio(e.Empresas)?.ToUpperInvariant() == "S";
        List<ComprobacionJugadorDto> jugadores = [];
        List<JugadorNuevoFila> altas = [];
        foreach (var l in licencias)
        {
            if (actuales.TryGetValue(l, out var j))
            {
                jugadores.Add(new(l, j.NombreCompleto, Texto.Limpio(j.Categoria), j.Puntos, null, Nuevo: false));
                continue;
            }

            // En silla no hay categoría ni club que mirar (datoobssilla.asp) y los puntos son los del ranking de silla; en el
            // resto, como la actual, los nuevos entran con 0 puntos.
            var f = fichas.GetValueOrDefault(l);
            var categoria = e.Silla ? null : ReglasEquipo.Categoria(f?.FechaNac, f?.CategoriaMenores, anio);
            var error = ReglasEquipo.ErrorJugador(f, anio, e.Genero, d, e.Silla ? null : e.ClaseEquipos, e.Equipo, e.ComunidadFederacion, empresas, e.CopaDatos?.Federacion);
            var puntos = e.Silla ? f?.Puntos ?? 0 : 0;
            jugadores.Add(new(l, f?.NombreCompleto is { Length: > 0 } n ? n : null, categoria, puntos, error, Nuevo: true));
            if (f is not null && error is null)
            {
                altas.Add(new(l, f.Nombre, f.Apellido1, f.Apellido2, f.Nacionalidad, f.Dni, f.FechaNac, f.Movil, f.Email, puntos, categoria,
                    Texto.Limpio(e.Genero)?.ToUpperInvariant()));
            }
        }

        var selecciones = await ComprobarSeleccionAsync(e, p, actuales, jugadores, avisos, anio, ct).ConfigureAwait(false);
        var copa = await ComprobarCopaAsync(e, p, errores, ct).ConfigureAwait(false);

        if (d.Minimo is { } minimo && licencias.Count < minimo)
        {
            avisos.Add($"Para participar, el equipo tiene que tener al menos {minimo} jugadores/as (ahora {licencias.Count}). Puedes completarlo hasta el cierre de la inscripción; si entonces no llega, el equipo se cancela y pasa a eliminados.");
        }

        var valido = errores.Count == 0 && capitan.Error is null && comprobadosTecnicos.All(t => t.Error is null) && jugadores.All(x => x.Error is null);
        var resultado = new ResultadoModificacionEquipoDto(false, valido, capitan, comprobadosTecnicos, jugadores, errores, avisos, false);
        return (resultado, !valido ? null : new GuardadoEquipo(
            e.Id, e.IdTorneo, copa?.Club ?? Texto.Limpio(e.Equipo), Texto.Limpio(e.Genero)?.ToUpperInvariant(),
            copa is null && e.CopaDatos is null && Texto.Limpio(e.ClaseEquipos)?.ToUpperInvariant() == "CLUBES", d.Puntuan > 0 ? d.Puntuan : 1000, ahora,
            tipoCapitan!, capitan.Licencia!.Value, capitan.Nombre ?? string.Empty, telefono!, email!, observaciones,
            [.. comprobadosTecnicos.Select(t => t.Licencia!.Value).Concat(Enumerable.Repeat(0, ReglasEquipo.MaximoTecnicos)).Take(ReglasEquipo.MaximoTecnicos)],
            [.. actuales.Keys.Where(l => !licencias.Contains(l))], altas, e.IdAcceso, selecciones, copa));
    }

    private async Task<(EquipoEdicionFila? Equipo, RespuestaAccesoEquipo<T>? Fallo)> AccesoAsync<T>(int id, string? codigo, CancellationToken ct)
        where T : class
    {
        var e = id > 0 ? await repositorio.EquipoAsync(id, ct).ConfigureAwait(false) : null;
        if (e is null)
        {
            return (null, new(EstadoAccesoEquipo.NoExiste, Mensaje: "No hay ningún equipo inscrito con ese número."));
        }

        // Un equipo de la Copa sin federación (Grupo2) no se puede comprobar: no se sabe de qué clubes puede ser.
        if (e.Copa && e.CopaDatos is null)
        {
            return (null, new(EstadoAccesoEquipo.Cerrada,
                Mensaje: "Este equipo de la Copa no tiene federación: ponte en contacto con la FEP para modificarlo.", Motivo: "copa"));
        }

        if (e.OtroProceso)
        {
            return (null, new(EstadoAccesoEquipo.Cerrada,
                Mensaje: "Los equipos de este torneo se modifican desde la web actual.", Motivo: "otro-proceso"));
        }

        if (!(e.FinInscripcion is { } fin && reloj.AhoraMadrid.DateTime < fin))
        {
            return (null, new(EstadoAccesoEquipo.Cerrada,
                Mensaje: "La inscripción del torneo ya está cerrada: el equipo ya no se puede modificar. Ponte en contacto con la federación.",
                Motivo: "inscripcion-cerrada"));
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

    private static bool CapitanEsTecnico(EquipoEdicionFila e) => Texto.Limpio(e.TecnicoCapitan)?.ToUpperInvariant() == "S"
        || SeleccionEquipo.De(e.Modalidad, 0) is not null;   // la actual pide al capitán/a de una selección su licencia de técnico (datotecnico.asp)

    private static string Nombre(EquipoEdicionFila e) =>
        EliminacionEquipo.NombreEquipo(e.Id, e.NombreEquipo, e.ClaseEquipos, e.Club, e.Federacion, e.NumEquipo);

    private static bool EmailValido(string email) =>
        MailAddress.TryCreate(email, out var m) && m.Address == email && email.Contains('.', StringComparison.Ordinal);

    [GeneratedRegex(@"^\+?[0-9][0-9 ().-]{5,29}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex TelefonoValido();

    /// <summary>
    /// Resguardo como el de Camp_Equipos_Equipo_Intro.asp: código del equipo, capitán/a, técnicos y jugadores, al email del
    /// equipo con copia al responsable del club.
    /// </summary>
    private static CorreoSaliente Resguardo(
        EquipoEdicionFila e, GuardadoEquipo g, IReadOnlyList<ComprobacionJugadorDto> jugadores, IReadOnlyList<ComprobacionPersonaDto> tecnicos,
        bool nuevo, CuotaEquipo? cuota = null, IReadOnlyList<string>? avisos = null)
    {
        static string Linea(string? s) => (s ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();
        var inv = CultureInfo.InvariantCulture;
        var torneo = Linea(Texto.Limpio(e.Torneo) ?? "el torneo");
        var t = new StringBuilder()
            .AppendLine(inv, $"Resguardo de la inscripción del equipo {Linea(Nombre(e))}")
            .AppendLine(inv, $"Torneo: {torneo}")
            .AppendLine(inv, $"Código del equipo: {Linea(e.Codigo)}")
            .AppendLine("Guarda este código: con él se puede modificar o eliminar el equipo hasta el cierre de la inscripción y poner las alineaciones de los partidos.")
            .AppendLine()
            .AppendLine(inv, $"Capitán/a: {Linea(g.Capitan)} (licencia {g.LicenciaCapitan.ToString(inv)})")
            .AppendLine(inv, $"Teléfono: {Linea(g.Telefono)}")
            .AppendLine(inv, $"Email: {Linea(g.Email)}");
        if (tecnicos.Count > 0)
        {
            t.AppendLine().AppendLine("Técnicos/as:");
            foreach (var x in tecnicos)
            {
                t.AppendLine(inv, $"  - {Linea(x.Nombre)} (licencia {x.Licencia?.ToString(inv)})");
            }
        }

        t.AppendLine().AppendLine(inv, $"Jugadores/as ({jugadores.Count.ToString(inv)}):");
        foreach (var (x, i) in jugadores.Select((x, i) => (x, i + 1)))
        {
            t.AppendLine(inv, $"  {i.ToString(inv)}. {Linea(x.Nombre)} (licencia {x.Licencia.ToString(inv)}){(x.Categoria is { } c ? " · " + Linea(c) : string.Empty)}");
        }

        // Lo que falta para participar (p. ej. jugadores/as por debajo del mínimo), que también se ve en pantalla.
        foreach (var aviso in avisos ?? [])
        {
            t.AppendLine().AppendLine(inv, $"Aviso: {Linea(aviso)}");
        }

        if (cuota is not null)
        {
            t.AppendLine().AppendLine(CultureInfo.GetCultureInfo("es-ES"), $"Cuota del equipo: {cuota.Importe:0.##} €. Puedes pagarla con tarjeta en {cuota.Enlace}");
        }

        t.AppendLine().AppendLine(inv, $"{(nuevo ? "Inscrito" : "Modificado")} el {g.Ahora.ToString("dd/MM/yyyy 'a las' HH:mm", inv)}.")
            .AppendLine().AppendLine("Federación Española de Pádel");
        var copia = Texto.Limpio(e.EmailResponsable);
        return new CorreoSaliente(g.Email, null, "Resguardo inscripción Equipo: " + torneo, t.ToString(),
            copia is not null && !string.Equals(copia, g.Email, StringComparison.OrdinalIgnoreCase) ? copia : null);
    }
}
