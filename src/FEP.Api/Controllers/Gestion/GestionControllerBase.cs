using FEP.Api.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Gestion;

/// <summary>
/// Base de la superficie de gestión (<c>/api/v1/gestion</c>): personal FEP y federaciones autonómicas, con 2FA.
/// Cada acción exige además su permiso (<c>[Authorize(Policy = Permisos.Politica(Permisos.Fichas))]</c>) y los casos
/// de uso filtran por la federación del usuario (la FEP, 0, ve todas). Toda escritura queda auditada.
/// </summary>
[ApiController]
[Authorize(Policy = Politicas.Gestion)]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class GestionControllerBase : ControllerBase;
