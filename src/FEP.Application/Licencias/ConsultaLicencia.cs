using System.Globalization;
using FEP.Application.Competicion;
using FEP.Application.Comun;
using FEP.Application.Rankings;
using FEP.Contracts.Licencias;

namespace FEP.Application.Licencias;

/// <summary>Ficha de la persona (<c>SFEP_Fichas</c>), sin su clave.</summary>
public sealed record FichaPersonaFila(
    int IdFicha, int? LicenciaJugador, string? Dni, string? Nombre, string? Apellido1, string? Apellido2, string? Genero, DateTime? FechaNac,
    string? Domicilio, string? Cp, string? Localidad, string? Provincia, string? Comunidad, string? Telefono, string? Movil, string? Email,
    string? EnvioEmail, string? Foto, string? Fp, string? FormaPago, string? Cuenta);

/// <summary>Última licencia de un tipo (<c>SFEP_Licencia</c>, año ≤ el actual).</summary>
/// <param name="TorneoNac">Torneo por equipos en el que ya ha jugado este año con su club nacional.</param>
public sealed record LicenciaTipoFila(
    string Tipo, int Numero, int? Anio, string? Tramitado, int? Federacion, string? NombreFederacion, string? Abreviatura, string? Categoria,
    string? ClubAutonomico, string? ClubNacional, string? TorneoNac, string? TipoTecnico, string? Prelicencia, string? IdClubNacional = null);

/// <summary>Lo que ha hecho este año con su club nacional.</summary>
/// <param name="EnEquipo">Ha jugado o aportado puntos con un equipo en un campeonato de España, esté ya fijado en su licencia o no.</param>
/// <param name="UltimoCambio">Última vez que pasó de un club a otro; elegir el primero no cuenta.</param>
public sealed record UsoClubFila(bool EnEquipo, DateTime? UltimoCambio);

/// <summary>Sanción de una ficha (<c>SFEP_Sanciones</c>).</summary>
public sealed record SancionFila(DateTime? Fecha, string? Torneo, string? Sancion, string? Nacional, string? Provincial);

/// <summary>Inscripción por parejas en un torneo que no ha terminado.</summary>
public sealed record InscripcionFichaFila(
    int IdTorneo, string? Torneo, string? Categoria, DateTime? Inicio, DateTime? Fin, DateTime? FinInscripcion);

/// <summary>Torneo jugado: el mejor nivel (1 = primera) y la mejor ronda (0 = campeón).</summary>
public sealed record TorneoJugadoFila(int IdTorneo, string? Torneo, DateTime? Fin, string? Categoria, int? Nivel, int? Avance);

/// <summary>Lo que se cambia de la ficha; lo que va a <c>null</c> no se toca.</summary>
public sealed record CambiosFicha(string? Clave, bool? Comunicaciones, ClubAltaFila? ClubNacional);

/// <summary>Lectura y cambios de «Consultar tu licencia» (todo con parámetros).</summary>
public interface IConsultaLicenciaRepository
{
    /// <summary>La ficha que tiene esa licencia (de jugador, técnico, árbitro o silla) y esa clave, o <c>null</c>.</summary>
    Task<int?> AccesoAsync(int licencia, string clave, CancellationToken ct);

    Task<FichaPersonaFila?> FichaAsync(int idFicha, CancellationToken ct);

    /// <summary>La última licencia de cada tipo hasta ese año.</summary>
    Task<IReadOnlyList<LicenciaTipoFila>> LicenciasAsync(int idFicha, int anio, CancellationToken ct);

    Task<IReadOnlyList<SancionFila>> SancionesAsync(int idFicha, CancellationToken ct);

    /// <summary>Inscripciones en torneos que acaban ese día o después.</summary>
    Task<IReadOnlyList<InscripcionFichaFila>> InscripcionesAsync(int licenciaJugador, DateOnly desde, CancellationToken ct);

