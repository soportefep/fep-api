using System.Globalization;
using System.Security.Cryptography;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Desglose del torneo de un género (<c>SFEP_Torneos_Desglose</c>, visible y no borrado).</summary>
public sealed record DesgloseGeneroFila(string? Genero, DesgloseEquipoFila Desglose);

/// <summary>Equipos de un género que el club preinscribió (en todas sus solicitudes con el código enviado) y que ya ha creado.</summary>
public sealed record CupoGeneroFila(string Genero, int Preinscritos, int Creados);

/// <summary>El torneo y la preinscripción con la que se crea un equipo.</summary>
/// <param name="OtroProceso">Las ligas con formulario propio: se crean en la web actual. Las selecciones ya no (<paramref name="Modalidad"/>).</param>
/// <param name="Silla">Circuito de silla de ruedas: jugadores/as con la licencia de silla (Camp_Equipos_SillaNuevo.asp).</param>
/// <param name="Equipo">A nombre de quién va el equipo: el club (<c>IdClub</c>) en los torneos de clubes o la federación en el resto. En la Copa, la federación de la clave: el club lo elige ella.</param>
/// <param name="DniResponsable">DNI de quien hizo la preinscripción (el ASP lo guarda en <c>Quien</c>).</param>
/// <param name="Modalidad">Modalidad del torneo: SEL_ABS, SEL_MEN y SEL_VET son selecciones (<see cref="SeleccionEquipo"/>).</param>
/// <param name="Cupos">Cuántos equipos puede crear de cada género; <c>null</c> si alguna solicitud no dice cuántos (sin límite).</param>
/// <param name="ClaveEnviada">Si la FEP ya ha mandado la clave («Código enviado»).</param>
public sealed record TorneoEquipoNuevoFila(
    string? Torneo, DateTime? FinInscripcion, string? ClaseEquipos, bool Copa, bool OtroProceso, string? Empresas, string? TecnicoCapitan,
    string? Equipo, string? Club, string? Federacion, int? ComunidadFederacion, string? DniResponsable, string? EmailResponsable,
    IReadOnlyList<DesgloseGeneroFila> Desglose, IReadOnlyList<CupoGeneroFila>? Cupos = null, bool ClaveEnviada = true, bool Silla = false,
    string? Modalidad = null);

/// <summary>Equipo nuevo ya comprobado: sus datos (con <c>Id = 0</c>), quién lo crea y el final de su código.</summary>
/// <param name="Maximo">Cuántos equipos de ese género puede tener el club; <c>null</c> sin límite. Se vuelve a mirar al guardar.</param>
public sealed record EquipoNuevo(GuardadoEquipo Datos, string? DniResponsable, int Aleatorio, int? Maximo = null);

/// <summary>El equipo que se ha creado.</summary>
public sealed record EquipoCreadoFila(int Id, string Codigo, int? NumEquipo);

/// <summary>Leer lo que hace falta para crear un equipo y crearlo.</summary>
public interface ICreacionEquiposRepository
{
    /// <summary>El torneo con los datos de esa preinscripción; <c>null</c> si alguno de los dos no existe.</summary>
    Task<TorneoEquipoNuevoFila?> TorneoAsync(int idTorneo, int idAcceso, CancellationToken ct);

    /// <summary>
    /// Crea el equipo con sus jugadores en una transacción; <c>null</c> si, mientras tanto, alguno ha entrado en otro equipo
    /// del torneo (también si se envía dos veces el mismo formulario) o el club ya ha creado todos los que preinscribió.
    /// </summary>
    Task<EquipoCreadoFila?> CrearAsync(EquipoNuevo equipo, CancellationToken ct);
}

