using FEP.Api.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Partners;

/// <summary>
/// Base de la superficie de integradores (<c>/api/partners/v1</c>): OAuth2 client credentials, con la credencial en la
/// cabecera <c>Authorization</c> (nunca en la URL). Cada cliente está ligado a una federación, que filtra sus datos,
/// y cada acción exige su permiso (scope).
/// </summary>
[ApiController]
[Authorize(Policy = Politicas.Partner)]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class PartnersControllerBase : ControllerBase;
