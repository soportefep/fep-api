using FEP.Api.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Legacy;

/// <summary>
/// Base de la fachada TEMPORAL de la API antigua (<c>/API/Produccion/&lt;Operacion&gt;</c>): mismas rutas, mismo
/// sobre de respuesta y mismos códigos, para no romper a los integradores mientras migran a <c>/api/partners/v1</c>.
/// Usa los mismos casos de uso que las superficies nuevas.
/// </summary>
/// <remarks>
/// Acepta <c>Org_id</c>/<c>Secret_Key</c> (política <see cref="Politicas.Legacy"/>), registra el uso por integrador
/// y no admite operaciones nuevas. Las operaciones inseguras (<c>ResultadoTPV</c>, <c>Ligas_ControlAcceso</c>) no se
/// reproducen.
/// </remarks>
[ApiController]
[Authorize(Policy = Politicas.Legacy)]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class LegacyControllerBase : ControllerBase;
