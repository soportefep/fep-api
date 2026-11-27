using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Webhooks;

/// <summary>
/// Base de las llamadas servidor a servidor de terceros (<c>/api/v1/webhooks</c>). No hay usuario: cada controlador
/// verifica el origen (p. ej. firma HMAC-SHA256 de Redsys) antes de hacer nada, y es idempotente porque el tercero
/// puede repetir la llamada.
/// </summary>
[ApiController]
[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class WebhooksControllerBase : ControllerBase;