    Task<IReadOnlyList<TorneoJugadoFila>> HistoricoAsync(int licenciaJugador, int maximo, CancellationToken ct);

    Task<UsoClubFila> UsoClubAsync(int idFicha, int anio, CancellationToken ct);

    /// <summary>Todos los clubes renovados que no están de baja, sin los «independiente».</summary>
    Task<IReadOnlyList<ClubAltaFila>> ClubesAsync(CancellationToken ct);

    /// <summary>
    /// Guarda los cambios y los apunta en el historial, todo o nada. <c>false</c> si el club nacional ya no se puede cambiar.
    /// </summary>
    Task<bool> GuardarAsync(int idFicha, int anio, CambiosFicha cambios, CancellationToken ct);
}

/// <summary>Cómo ha ido la consulta o el cambio.</summary>
public enum EstadoConsultaLicencia
{
    /// <summary>Hecha (200).</summary>
    Hecha,

    /// <summary>Faltan datos o no valen (400).</summary>
    DatosIncorrectos,

    /// <summary>La licencia o la clave no son correctas (401).</summary>
    ClaveIncorrecta,

    /// <summary>El club nacional no se puede cambiar (409).</summary>
    NoSePuede,

    /// <summary>Demasiadas claves equivocadas para esa licencia (429).</summary>
    Bloqueada,
}

public sealed record RespuestaConsultaLicencia(EstadoConsultaLicencia Estado, FichaLicenciaDto? Valor = null, string? Mensaje = null);

/// <summary>
/// «Consultar tu licencia»: con el número de licencia y la clave personal se ve la ficha y se cambian la clave, el envío de
/// comunicaciones y el club de competición nacional. Sustituye a Licencias_TuLicencia.asp, Licencias_TuLicenciaOk.asp y
/// Licencias_TuLicenciaAct.asp. Allí solo se podían cambiar esos tres datos (el resto lo lleva la federación de la licencia).
/// A diferencia del ASP: no hay cookie con el número de ficha (cada petición lleva la clave), la clave nunca sale de la BD, la
/// cuenta va oculta y los fallos bloquean la licencia (<see cref="IntentosClave"/>).
/// </summary>
public sealed class ConsultaLicencia(IConsultaLicenciaRepository repositorio, IntentosClave intentos, OpcionesAltaLicencias opciones, IReloj reloj)
{
    /// <summary>Longitud de la clave nueva. El acceso de la web actual no deja escribir más de 10.</summary>
    public const int MinimoClave = 8;
    public const int MaximoClave = 10;
    public const int MaximoHistorico = 100;

    /// <summary>Licencias que no son anuales: sin carné (lista de Licencias_TuLicenciaOk.asp).</summary>
    private static readonly HashSet<string> NoAnuales = new(StringComparer.OrdinalIgnoreCase)
    {
        "CIRCUITO RIOJANO", "LICENCIA LIGA", "LIGA EQUIPOS", "OCASIONAL", "PLATA", "RECREATIVA", "TRIMESTRAL", "SEMESTRAL",
    };

    private static readonly string[] Niveles =
        ["Primera", "Segunda", "Tercera", "Cuarta", "Quinta", "Sexta", "Séptima", "Octava", "Novena", "Décima", "Undécima"];

    private static readonly string[] Rondas =
        ["Campeón/a", "Finalista", "Semifinalista", "Cuartos", "Octavos", "Dieciseisavos", "Treintaidosavos", "64avos", "128avos"];

    private int Anio => reloj.HoyMadrid.Year;

    /// <summary>La ficha, con la licencia y la clave.</summary>
    public async Task<RespuestaConsultaLicencia> ConsultarAsync(AccesoLicenciaDto? a, CancellationToken ct)
    {
        var (id, fallo) = await AccederAsync(a?.Licencia, a?.Clave, ct).ConfigureAwait(false);
        return fallo ?? await FichaAsync(id, ct).ConfigureAwait(false);
    }

