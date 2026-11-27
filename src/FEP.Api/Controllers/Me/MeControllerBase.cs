using FEP.Api.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Me;

/// <summary>
/// Base de la superficie de la persona con sesión (<c>/api/v1/me</c>). La persona (su ficha y sus licencias) o el
/// club salen del token (<see cref="FEP.Application.Comun.IUsuarioActual"/>), nunca de la URL: así nadie puede pedir
/// datos de otro. Sustituye a <c>/api/v1/area-privada/perfil/{licencia}</c> y <c>/area-privada/club/{id}</c>.
/// </summary>
[ApiController]
[Authorize(Policy = Politicas.UsuarioFep)]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class MeControllerBase : ControllerBase;
