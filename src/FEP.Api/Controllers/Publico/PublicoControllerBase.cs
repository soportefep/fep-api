using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Publico;

/// <summary>
/// Base de la superficie pública (<c>/api/v1</c>): sin sesión, solo lectura, cacheable y con límite de peticiones
/// por IP. Nunca devuelve datos personales (DNI, contacto, fecha de nacimiento, datos bancarios).
/// </summary>
[ApiController]
[AllowAnonymous]
[Produces("application/json")]
public abstract class PublicoControllerBase : ControllerBase;
