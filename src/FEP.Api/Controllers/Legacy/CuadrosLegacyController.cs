using FEP.Application.Comun;
using FEP.Application.Integraciones;
using FEP.Contracts.Legacy;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Legacy;

/// <summary>
/// Cuadros y partidos de la API antigua: Cuadro, Enfrentamientos (Partidos.asp) y ProximosPartidos, con el MISMO orden
/// de comprobación y los mismos estados. Ver docs/api-antigua/competicion-cuadros.md.
/// </summary>
[Route(RutasApi.Legacy)]
public sealed class CuadrosLegacyController(
    CuadroLegacy cuadros, ProximosPartidosLegacy partidos, ICredencialesLegacy credenciales, ILogger<CuadrosLegacyController> registro)
    : LegacyControllerBase
{
    private async Task<string> Limpio(string nombre, VarianteLimpiar variante, CancellationToken ct) =>
        LimpiarAsp.Texto(await ParametroAsync(nombre, ct), variante);

    /// <summary>
    /// Cuadro de una categoría: líneas, cabezas de serie, clasificación de liguilla, horarios y resultados. Como el ASP, se
    /// comprueban todos los parámetros y gana el ÚLTIMO que falla (sin fase → 006 aunque las credenciales estén mal).
    /// </summary>
    [AcceptVerbs("GET", "POST", Route = "Cuadro")]
    [ProducesResponseType(typeof(CuadroLegacy<LineaCuadroLegacy, HorarioCuadroLegacy, ResultadoCuadroLegacy>), StatusCodes.Status200OK)]
    public Task<ActionResult> Cuadro(CancellationToken ct) => CuadroAsync("Cuadro", enfrentamientos: false, ct);

    /// <summary>
    /// Como <c>Cuadro</c> pero con ids (pareja, <c>IdFicha</c> de los jugadores y partido) y el horario con fecha corta.
    /// La federación 1 ve también los horarios no visibles del cuadro, como hoy.
    /// </summary>
    [AcceptVerbs("GET", "POST", Route = "Enfrentamientos")]
    [ProducesResponseType(typeof(CuadroLegacy<LineaEnfrentamientoLegacy, HorarioEnfrentamientoLegacy, ResultadoEnfrentamientoLegacy>), StatusCodes.Status200OK)]
    public Task<ActionResult> Enfrentamientos(CancellationToken ct) => CuadroAsync("Enfrentamientos", enfrentamientos: true, ct);

    private async Task<ActionResult> CuadroAsync(string operacion, bool enfrentamientos, CancellationToken ct)
    {
        var federacion = await FederacionAsync(credenciales, registro, operacion, ct);
        var id = await Limpio("id", VarianteLimpiar.G, ct);
        var nivel = await Limpio("Nivel", VarianteLimpiar.G, ct);
        var genero = await Limpio("Genero", VarianteLimpiar.G, ct);
        var categoria = await Limpio("Categoria", VarianteLimpiar.G, ct);
        var fase = await Limpio("Fase", VarianteLimpiar.G, ct);

        var estado = CuadroLegacy.Comprobar(federacion is not null, id, nivel, genero, categoria, fase);
        if (estado != CuadroLegacy.Correcto)
        {
            return Ok(CuadroLegacy.Error(estado));
        }

        return Responder(await cuadros.CuadroAsync(id, nivel, genero, categoria, fase, enfrentamientos, federacion!.Value, ct));
    }

    /// <summary>Partidos de una persona (por su IdFicha) de los últimos 48 meses y los futuros.</summary>
    [AcceptVerbs("GET", "POST", Route = "ProximosPartidos")]
    public async Task<ActionResult<RespuestaProximosPartidosLegacy>> ProximosPartidos(CancellationToken ct)
    {
        if (await FederacionAsync(credenciales, registro, "ProximosPartidos", ct) is null)
        {
            return Ok(ProximosPartidosLegacy.Error("001"));
        }

        var licencia = await Limpio("licjugador", VarianteLimpiar.A, ct);
        if (licencia.Length == 0)
        {
            return Ok(ProximosPartidosLegacy.Error("002"));
        }

        var resultado = await partidos.PartidosAsync(licencia, ct);
        return resultado.Error is { } error ? Invalido(error) : Ok(resultado.Valor);
    }

    private ActionResult Responder(Resultado<object> resultado) =>
        resultado.Error is { } error ? Invalido(error) : Ok(resultado.Valor);

    private ActionResult Invalido(ErrorValidacion error)
    {
        ModelState.AddModelError(error.Campo, error.Mensaje);
        return ValidationProblem(ModelState);
    }
}
