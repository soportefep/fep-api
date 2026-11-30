using System.Text;
using FEP.Application.Comun;
using FEP.Application.Integraciones;
using FEP.Contracts.Legacy;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Legacy;

/// <summary>
/// Licencias en la API antigua (lectura): Datos_Ficha, Info_Jugador, Jugadores, Precios_Licencias, Tarifas,
/// API_NumFEP_Cat y usuarioRegistrado, con el MISMO orden de comprobación y los mismos estados. Decisiones del 30/11/2026:
/// Datos_Ficha devuelve los mismos datos personales y bancarios que hoy, pero no escribe en la BD ni llama a Sunpad;
/// Jugadores, los mismos datos que hoy, sin inyección SQL. Ver docs/api-antigua/licencias.md.
/// </summary>
[Route(RutasApi.Legacy)]
public sealed class LicenciasLegacyController(
    LicenciasLegacy casoDeUso, ICredencialesLegacy credenciales, ILogger<LicenciasLegacyController> registro)
    : LegacyControllerBase
{
    private async Task<string> Limpio(string nombre, VarianteLimpiar variante, CancellationToken ct) =>
        LimpiarAsp.Texto(await ParametroAsync(nombre, ct), variante);

    private async Task<bool> Autorizado(string operacion, CancellationToken ct) => await FederacionAsync(credenciales, registro, operacion, ct) is not null;

    /// <summary>
    /// Ficha completa de una licencia CON sus datos personales y bancarios, como hoy. Como el ASP: la licencia se comprueba
    /// antes que las credenciales.
    /// </summary>
    [AcceptVerbs("GET", "POST", Route = "Datos_Ficha")]
    [ProducesResponseType(typeof(FichaLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult> DatosFicha(CancellationToken ct)
    {
        var licencia = await Limpio("NumLicencia", VarianteLimpiar.D, ct);
        if (licencia.Length == 0)
        {
            return Ok(LicenciasLegacy.FichaError(LicenciasLegacy.FaltanDatos));
        }

        return !await Autorizado("Datos_Ficha", ct)
            ? Ok(LicenciasLegacy.FichaError(LicenciasLegacy.Fallo))
            : Responder(await casoDeUso.FichaAsync(licencia, ct));
    }

    /// <summary>Datos básicos de una licencia (con DNI, fecha de nacimiento y email, como hoy).</summary>
    [AcceptVerbs("GET", "POST", Route = "Info_Jugador")]
    [ProducesResponseType(typeof(InfoJugadorLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult> InfoJugador(CancellationToken ct)
    {
        if (!await Autorizado("Info_Jugador", ct))
        {
            return Ok(LicenciasLegacy.InfoJugadorError("Fallo de autentificación"));
        }

        var licencia = await Limpio("numlicencia", VarianteLimpiar.A, ct);
        return licencia.Length == 0
            ? Ok(LicenciasLegacy.InfoJugadorError("Introduce en número de licencia de jugador/a"))
            : Responder(await casoDeUso.InfoJugadorAsync(licencia, ct));
    }

    /// <summary>
    /// Listado paginado de personas con licencia (con DNI, fecha de nacimiento, domicilio y email, como hoy). Credenciales
    /// en la query; filtros en el cuerpo JSON. Como el ASP, el cuerpo se lee antes que las credenciales.
    /// </summary>
    [AcceptVerbs("GET", "POST", Route = "Jugadores")]
    [ProducesResponseType(typeof(JugadoresLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult> Jugadores(CancellationToken ct)
    {
        string cuerpo;
        using (var lector = new StreamReader(Request.Body, Encoding.UTF8))
        {
            cuerpo = await lector.ReadToEndAsync(ct);
        }

        var filtro = casoDeUso.LeerFiltroJugadores(cuerpo);
        if (filtro.Error is not null || filtro.Valor is null)
        {
            return Responder(filtro);
        }

        return !await Autorizado("Jugadores", ct)
            ? Ok(LicenciasLegacy.JugadoresError(LicenciasLegacy.Fallo))
            : Ok(await casoDeUso.JugadoresAsync(filtro.Valor, ct));
    }

    /// <summary>Tarifas de licencia de una federación y año (jugador, técnico y árbitro).</summary>
    [AcceptVerbs("GET", "POST", Route = "Precios_Licencias")]
    [ProducesResponseType(typeof(PreciosLicenciasLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult> PreciosLicencias(CancellationToken ct) =>
        !await Autorizado("Precios_Licencias", ct)
            ? Ok(new PreciosLicenciasLegacy(LicenciasLegacy.Fallo, []))
            : Responder(await casoDeUso.PreciosAsync(await Limpio("Fed", VarianteLimpiar.B, ct), await Limpio("ano", VarianteLimpiar.B, ct), ct));

    /// <summary>Tarifas de licencia de una federación y año, en orden de alta. Como el ASP: credenciales, año y federación.</summary>
    [AcceptVerbs("GET", "POST", Route = "Tarifas")]
    [ProducesResponseType(typeof(TarifasLicenciaLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult> Tarifas(CancellationToken ct)
    {
        if (!await Autorizado("Tarifas", ct))
        {
            return Ok(new TarifasLicenciaLegacy(LicenciasLegacy.Fallo, []));
        }

        var anio = await Limpio("ano", VarianteLimpiar.A, ct);
        var federacion = await Limpio("federacion", VarianteLimpiar.A, ct);
        return anio.Length == 0 || federacion.Length == 0
            ? Ok(new TarifasLicenciaLegacy(LicenciasLegacy.FaltanDatos, []))
            : Responder(await casoDeUso.TarifasAsync(federacion, anio, ct));
    }

    /// <summary>Número territorial y licencia FEP de todas las fichas que lo tienen (un array sin estado, como hoy).</summary>
    [AcceptVerbs("GET", "POST", Route = "API_NumFEP_Cat")]
    [ProducesResponseType(typeof(IReadOnlyList<NumeroFepLegacy>), StatusCodes.Status200OK)]
    public async Task<ActionResult> NumerosFep(CancellationToken ct) =>
        !await Autorizado("API_NumFEP_Cat", ct)
            ? Ok(new NumerosFepErrorLegacy("Error de autentificación", []))
            : Ok(await casoDeUso.NumerosFepAsync(ct));

    /// <summary>Si existe una ficha con un DNI y una fecha de nacimiento (<c>exists</c> en texto, como hoy).</summary>
    [AcceptVerbs("GET", "POST", Route = "usuarioRegistrado")]
    [ProducesResponseType(typeof(UsuarioRegistradoLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult<UsuarioRegistradoLegacy>> UsuarioRegistrado(CancellationToken ct) =>
        !await Autorizado("usuarioRegistrado", ct)
            ? Ok(new UsuarioRegistradoLegacy(LicenciasLegacy.Fallo, "false"))
            : Ok(await casoDeUso.UsuarioRegistradoAsync(
                await Limpio("dni", VarianteLimpiar.A, ct), await Limpio("fechaNacimiento", VarianteLimpiar.A, ct), ct));

    private ActionResult Responder<T>(Resultado<T> resultado)
    {
        if (resultado.Error is { } error)
        {
            ModelState.AddModelError(error.Campo, error.Mensaje);
            return ValidationProblem(ModelState);
        }

        return Ok(resultado.Valor);
    }
}
