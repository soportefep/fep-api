using FEP.Api.Infraestructura.Cache;
using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>
/// Eliminar o modificar un equipo inscrito hasta el cierre de la inscripción, con el código del equipo que se mandó por
/// email al responsable del club y al capitán/a. Antes Camp_Equipos_ModificarEquipo.asp, Camp_Equipos_Equipo_Modificar.asp y
/// Camp_Equipos_Equipo_Intro.asp (<c>accion=eliminar</c> y <c>accion=modificar</c>). Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/competicion/inscripciones/equipos")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InscripcionesEquiposController(
    EliminacionEquipo casoDeUso, ModificacionEquipo modificacion, AlineacionesEquipo alineaciones, IOutputCacheStore cache)
    : PublicoControllerBase
{
    /// <summary>Un equipo inscrito: torneo, nombre, capitán/a, jugadores y si aún se puede eliminar.</summary>
    /// <param name="id">Equipo inscrito (<c>IdEquipo</c>, el <c>?Idequipo=</c> de Camp_Equipos_ModificarEquipo.asp).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe ese equipo inscrito o ya se eliminó.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(InscripcionEquipoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InscripcionEquipoDto>> Equipo(int id, CancellationToken ct) =>
        await casoDeUso.EquipoAsync(id, ct) is { } dto ? Ok(dto) : Problem(detail: "No hay ningún equipo inscrito con ese número.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado");

    /// <summary>
    /// Elimina el equipo y sus jugadores con el código del equipo. En SFEP pasa a los equipos eliminados. En la Copa no se
    /// puede (409, <c>motivo</c> <c>copa</c>).
    /// </summary>
    /// <param name="id">Equipo inscrito (<c>IdEquipo</c>).</param>
    /// <param name="peticion">El código del equipo.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="204">Eliminado.</response>
    /// <response code="400">Falta el código.</response>
    /// <response code="403">El código no es el de este equipo.</response>
    /// <response code="404">No existe ese equipo inscrito o ya se eliminó.</response>
    /// <response code="409">Ya ha cerrado la inscripción (<c>motivo</c>: <c>inscripcion-cerrada</c>) o es de la Copa (<c>copa</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiados códigos equivocados para este equipo.</response>
    [HttpPost("{id:int}/eliminar")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Eliminar(int id, [FromBody] EliminarInscripcionDto peticion, CancellationToken ct)
    {
        var r = await casoDeUso.EliminarAsync(id, peticion, ct);
        if (r.Estado == EstadoEliminacion.Eliminada)
        {
            // Que la lista de equipos inscritos deje de enseñarlo ya, no dentro de unos minutos.
            await cache.EvictByTagAsync(PoliticasCache.Inscritos, ct);
            return NoContent();
        }

        var (codigo, titulo) = r.Estado switch
        {
            EstadoEliminacion.NoExiste => (StatusCodes.Status404NotFound, "No encontrado"),
            EstadoEliminacion.DatosIncorrectos => (StatusCodes.Status400BadRequest, "Datos incorrectos"),
            EstadoEliminacion.CodigoIncorrecto => (StatusCodes.Status403Forbidden, "Código incorrecto"),
            EstadoEliminacion.Bloqueado => (StatusCodes.Status429TooManyRequests, "Demasiados intentos"),
            _ => (StatusCodes.Status409Conflict, "No disponible"),
        };
        var problema = Problem(detail: r.Mensaje, statusCode: codigo, title: titulo);
        if (r.Motivo is { } motivo && problema is ObjectResult { Value: ProblemDetails pd })
        {
            pd.Extensions["motivo"] = motivo;
        }
        return problema;
    }

    /// <summary>
    /// Los datos de un equipo para modificarlo (capitán/a, contacto, técnicos/as y jugadores/as), con el código del equipo.
    /// Lleva el teléfono y el email de contacto: por eso solo sale con el código.
    /// </summary>
    /// <param name="id">Equipo inscrito (<c>IdEquipo</c>).</param>
    /// <param name="peticion">El código del equipo.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Falta el código.</response>
    /// <response code="403">El código no es el de este equipo.</response>
    /// <response code="404">No existe ese equipo inscrito o ya se eliminó.</response>
    /// <response code="409">Ya ha cerrado la inscripción (<c>motivo</c>: <c>inscripcion-cerrada</c>), es de la Copa (<c>copa</c>) o de
    /// selecciones, que se modifican en la web actual (<c>otro-proceso</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiados códigos equivocados para este equipo.</response>
    [HttpPost("{id:int}/edicion")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(EquipoEdicionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<EquipoEdicionDto>> Edicion(int id, [FromBody] EliminarInscripcionDto peticion, CancellationToken ct)
    {
        var r = await modificacion.EdicionAsync(id, peticion?.Codigo, ct);
        return r is { Estado: EstadoAccesoEquipo.Correcto, Valor: { } dto } ? Ok(dto) : Fallo(r.Estado, r.Mensaje, r.Motivo);
    }

    /// <summary>
    /// Comprueba y guarda los cambios de un equipo con su código (con <c>soloComprobar</c>, solo los comprueba). Siempre devuelve
    /// 200 con el resultado de cada licencia: <c>guardado</c> dice si se ha guardado. Al guardar se manda el resguardo por email
    /// al equipo, con copia al responsable del club.
    /// </summary>
    /// <param name="id">Equipo inscrito (<c>IdEquipo</c>).</param>
    /// <param name="peticion">El código y los datos del equipo.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Falta el código.</response>
    /// <response code="403">El código no es el de este equipo.</response>
    /// <response code="404">No existe ese equipo inscrito o ya se eliminó.</response>
    /// <response code="409">Ya ha cerrado la inscripción, es de la Copa o de selecciones (<c>motivo</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiados códigos equivocados para este equipo.</response>
    [HttpPost("{id:int}/modificar")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(ResultadoModificacionEquipoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ResultadoModificacionEquipoDto>> Modificar(int id, [FromBody] ModificarEquipoDto peticion, CancellationToken ct)
    {
        var r = await modificacion.ModificarAsync(id, peticion, ct);
        if (r is not { Estado: EstadoAccesoEquipo.Correcto, Valor: { } dto })
        {
            return Fallo(r.Estado, r.Mensaje, r.Motivo);
        }

        if (dto.Guardado)
        {
            // Que la lista de equipos inscritos enseñe ya los cambios.
            await cache.EvictByTagAsync(PoliticasCache.Inscritos, ct);
        }
        return Ok(dto);
    }

    /// <summary>
    /// Las eliminatorias del equipo con su alineación y la hora tope de cada una (30 minutos antes del partido), con el código
    /// del equipo. Nunca lleva la alineación del rival. Antes EquiposAlineaciones.asp y Equipos-Alineaciones-*.asp.
    /// </summary>
    /// <param name="id">Equipo inscrito (<c>IdEquipo</c>).</param>
    /// <param name="peticion">El código del equipo.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Falta el código.</response>
    /// <response code="403">El código no es el de este equipo.</response>
    /// <response code="404">No existe ese equipo inscrito o ya se eliminó.</response>
    /// <response code="429">Demasiadas peticiones, o demasiados códigos equivocados para este equipo.</response>
    [HttpPost("{id:int}/alineaciones")]
    [EnableRateLimiting(PoliticasLimite.Alineaciones)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(AlineacionesEquipoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AlineacionesEquipoDto>> Alineaciones(int id, [FromBody] EliminarInscripcionDto peticion, CancellationToken ct)
    {
        var r = await alineaciones.ConsultarAsync(id, peticion?.Codigo, ct);
        return r is { Estado: EstadoAccesoEquipo.Correcto, Valor: { } dto } ? Ok(dto) : Fallo(r.Estado, r.Mensaje, r.Motivo);
    }

    /// <summary>
    /// Comprueba y guarda la alineación de una eliminatoria (con <c>soloComprobar</c>, solo la comprueba). Devuelve 200 también
    /// si no cumple las normas: <c>guardado</c> dice si se ha guardado y <c>errores</c>, por qué no.
    /// </summary>
    /// <param name="id">Equipo inscrito (<c>IdEquipo</c>).</param>
    /// <param name="peticion">El código, la eliminatoria y las parejas.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Falta el código o la eliminatoria no es de este equipo.</response>
    /// <response code="403">El código no es el de este equipo.</response>
    /// <response code="404">No existe ese equipo inscrito o ya se eliminó.</response>
    /// <response code="409">Ya no se puede (<c>motivo</c>: <c>cerrada</c>, <c>sin-horario</c>, <c>jugada</c> o <c>no-disponible</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiados códigos equivocados para este equipo.</response>
    [HttpPost("{id:int}/alineaciones/guardar")]
    [EnableRateLimiting(PoliticasLimite.Alineaciones)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(ResultadoAlineacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ResultadoAlineacionDto>> GuardarAlineacion(int id, [FromBody] GuardarAlineacionDto peticion, CancellationToken ct)
    {
        // Sin borrar la caché de los cuadros: las parejas no salen en ellos hasta que se cierra la alineación.
        var r = await alineaciones.GuardarAsync(id, peticion, ct);
        return r is { Estado: EstadoAccesoEquipo.Correcto, Valor: { } dto } ? Ok(dto) : Fallo(r.Estado, r.Mensaje, r.Motivo);
    }

    /// <summary>
    /// Manda el código del equipo al email de la licencia del capitán/a, para que no dependa de que se lo pase el responsable
    /// del club. El código nunca va en la respuesta.
    /// </summary>
    /// <param name="id">Equipo inscrito (<c>IdEquipo</c>).</param>
    /// <param name="peticion">La licencia del capitán/a.</param>
    /// <param name="envio">Caso de uso.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="200">Enviado: a qué email, oculto en parte.</response>
    /// <response code="400">Falta la licencia.</response>
    /// <response code="403">La licencia no es la del capitán/a del equipo.</response>
    /// <response code="404">No existe ese equipo inscrito o ya se eliminó.</response>
    /// <response code="409">No se puede mandar (<c>motivo</c>: <c>sin-capitan</c> o <c>sin-email</c>).</response>
    /// <response code="429">Demasiadas peticiones, licencias equivocadas o envíos para este equipo.</response>
    /// <response code="503">No se ha podido mandar el correo.</response>
    [HttpPost("{id:int}/codigo")]
    [EnableRateLimiting(PoliticasLimite.Alineaciones)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(CodigoEquipoEnviadoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CodigoEquipoEnviadoDto>> EnviarCodigo(
        int id, [FromBody] EnviarCodigoEquipoDto peticion, [FromServices] EnvioCodigoEquipo envio, CancellationToken ct)
    {
        var r = await envio.EnviarAsync(id, peticion?.LicenciaCapitan, ct);
        return r is { Estado: EstadoAccesoEquipo.Correcto, Valor: { } dto } ? Ok(dto) : Fallo(r.Estado, r.Mensaje, r.Motivo);
    }

    private ObjectResult Fallo(EstadoAccesoEquipo estado, string? mensaje, string? motivo)
    {
        var (codigo, titulo) = estado switch
        {
            EstadoAccesoEquipo.NoExiste => (StatusCodes.Status404NotFound, "No encontrado"),
            EstadoAccesoEquipo.DatosIncorrectos => (StatusCodes.Status400BadRequest, "Datos incorrectos"),
            EstadoAccesoEquipo.CodigoIncorrecto => (StatusCodes.Status403Forbidden, "Código incorrecto"),
            EstadoAccesoEquipo.Bloqueado => (StatusCodes.Status429TooManyRequests, "Demasiados intentos"),
            EstadoAccesoEquipo.NoEnviado => (StatusCodes.Status503ServiceUnavailable, "No enviado"),
            _ => (StatusCodes.Status409Conflict, "No disponible"),
        };
        var problema = (ObjectResult)Problem(detail: mensaje, statusCode: codigo, title: titulo);
        if (motivo is not null && problema.Value is ProblemDetails pd)
        {
            pd.Extensions["motivo"] = motivo;
        }
        return problema;
    }
}
