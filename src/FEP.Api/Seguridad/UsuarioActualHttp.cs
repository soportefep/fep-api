using System.Security.Claims;
using FEP.Application.Comun;

namespace FEP.Api.Seguridad;

/// <summary>Lee la identidad del token de la petición en curso (claims que emite FEP.Identity).</summary>
internal sealed class UsuarioActualHttp(IHttpContextAccessor accesor) : IUsuarioActual
{
    private static readonly IReadOnlySet<string> SinLicencias = new HashSet<string>();

    private ClaimsPrincipal? Principal => accesor.HttpContext?.User;

    public bool Autenticado => Principal?.Identity?.IsAuthenticated == true;

    public string? Id => Principal?.FindFirstValue("sub");

    public string? Licencia => Principal?.FindFirstValue("licencia");

    public IReadOnlySet<string> TiposLicencia =>
        Principal?.FindAll("tipo_licencia").Select(c => c.Value).ToHashSet(StringComparer.OrdinalIgnoreCase)
        ?? SinLicencias;

    public string? IdClub => Principal?.FindFirstValue("club");

    public int? IdFederacion =>
        int.TryParse(Principal?.FindFirstValue("federacion"), out var id) ? id : null;

    public bool EsFep => IdFederacion == 0;

    public bool TieneRol(string rol) => Principal?.IsInRole(rol) == true;

    public bool TienePermiso(string permiso) =>
        TieneRol(Roles.AdminFep) || Principal?.HasClaim("permiso", permiso) == true;
}
