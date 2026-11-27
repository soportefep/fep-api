using FEP.Api.Controllers;
using FEP.Api.Controllers.Gestion;
using FEP.Api.Controllers.Legacy;
using FEP.Api.Controllers.Me;
using FEP.Api.Controllers.Partners;
using FEP.Api.Controllers.Publico;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Tests.Soporte;

// Controladores SOLO para tests: comprueban que cada base de superficie aplica su seguridad.
// No forman parte de la API (viven en el ensamblado de tests y solo los registra FabricaApi).

[Route(RutasApi.Publico + "/prueba-superficie")]
public sealed class PruebaPublicoController : PublicoControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { superficie = "publico" });
}

/// <summary>Devuelve un contador que sube en cada ejecución: si dos peticiones dan el mismo valor, la segunda salió de la caché.</summary>
[Route(RutasApi.Publico + "/prueba-cache")]
public sealed class PruebaCacheController : PublicoControllerBase
{
    private static int _ejecuciones;

    [HttpGet]
    public IActionResult Get() => Ok(new { ejecucion = Interlocked.Increment(ref _ejecuciones) });
}

[Route(RutasApi.Me + "/prueba-superficie")]
public sealed class PruebaMeController : MeControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok();
}

[Route(RutasApi.Gestion + "/prueba-superficie")]
public sealed class PruebaGestionController : GestionControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok();
}

[Route(RutasApi.Partners + "/prueba-superficie")]
public sealed class PruebaPartnersController : PartnersControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok();
}

[Route(RutasApi.Legacy + "/PruebaSuperficie")]
public sealed class PruebaLegacyController : LegacyControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok();
}
