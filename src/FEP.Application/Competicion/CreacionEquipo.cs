using System.Globalization;
using System.Security.Cryptography;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Desglose del torneo de un género (<c>SFEP_Torneos_Desglose</c>, visible y no borrado).</summary>
public sealed record DesgloseGeneroFila(string? Genero, DesgloseEquipoFila Desglose);

/// <summary>El torneo y la preinscripción con la que se crea un equipo.</summary>
/// <param name="OtroProceso">Selecciones, silla o las ligas con formulario propio: se crean en la web actual.</param>
/// <param name="Equipo">A nombre de quién va el equipo: el club (<c>IdClub</c>) en los torneos de clubes o la federación en el resto.</param>
/// <param name="DniResponsable">DNI de quien hizo la preinscripción (el ASP lo guarda en <c>Quien</c>).</param>
public sealed record TorneoEquipoNuevoFila(
    string? Torneo, DateTime? FinInscripcion, string? ClaseEquipos, bool Copa, bool OtroProceso, string? Empresas, string? TecnicoCapitan,
    string? Equipo, string? Club, string? Federacion, int? ComunidadFederacion, string? DniResponsable, string? EmailResponsable,
    IReadOnlyList<DesgloseGeneroFila> Desglose);

/// <summary>Equipo nuevo ya comprobado: sus datos (con <c>Id = 0</c>), quién lo crea y el final de su código.</summary>
public sealed record EquipoNuevo(GuardadoEquipo Datos, string? DniResponsable, int Aleatorio);

/// <summary>El equipo que se ha creado.</summary>
public sealed record EquipoCreadoFila(int Id, string Codigo, int? NumEquipo);

/// <summary>Leer lo que hace falta para crear un equipo y crearlo.</summary>
public interface ICreacionEquiposRepository
{
    /// <summary>El torneo con los datos de esa preinscripción; <c>null</c> si alguno de los dos no existe.</summary>
    Task<TorneoEquipoNuevoFila?> TorneoAsync(int idTorneo, int idAcceso, CancellationToken ct);

    /// <summary>
    /// Crea el equipo con sus jugadores en una transacción; <c>null</c> si, mientras tanto, alguno ha entrado en otro equipo
    /// del torneo (también si se envía dos veces el mismo formulario).
    /// </summary>
    Task<EquipoCreadoFila?> CrearAsync(EquipoNuevo equipo, CancellationToken ct);
}