    /// <summary>Guarda los cambios y devuelve la ficha como ha quedado.</summary>
    public async Task<RespuestaConsultaLicencia> CambiarAsync(CambiarFichaLicenciaDto? d, CancellationToken ct)
    {
        var (id, fallo) = await AccederAsync(d?.Licencia, d?.Clave, ct).ConfigureAwait(false);
        if (fallo is not null)
        {
            return fallo;
        }

        var nueva = string.IsNullOrEmpty(d!.ClaveNueva) ? null : d.ClaveNueva;
        var idClub = Texto.Limpio(d.IdClubNacional);
        if (nueva is null && d.RecibeComunicaciones is null && idClub is null)
        {
            return Mal("No has cambiado nada.");
        }

        if (nueva is not null && (nueva.Length is < MinimoClave or > MaximoClave || !nueva.All(char.IsAsciiLetterOrDigit)))
        {
            return Mal($"La clave nueva tiene que tener entre {MinimoClave} y {MaximoClave} letras (sin tildes ni eñes) o números.");
        }

        ClubAltaFila? club = null;
        if (idClub is not null)
        {
            var jugador = Jugador(await repositorio.LicenciasAsync(id, Anio, ct).ConfigureAwait(false));
            if (await MotivoClubAsync(id, jugador, ct).ConfigureAwait(false) is { } motivo)
            {
                return new(EstadoConsultaLicencia.NoSePuede, Mensaje: motivo);
            }

            if (idClub == Texto.Limpio(jugador?.IdClubNacional))
            {
                return Mal("Ese ya es tu club de competición nacional.");
            }

            club = (await repositorio.ClubesAsync(ct).ConfigureAwait(false)).FirstOrDefault(c => c.IdClub == idClub);
            if (club is null)
            {
                return Mal("Elige un club de la lista.");
            }
        }

        if (!await repositorio.GuardarAsync(id, Anio, new CambiosFicha(nueva, d.RecibeComunicaciones, club), ct).ConfigureAwait(false))
        {
            return new(EstadoConsultaLicencia.NoSePuede, Mensaje: "El club de competición nacional ya no se puede cambiar.");
        }

        return await FichaAsync(id, ct).ConfigureAwait(false);
    }

    private static RespuestaConsultaLicencia Mal(string mensaje) => new(EstadoConsultaLicencia.DatosIncorrectos, Mensaje: mensaje);

    private async Task<(int IdFicha, RespuestaConsultaLicencia? Fallo)> AccederAsync(int? licencia, string? escrita, CancellationToken ct)
    {
        var clave = Texto.Limpio(escrita);
        if (licencia is not > 0 || clave is null || clave.Length > 100)
        {
            return (0, Mal("Escribe tu número de licencia y tu clave personal."));
        }

        if (intentos.Bloqueada(licencia.Value))
        {
            return (0, new(EstadoConsultaLicencia.Bloqueada,
                Mensaje: $"Demasiados intentos con una clave equivocada. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos."));
        }

        if (await repositorio.AccesoAsync(licencia.Value, clave, ct).ConfigureAwait(false) is not { } id)
        {
            intentos.Fallo(licencia.Value);
            return (0, ClaveIncorrecta());
        }

        intentos.Acierto(licencia.Value);
        return (id, null);
    }

    private static RespuestaConsultaLicencia ClaveIncorrecta() =>
        new(EstadoConsultaLicencia.ClaveIncorrecta, Mensaje: "El número de licencia o la clave personal no son correctos.");

