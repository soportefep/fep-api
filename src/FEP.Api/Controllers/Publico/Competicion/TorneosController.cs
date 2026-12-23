using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Comun;
using FEP.Contracts.Competicion;
using FEP.Api.Infraestructura.Cache;
using FEP.Api.Infraestructura.Limites;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>Torneos de cada federación.</summary>
[Route(RutasApi.Publico + "/competicion/torneos")]
public sealed class TorneosController(ConsultarTorneos casoDeUso, ConsultarFichaTorneo ficha, ConsultarCompeticionTorneo competicion)
    : PublicoControllerBase
{
    /// <summary>Torneos visibles de una federación y una temporada (paginado), el de inscripción más lejana primero.</summary>
    /// <param name="federacion">Federación organizadora (0 = FEP, 1–22 autonómicas).</param>
    /// <param name="temporada">Año de la temporada.</param>
    /// <param name="modalidad">Modalidad exacta (sin distinguir mayúsculas).</param>
    /// <param name="tipo">Tipo de torneo exacto (PAREJAS, EQUIPOS…).</param>
    /// <param name="liga">Solo ligas: por equipos, o las de parejas con <c>tipo=PAREJAS</c> (si no, se excluyen).</param>
    /// <param name="inscripcion"><c>abierta</c>: solo los de plazo de inscripción abierto ahora (hora de Madrid), el que cierra antes primero; en equipos, el de preinscripción.</param>
    /// <param name="pagina">Página (desde 1).</param>
    /// <param name="limite">Torneos por página (1–100).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet]
    [ProducesResponseType(typeof(PaginaDto<TorneoResumenDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PaginaDto<TorneoResumenDto>>> Listar(
        [FromQuery] int federacion, [FromQuery] int temporada, [FromQuery] string? modalidad, [FromQuery] string? tipo,
        [FromQuery] bool liga = false, [FromQuery] string? inscripcion = null, [FromQuery] int pagina = 1, [FromQuery] int limite = 50,
        CancellationToken ct = default)
    {
        var resultado = await casoDeUso.TorneosAsync(federacion, temporada, modalidad, tipo, liga, pagina, limite, ct, inscripcion);
        if (resultado.Error is { } error)
        {
            ModelState.AddModelError(error.Campo, error.Mensaje);
            return ValidationProblem(ModelState);
        }

        return Ok(resultado.Valor);
    }

    /// <summary>
    /// Histórico de los torneos de empresas de la FEP, de todos los años, del más reciente al más antiguo (antes Empresas.asp).
    /// El listado de cada temporada no los incluye.
    /// </summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("empresas")]
    [ProducesResponseType(typeof(IReadOnlyList<TorneoResumenDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TorneoResumenDto>>> Empresas(CancellationToken ct) => Ok(await casoDeUso.EmpresasAsync(ct));

    /// <summary>
    /// Torneos del Programa Impulso de la FEP, de todos los años, del más reciente al más antiguo (antes Impulso.asp). El
    /// listado de cada temporada no los incluye.
    /// </summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("impulso")]
    [ProducesResponseType(typeof(IReadOnlyList<TorneoResumenDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TorneoResumenDto>>> Impulso(CancellationToken ct) => Ok(await casoDeUso.ImpulsoAsync(ct));

    /// <summary>Ficha de un torneo visible: datos, club, categorías de inscripción, jueces (sin contacto) y documentos.</summary>
    /// <param name="id">Identificador del torneo (<c>IdPrueba</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(TorneoDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<TorneoDetalleDto>> Detalle(int id, CancellationToken ct) =>
        await ficha.FichaAsync(id, ct) is { } torneo ? Ok(torneo) : NotFound();

    /// <summary>
    /// Equipos inscritos (no borrados) de un torneo visible por equipos, por género, de más a menos puntos, con sus
    /// jugadores. Nombre del equipo, club, puntos y nombre del capitán/a, y de cada jugador nombre, licencia, categoría por
    /// edad, federación y puntos (como el listado en Excel de la web): nunca el contacto del capitán ni
    /// DNI, teléfono, email o fecha de nacimiento. Lista vacía si el torneo no tiene equipos (por ejemplo, de parejas).
    /// Solo se publican cuando ha cerrado la inscripción de equipos o ha empezado el torneo: antes, <c>publicado</c> es
    /// <c>false</c> y no hay equipos (cada club ve los suyos con su clave en <c>POST {id}/club</c>).
    /// </summary>
    /// <param name="id">Identificador del torneo (<c>IdPrueba</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("{id:int}/equipos")]
    [OutputCache(PolicyName = PoliticasCache.Publico, Tags = [PoliticasCache.Inscritos])]
    [ProducesResponseType(typeof(EquiposInscritosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<EquiposInscritosDto>> Equipos(int id, CancellationToken ct) =>
        await competicion.EquiposAsync(id, ct) is { } equipos ? Ok(equipos) : NotFound();

    /// <summary>
    /// Zona del club: con la clave que se le mandó al preinscribirse (antes Camp_Equipos_Nuevo.asp), los equipos inscritos de
    /// ese club en el torneo, aunque la inscripción siga abierta y el listado público aún no se vea. Solo los suyos; para
    /// modificar o eliminar uno sigue haciendo falta el código de ese equipo. Sin caché.
    /// </summary>
    /// <param name="id">Identificador del torneo (<c>IdPrueba</c>).</param>
    /// <param name="peticion">La clave del club.</param>
    /// <param name="acceso">Caso de uso de la zona del club.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Falta la clave.</response>
    /// <response code="403">No es la clave de ningún club preinscrito en este torneo.</response>
    /// <response code="404">No existe el torneo o no es visible.</response>
    /// <response code="429">Demasiadas peticiones, o demasiadas claves equivocadas en este torneo.</response>
    [HttpPost("{id:int}/club")]
    [OutputCache(NoStore = true)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(EquiposClubDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<EquiposClubDto>> Club(int id, [FromBody] AccesoClubDto peticion, [FromServices] AccesoClub acceso, CancellationToken ct)
    {
        var r = await acceso.EquiposAsync(id, peticion, ct);
        return r.Estado switch
        {
            EstadoAccesoClub.Correcto => Ok(r.Valor),
            EstadoAccesoClub.NoExiste => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status404NotFound, title: "No encontrado"),
            EstadoAccesoClub.DatosIncorrectos => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status400BadRequest, title: "Datos incorrectos"),
            EstadoAccesoClub.ClaveIncorrecta => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status403Forbidden, title: "Clave incorrecta"),
            _ => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status429TooManyRequests, title: "Demasiados intentos"),
        };
    }

    /// <summary>
    /// Clubes (o federaciones) preinscritos en un torneo por equipos, por comunidad (antes Camp_Equipos_Clubes.asp): nombre,
    /// fecha, número de equipos y si la FEP ya les ha mandado el código para crear los equipos. Nunca los datos del
    /// responsable, el importe ni los documentos. Si a un club le falta pagar, el número con el que seguir. Lista vacía si no hay ninguno.
    /// </summary>
    /// <param name="id">Identificador del torneo (<c>IdPrueba</c>).</param>
    /// <param name="equipos">Caso de uso de las inscripciones de equipos.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("{id:int}/clubes-preinscritos")]
    [OutputCache(PolicyName = PoliticasCache.Publico, Tags = [PoliticasCache.Preinscritos])]
    [ProducesResponseType(typeof(ClubesPreinscritosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<ClubesPreinscritosDto>> ClubesPreinscritos(int id, [FromServices] EliminacionEquipo equipos, CancellationToken ct) =>
        await equipos.ClubesPreinscritosAsync(id, ct) is { } clubes ? Ok(clubes) : NotFound();

    /// <summary>
    /// Parejas inscritas (inscripciones no borradas) de un torneo visible, por categoría y género, de más a menos puntos.
    /// Solo los géneros y categorías que la web pública muestra (desglose visible y no borrado). Solo nombres, federación
    /// y puntos: nunca DNI, teléfono, email ni fecha de nacimiento.
    /// </summary>
    /// <param name="id">Identificador del torneo (<c>IdPrueba</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("{id:int}/inscritos")]
    [OutputCache(PolicyName = PoliticasCache.Publico, Tags = [PoliticasCache.Inscritos])]
    [ProducesResponseType(typeof(InscritosTorneoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<InscritosTorneoDto>> Inscritos(int id, CancellationToken ct) =>
        await competicion.InscritosAsync(id, ct) is { } inscritos ? Ok(inscritos) : NotFound();

    /// <summary>
    /// Todos los cuadros visibles de un torneo visible (todas las categorías, géneros, niveles y fases, incluidas previas,
    /// consolaciones y grupos), con sus rondas, partidos, horarios visibles (hora de Madrid) y resultados. Lista vacía si
    /// aún no tiene cuadros visibles. Cada grupo de liguilla es un cuadro (su fase es el nombre del grupo).
    /// </summary>
    /// <param name="id">Identificador del torneo (<c>IdPrueba</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("{id:int}/cuadros")]
    [ProducesResponseType(typeof(IReadOnlyList<CuadroDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<CuadroDto>>> Cuadros(int id, CancellationToken ct) =>
        await competicion.CuadrosAsync(id, ct) is { } cuadros ? Ok(cuadros) : NotFound();
}
