using FEP.Api.Infraestructura.Cache;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace FEP.Api.Controllers.Publico;

/// <summary>
/// Base de la superficie pública (<c>/api/v1</c>): sin sesión, solo lectura, con límite de peticiones por IP y caché
/// de <see cref="PoliticasCache.SegundosPublico"/> segundos (en el servidor y en navegadores y proxies). Nunca devuelve
/// datos personales (DNI, contacto, fecha de nacimiento, datos bancarios).
/// </summary>
/// <remarks>
/// Un endpoint público que no deba cachearse (p. ej. el buscador de licencias o el asistente) lo indica con
/// <c>[OutputCache(NoStore = true)]</c> y <c>[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]</c>.
/// </remarks>
[ApiController]
[AllowAnonymous]
[Produces("application/json")]
[OutputCache(PolicyName = PoliticasCache.Publico)]
[ResponseCache(Duration = PoliticasCache.SegundosPublico, Location = ResponseCacheLocation.Any)]
public abstract class PublicoControllerBase : ControllerBase;