    private async Task<RespuestaConsultaLicencia> FichaAsync(int id, CancellationToken ct)
    {
        if (await repositorio.FichaAsync(id, ct).ConfigureAwait(false) is not { } f)
        {
            return ClaveIncorrecta();
        }

        var licencias = await repositorio.LicenciasAsync(id, Anio, ct).ConfigureAwait(false);
        var sanciones = await repositorio.SancionesAsync(id, ct).ConfigureAwait(false);
        IReadOnlyList<InscripcionFichaFila> inscripciones = [];
        IReadOnlyList<TorneoJugadoFila> historico = [];
        if (f.LicenciaJugador is > 0 and var numero)
        {
            inscripciones = await repositorio.InscripcionesAsync(numero, reloj.HoyMadrid, ct).ConfigureAwait(false);
            historico = await repositorio.HistoricoAsync(numero, MaximoHistorico, ct).ConfigureAwait(false);
        }

        var jugador = Jugador(licencias);
        ClubNacionalDto? clubNacional = null;
        if (jugador is not null)
        {
            var motivo = await MotivoClubAsync(id, jugador, ct).ConfigureAwait(false);
            var actual = Texto.Limpio(jugador.IdClubNacional);
            IReadOnlyList<ClubAltaFila> clubes = motivo is null ? await repositorio.ClubesAsync(ct).ConfigureAwait(false) : [];
            clubNacional = new(Texto.Limpio(jugador.ClubNacional), motivo is null, motivo,
                [.. clubes.Where(c => c.IdClub != actual).Select(c => new ClubAltaDto(c.IdClub, Texto.Requerido(c.Club), Texto.Limpio(c.Localidad)))]);
        }

        return new(EstadoConsultaLicencia.Hecha, new FichaLicenciaDto(
            string.Join(' ', new[] { f.Nombre, f.Apellido1, f.Apellido2 }.Select(Texto.Limpio).OfType<string>()),
            Anio,
            f.LicenciaJugador is { } l ? FotosJugador.De(l, f.Foto) : null,
            new DatosFichaDto(Texto.Limpio(f.Dni), Texto.Limpio(f.Nombre), Texto.Limpio(f.Apellido1), Texto.Limpio(f.Apellido2), Texto.Limpio(f.Genero),
                Dia(f.FechaNac), Texto.Limpio(f.Domicilio), Texto.Limpio(f.Cp), Texto.Limpio(f.Localidad), Texto.Limpio(f.Provincia),
                Texto.Limpio(f.Comunidad), Texto.Limpio(f.Telefono), Texto.Limpio(f.Movil), Texto.Limpio(f.Email), Texto.Limpio(f.FormaPago),
                Es(f.Fp, "D") ? CuentaOculta(f.Cuenta) : null),
            [.. licencias.OrderBy(x => "JTAS".IndexOf(x.Tipo, StringComparison.Ordinal)).Select(Licencia)],
            Es(f.EnvioEmail, "S"),
            clubNacional,
            Carne(jugador),
            [.. sanciones.Select(s => new SancionFichaDto(Dia(s.Fecha), Texto.Limpio(s.Torneo), Texto.Limpio(s.Sancion), Es(s.Nacional, "S"), Es(s.Provincial, "S")))],
            [.. inscripciones.Select(i => new InscripcionFichaDto(i.IdTorneo, Texto.Requerido(i.Torneo), Texto.Limpio(i.Categoria), Dia(i.Inicio), Dia(i.Fin),
                i.FinInscripcion, EstadoInscripcion(i)))],
            [.. historico.Select(t => new TorneoJugadoDto(t.IdTorneo, Texto.Requerido(t.Torneo), Dia(t.Fin), Texto.Limpio(t.Categoria), Nivel(t.Nivel),
                t.Avance is >= 0 and var a && a < Rondas.Length ? Rondas[a] : null))]));
    }

    private LicenciaFichaDto Licencia(LicenciaTipoFila l) => new(
        l.Tipo, l.Numero, l.Anio, Tramitada(l), Texto.Limpio(l.NombreFederacion),
        l.Tipo == "J" ? Texto.Limpio(l.Categoria) : null,
        l.Tipo == "J" ? Texto.Limpio(l.ClubAutonomico) : null,
        l.Tipo == "T" ? (Es(l.TipoTecnico, "MON") ? "Monitor" : "Entrenador") : null,
        l.Tipo is "T" or "A" ? Es(l.Prelicencia, "S") : null);