/// <summary>
/// Crear un equipo en un torneo por equipos con la clave del club: sustituye a Camp_Equipos_Nuevo.asp (la clave),
/// Camp_Equipos_Equipo.asp (el formulario) y Camp_Equipos_Equipo_Intro.asp (<c>accion=crear</c>), y en la Copa a Camp_Equipos_Copa_Nuevo.asp y sus pasos (Copa_Intro1 a 5): la federación elige club, categoría y nombre en el mismo formulario y nada se guarda hasta el final (el ASP grababa el equipo, con 160 € fijos, al pulsar el primer «Seguir»). Solo con la inscripción
/// abierta, con la clave ya enviada por la FEP y sin pasar de los equipos de cada género que el club preinscribió. Las licencias se comprueban igual que al modificar (<see cref="ModificacionEquipo"/>). Diferencias con el ASP: la
/// clave y todas las reglas se miran en el servidor también al guardar, el final del código del equipo sale de un generador
/// seguro y el resguardo no lleva copias ocultas.
/// </summary>
public sealed class CreacionEquipo(
    ICreacionEquiposRepository repositorio, AccesoClub acceso, ModificacionEquipo modificacion, IReloj reloj, PagoEquipos? pagos = null)
{
    private static readonly string[] Generos = ["M", "F", "X"];

    /// <summary>Lo que necesita el formulario, con la clave del club.</summary>
    public async Task<RespuestaAccesoEquipo<FormularioEquipoNuevoDto>> FormularioAsync(int idTorneo, string? clave, CancellationToken ct)
    {
        var (t, club, fallo) = await EntrarAsync<FormularioEquipoNuevoDto>(idTorneo, clave, ct).ConfigureAwait(false);
        return t is null ? fallo! : new(EstadoAccesoEquipo.Correcto, new(
            idTorneo, Texto.Limpio(t.Torneo) ?? "Torneo", NombreClub(t, club!), t.FinInscripcion, TecnicoCapitan(t),
            [.. GenerosDe(t).Select(g =>
            {
                var d = Reglas(t, g);
                var cupo = Cupo(t, g);
                return new GeneroEquipoNuevoDto(g, EliminacionEquipo.Genero(g)!, d.Minimo, d.Maximo, cupo?.Preinscritos, cupo?.Creados);
            })], t.Silla, SeleccionEquipo.De(t.Modalidad, reloj.AhoraMadrid.Year),
            CopaDe(t) is { } copa ? await modificacion.CopaAsync(copa, null, ct).ConfigureAwait(false) : null));
    }

    /// <summary>Comprueba el equipo y, si todo está bien (y no es solo comprobar), lo crea y manda el resguardo con su código.</summary>
    public async Task<RespuestaAccesoEquipo<ResultadoCreacionEquipoDto>> CrearAsync(int idTorneo, CrearEquipoDto? peticion, CancellationToken ct)
    {
        var (t, club, fallo) = await EntrarAsync<ResultadoCreacionEquipoDto>(idTorneo, peticion?.Clave, ct).ConfigureAwait(false);
        if (t is null)
        {
            return fallo!;
        }

        var p = peticion!;
        var genero = Texto.Limpio(p.Genero)?.ToUpperInvariant();
        if (genero is null || !GenerosDe(t).Contains(genero))
        {
            return new(EstadoAccesoEquipo.DatosIncorrectos, Mensaje: "Elige el género del equipo.");
        }

        var cupo = Cupo(t, genero);
        if (cupo is not null && cupo.Creados >= cupo.Preinscritos)
        {
            return new(EstadoAccesoEquipo.DatosIncorrectos, Mensaje: CupoLleno(t, cupo));
        }

        // El equipo, todavía sin número ni jugadores: las comprobaciones son las mismas que al modificarlo.
        var equipo = new EquipoEdicionFila(
            0, idTorneo, t.Torneo, t.FinInscripcion, null, genero, null, t.Club ?? club!.Club, t.Federacion, null, t.ClaseEquipos, t.Copa,
            t.OtroProceso, t.Empresas, t.TecnicoCapitan, t.Equipo, t.ComunidadFederacion, club!.IdAcceso, null, null, null, null, null, null,
            [], [], [.. t.Desglose.Where(d => Igual(d.Genero, genero)).Select(d => d.Desglose)], t.EmailResponsable, t.Silla, t.Modalidad, CopaDe(t));
        var cambios = new ModificarEquipoDto(
            null, p.TipoLicenciaCapitan, p.LicenciaCapitan, p.Telefono, p.Email, p.Observaciones, p.Tecnicos, p.Jugadores, p.SoloComprobar, p.Opciones, p.CategoriasJuego,
            p.ClubCopa, p.CategoriaCopa, p.NombreEquipo);
        var (comprobado, datos) = await modificacion.ComprobarAsync(equipo, cambios, ct).ConfigureAwait(false);
        if (datos is null || p.SoloComprobar)
        {
            return new(EstadoAccesoEquipo.Correcto, new(null, null, null, comprobado));
        }

        // Antes de crear: si la consulta falla, no se queda el equipo creado y el capitán/a sin el código.
        var emailCapitan = await modificacion.EmailCapitanAsync(datos, ct).ConfigureAwait(false);
        var creado = await repositorio.CrearAsync(new(datos, Texto.Limpio(t.DniResponsable), RandomNumberGenerator.GetInt32(1000, 10000), cupo?.Preinscritos), ct).ConfigureAwait(false);
        if (creado is null)
        {
            return new(EstadoAccesoEquipo.Correcto, new(null, null, null, comprobado with
            {
                Valido = false,
                Errores = [.. comprobado.Errores, $"No se ha creado: {Quien(t).ToLowerInvariant()} acaba de completar sus equipos preinscritos de este género o alguno de los jugadores/as acaba de entrar en otro equipo de este torneo. Pulsa «Comprobar» para ver cuál."],
            }));
        }

        equipo = equipo with { Id = creado.Id, Codigo = creado.Codigo, NumEquipo = creado.NumEquipo, NombreEquipo = datos.Copa?.NombreEquipo };
        // Si la cuota se puede pagar con tarjeta, el resguardo lleva también el enlace para pagarla. En la Copa no: la federación
        // paga juntos los equipos que elija (pago-copa).
        var cuota = pagos is null || datos.Copa is not null ? null : await pagos.CuotaAsync(creado.Id, ct).ConfigureAwait(false);
        var pago = cuota is { } c && c > 0 ? new CuotaEquipo(c, pagos!.EnlacePago(creado.Id)) : null;
        var enviado = await modificacion.MandarResguardoAsync(
            equipo, datos with { Id = creado.Id }, comprobado, emailCapitan, nuevo: true, ct, pago).ConfigureAwait(false);
        return new(EstadoAccesoEquipo.Correcto, new(
            creado.Id, EliminacionEquipo.NombreEquipo(creado.Id, datos.Copa?.NombreEquipo, t.ClaseEquipos, equipo.Club, t.Federacion, creado.NumEquipo), creado.Codigo,
            comprobado with { Guardado = true, CorreoEnviado = enviado }, cuota));
    }

    /// <summary>El código del equipo, como el de la web actual: <c>número-género-cuatro cifras</c>.</summary>
    public static string Codigo(int id, string? genero, int aleatorio) =>
        string.Create(CultureInfo.InvariantCulture, $"{id}-{genero}-{aleatorio}");

    private async Task<(TorneoEquipoNuevoFila? Torneo, PreinscripcionClubFila? Club, RespuestaAccesoEquipo<T>? Fallo)> EntrarAsync<T>(
        int idTorneo, string? clave, CancellationToken ct) where T : class
    {
        var (_, club, fallo) = await acceso.EntrarAsync(idTorneo, clave, ct).ConfigureAwait(false);
        if (club is null)
        {
            return (null, null, new(fallo!.Estado switch
            {
                EstadoAccesoClub.NoExiste => EstadoAccesoEquipo.NoExiste,
                EstadoAccesoClub.DatosIncorrectos => EstadoAccesoEquipo.DatosIncorrectos,
                EstadoAccesoClub.Bloqueado => EstadoAccesoEquipo.Bloqueado,
                _ => EstadoAccesoEquipo.CodigoIncorrecto,
            }, Mensaje: fallo.Mensaje));
        }

        var t = await repositorio.TorneoAsync(idTorneo, club.IdAcceso, ct).ConfigureAwait(false);
        RespuestaAccesoEquipo<T>? no =
            t is null ? new(EstadoAccesoEquipo.NoExiste, Mensaje: "No hay ningún torneo con ese número.")
            : Igual(t.Empresas, "S") ? new(EstadoAccesoEquipo.Cerrada, Mensaje: "Los torneos de empresas ya no admiten inscripciones.", Motivo: "otro-proceso")
            : t.OtroProceso ? new(EstadoAccesoEquipo.Cerrada, Mensaje: "Este torneo tiene su propio formulario de inscripción.", Motivo: "otro-proceso")
            : TorneoCancelado.Es(t.Torneo) ? new(EstadoAccesoEquipo.Cerrada, Mensaje: TorneoCancelado.SinInscripciones, Motivo: TorneoCancelado.Motivo)
            : !(t.FinInscripcion is { } fin && reloj.AhoraMadrid.DateTime < fin) ? new(EstadoAccesoEquipo.Cerrada,
                Mensaje: "La inscripción del torneo ya está cerrada: no se pueden crear equipos nuevos.", Motivo: "inscripcion-cerrada")
            : Texto.Limpio(t.Equipo) is null or "0" or "--" || (t.Copa && CopaDe(t) is null) ? new(EstadoAccesoEquipo.Cerrada,
                Mensaje: "A la preinscripción le falta el club o la federación. Ponte en contacto con la federación.", Motivo: "sin-club")
            : !t.ClaveEnviada ? new(EstadoAccesoEquipo.Cerrada,
                Mensaje: $"La preinscripción {DeQuien(t)} todavía está en verificación. Podrás crear los equipos cuando {(PorFederacion(t) ? "la FEP" : "la federación")} te mande el código.", Motivo: "sin-codigo")
            : !Generos.Any(g => t.Desglose.Any(d => Igual(d.Genero, g))) ? new(EstadoAccesoEquipo.Cerrada,
                Mensaje: "Este torneo todavía no tiene categorías publicadas para crear equipos.", Motivo: "sin-categorias")
            : GenerosDe(t).All(g => Cupo(t, g) is { } c && c.Creados >= c.Preinscritos) ? new(EstadoAccesoEquipo.Cerrada,
                Mensaje: $"{Quien(t)} ya ha creado todos los equipos que preinscribió en este torneo. Para inscribir más, haz otra preinscripción si el plazo sigue abierto.", Motivo: "sin-cupo")
            : null;
        return no is null ? (t, club, null) : (null, null, no);
    }

    /// <summary>Copa: la federación de la clave (en <c>Equipo</c>) y su comunidad; <c>null</c> fuera de la Copa.</summary>
    private static CopaEquipoFila? CopaDe(TorneoEquipoNuevoFila t) =>
        t.Copa && int.TryParse(Texto.Limpio(t.Equipo), NumberStyles.None, CultureInfo.InvariantCulture, out var federacion) && federacion > 0
            ? new(federacion, t.ComunidadFederacion) : null;

    /// <summary>Los géneros del torneo; si consta lo que preinscribió el club, solo esos.</summary>
    private static List<string> GenerosDe(TorneoEquipoNuevoFila t) =>
        [.. Generos.Where(g => t.Desglose.Any(d => Igual(d.Genero, g)) && Cupo(t, g) is null or { Preinscritos: > 0 })];

    /// <summary>Lo preinscrito y lo creado de un género; <c>null</c> si no hay límite.</summary>
    private static CupoGeneroFila? Cupo(TorneoEquipoNuevoFila t, string genero) =>
        t.Cupos is null ? null : t.Cupos.FirstOrDefault(c => Igual(c.Genero, genero)) ?? new(genero, 0, 0);

    /// <summary>Equipos de federaciones (selecciones, ligas autonómicas…): la clave es de la federación, no de un club.</summary>
    private static bool PorFederacion(TorneoEquipoNuevoFila t) => EliminacionEquipo.PorFederacion(t.ClaseEquipos) || t.Copa;

    /// <summary>«El club» o «La federación», según de quién sea la clave.</summary>
    private static string Quien(TorneoEquipoNuevoFila t) => PorFederacion(t) ? "La federación" : "El club";

    private static string DeQuien(TorneoEquipoNuevoFila t) => PorFederacion(t) ? "de la federación" : "del club";

    private static string CupoLleno(TorneoEquipoNuevoFila t, CupoGeneroFila c) => string.Create(CultureInfo.InvariantCulture,
        $"{Quien(t)} preinscribió {c.Preinscritos} {(c.Preinscritos == 1 ? "equipo" : "equipos")} en {EliminacionEquipo.Genero(c.Genero)!.ToLowerInvariant()} y ya {(c.Creados == 1 ? "está creado" : "están creados")}.");

    private static ReglasDesglose Reglas(TorneoEquipoNuevoFila t, string genero) =>
        ReglasEquipo.Desglose(t.Desglose.Where(d => Igual(d.Genero, genero)).Select(d => d.Desglose));

    private static bool TecnicoCapitan(TorneoEquipoNuevoFila t) => Igual(t.TecnicoCapitan, "S") || SeleccionEquipo.De(t.Modalidad, 0) is not null;

    private static string NombreClub(TorneoEquipoNuevoFila t, PreinscripcionClubFila club) =>
        (EliminacionEquipo.PorFederacion(t.ClaseEquipos) || t.Copa ? Texto.Limpio(t.Federacion) : Texto.Limpio(t.Club)) ?? Texto.Limpio(club.Club) ?? "Club";

    private static bool Igual(string? a, string b) => string.Equals(Texto.Limpio(a), b, StringComparison.OrdinalIgnoreCase);
}