/// <summary>
/// Crear un equipo en un torneo por equipos con la clave del club: sustituye a Camp_Equipos_Nuevo.asp (la clave),
/// Camp_Equipos_Equipo.asp (el formulario) y Camp_Equipos_Equipo_Intro.asp (<c>accion=crear</c>). Solo con la inscripción
/// abierta. Las licencias se comprueban igual que al modificar (<see cref="ModificacionEquipo"/>). Diferencias con el ASP: la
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
                return new GeneroEquipoNuevoDto(g, EliminacionEquipo.Genero(g)!, d.Minimo, d.Maximo);
            })]));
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

        // El equipo, todavía sin número ni jugadores: las comprobaciones son las mismas que al modificarlo.
        var equipo = new EquipoEdicionFila(
            0, idTorneo, t.Torneo, t.FinInscripcion, null, genero, null, t.Club ?? club!.Club, t.Federacion, null, t.ClaseEquipos, t.Copa,
            t.OtroProceso, t.Empresas, t.TecnicoCapitan, t.Equipo, t.ComunidadFederacion, club!.IdAcceso, null, null, null, null, null, null,
            [], [], [.. t.Desglose.Where(d => Igual(d.Genero, genero)).Select(d => d.Desglose)], t.EmailResponsable);
        var cambios = new ModificarEquipoDto(
            null, p.TipoLicenciaCapitan, p.LicenciaCapitan, p.Telefono, p.Email, p.Observaciones, p.Tecnicos, p.Jugadores, p.SoloComprobar);
        var (comprobado, datos) = await modificacion.ComprobarAsync(equipo, cambios, ct).ConfigureAwait(false);
        if (datos is null || p.SoloComprobar)
        {
            return new(EstadoAccesoEquipo.Correcto, new(null, null, null, comprobado));
        }

        // Antes de crear: si la consulta falla, no se queda el equipo creado y el capitán/a sin el código.
        var emailCapitan = await modificacion.EmailCapitanAsync(datos, ct).ConfigureAwait(false);
        var creado = await repositorio.CrearAsync(new(datos, Texto.Limpio(t.DniResponsable), RandomNumberGenerator.GetInt32(1000, 10000)), ct).ConfigureAwait(false);
        if (creado is null)
        {
            return new(EstadoAccesoEquipo.Correcto, new(null, null, null, comprobado with
            {
                Valido = false,
                Errores = [.. comprobado.Errores, "Alguno de los jugadores/as acaba de entrar en otro equipo de este torneo. Pulsa «Comprobar» para ver cuál."],
            }));
        }

        equipo = equipo with { Id = creado.Id, Codigo = creado.Codigo, NumEquipo = creado.NumEquipo };
        var enviado = await modificacion.MandarResguardoAsync(equipo, datos with { Id = creado.Id }, comprobado, emailCapitan, nuevo: true, ct).ConfigureAwait(false);
        return new(EstadoAccesoEquipo.Correcto, new(
            creado.Id, EliminacionEquipo.NombreEquipo(creado.Id, null, t.ClaseEquipos, equipo.Club, t.Federacion, creado.NumEquipo), creado.Codigo,
            comprobado with { Guardado = true, CorreoEnviado = enviado },
            pagos is null ? null : await pagos.CuotaAsync(creado.Id, ct).ConfigureAwait(false)));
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
            : t.Copa ? new(EstadoAccesoEquipo.Cerrada, Mensaje: "Los equipos de la Copa tienen su propia inscripción: se crean desde la web actual.", Motivo: "copa")
            : t.OtroProceso || Igual(t.Empresas, "S") ? new(EstadoAccesoEquipo.Cerrada, Mensaje: "Este torneo tiene su propio formulario de inscripción.", Motivo: "otro-proceso")
            : !(t.FinInscripcion is { } fin && reloj.AhoraMadrid.DateTime < fin) ? new(EstadoAccesoEquipo.Cerrada,
                Mensaje: "La inscripción del torneo ya está cerrada: no se pueden crear equipos nuevos.", Motivo: "inscripcion-cerrada")
            : Texto.Limpio(t.Equipo) is null or "0" or "--" ? new(EstadoAccesoEquipo.Cerrada,
                Mensaje: "A la preinscripción le falta el club o la federación. Ponte en contacto con la federación.", Motivo: "sin-club")
            : GenerosDe(t).Count == 0 ? new(EstadoAccesoEquipo.Cerrada,
                Mensaje: "Este torneo todavía no tiene categorías publicadas para crear equipos.", Motivo: "sin-categorias")
            : null;
        return no is null ? (t, club, null) : (null, null, no);
    }

    private static List<string> GenerosDe(TorneoEquipoNuevoFila t) => [.. Generos.Where(g => t.Desglose.Any(d => Igual(d.Genero, g)))];

    private static ReglasDesglose Reglas(TorneoEquipoNuevoFila t, string genero) =>
        ReglasEquipo.Desglose(t.Desglose.Where(d => Igual(d.Genero, genero)).Select(d => d.Desglose));

    private static bool TecnicoCapitan(TorneoEquipoNuevoFila t) => Igual(t.TecnicoCapitan, "S");

    private static string NombreClub(TorneoEquipoNuevoFila t, PreinscripcionClubFila club) =>
        (EliminacionEquipo.PorFederacion(t.ClaseEquipos) ? Texto.Limpio(t.Federacion) : Texto.Limpio(t.Club)) ?? Texto.Limpio(club.Club) ?? "Club";

    private static bool Igual(string? a, string b) => string.Equals(Texto.Limpio(a), b, StringComparison.OrdinalIgnoreCase);
}