    private static LicenciaTipoFila? Jugador(IReadOnlyList<LicenciaTipoFila> licencias) => licencias.FirstOrDefault(l => l.Tipo == "J");

    private bool Tramitada(LicenciaTipoFila l) => l.Anio == Anio && Es(l.Tramitado, "S");

    /// <summary>
    /// Por qué no se puede cambiar el club nacional; <c>null</c> si se puede. Artículo 3.5.3.1 del Reglamento Técnico General (2026 y
    /// 2027): quien juega o aporta puntos con un equipo queda ligado a él todo el año natural, y solo se admite un cambio al año. Que el
    /// club sea de otra comunidad no se impide: el reglamento lo trata aparte (2.3.2.6, cambio de autonomía) y en la BD hay casos válidos.
    /// </summary>
    private async Task<string?> MotivoClubAsync(int id, LicenciaTipoFila? l, CancellationToken ct)
    {
        if (l is null || !Tramitada(l))
        {
            return "El club de competición nacional solo se puede cambiar con la licencia de jugador de este año tramitada.";
        }

        var uso = Texto.Limpio(l.TorneoNac) is null or "0"
            ? await repositorio.UsoClubAsync(id, Anio, ct).ConfigureAwait(false)
            : new(true, null);
        if (uso.EnEquipo)
        {
            return string.Create(CultureInfo.InvariantCulture,
                $"Este año ya has jugado o aportado puntos con un equipo en un campeonato de España: quedas ligado/a a ese club hasta el 31 de diciembre de {Anio}.");
        }

        return uso.UltimoCambio is { } cambio && Texto.Limpio(l.ClubNacional) is not null
            ? string.Create(CultureInfo.InvariantCulture,
                $"Ya cambiaste de club el {cambio:dd/MM/yyyy} y solo se permite un cambio al año. Podrás volver a cambiarlo en {Anio + 1}.")
            : null;
    }

    private CarneLicenciaDto Carne(LicenciaTipoFila? l)
    {
        var motivo = l is null ? "El carné es para las licencias de jugador."
            : !Tramitada(l) ? string.Create(CultureInfo.InvariantCulture, $"Podrás descargarlo cuando tu licencia de {Anio} esté tramitada.")
            : NoAnuales.Contains(Texto.Requerido(l.Categoria)) ? "El carné solo se puede descargar con una licencia anual."
            : null;
        return motivo is not null
            ? new(false, motivo, null, null, null)
            : new(true, null, l!.Numero, new DateOnly(Anio, 12, 31),
                l.Federacion == opciones.FederacionGestionada ? "ESPAÑOLA" : Texto.Limpio(l.Abreviatura) ?? Texto.Limpio(l.NombreFederacion));
    }

    private string EstadoInscripcion(InscripcionFichaFila i) =>
        i.FinInscripcion is { } fin && fin > reloj.AhoraMadrid.DateTime ? "abierta"
        : Dia(i.Inicio) is { } inicio && inicio <= reloj.HoyMadrid ? "en-juego"
        : "cerrada";

    private static string? Nivel(int? nivel) => nivel switch
    {
        >= 1 and <= 11 => Niveles[nivel.Value - 1],
        21 => "Previa",
        31 => "Preprevia",
        201 or 301 or 401 or 501 => string.Create(CultureInfo.InvariantCulture, $"Previa {nivel / 100}.ª"),
        _ => null,
    };

    /// <summary>Solo las cuatro últimas cifras de la cuenta.</summary>
    private static string? CuentaOculta(string? cuenta) =>
        Texto.Limpio(cuenta) is { Length: >= 10 } limpia ? "•••• " + limpia[^4..] : null;

    private static bool Es(string? valor, string esperado) => string.Equals(Texto.Limpio(valor), esperado, StringComparison.OrdinalIgnoreCase);

    private static DateOnly? Dia(DateTime? fecha) => fecha is { Year: > 1900 } f ? DateOnly.FromDateTime(f) : null;
}
