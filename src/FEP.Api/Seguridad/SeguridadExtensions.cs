using FEP.Application.Comun;

namespace FEP.Api.Seguridad;

/// <summary>Registro de la autorización y del usuario actual.</summary>
internal static class SeguridadExtensions
{
    /// <summary>
    /// Políticas por superficie y por permiso de gestión. La autenticación (validar los tokens de FEP.Identity y las
    /// credenciales Org_id/Secret_Key de la fachada Legacy) se añade aquí en los pasos 15 y 19. Hasta entonces, un
    /// endpoint protegido responde siempre 401: nada queda abierto por error.
    /// </summary>
    public static IServiceCollection AddFepSeguridad(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<IUsuarioActual, UsuarioActualHttp>();

        // Provisional hasta FEP.Identity: nadie se autentica y lo protegido responde 401.
        services.AddAuthentication(SinAutenticacionHandler.Esquema)
            .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, SinAutenticacionHandler>(
                SinAutenticacionHandler.Esquema, null);

        var autorizacion = services.AddAuthorizationBuilder()
            .AddPolicy(Politicas.UsuarioFep, p => p
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Jugador, Roles.Tecnico, Roles.Arbitro, Roles.Club))
            .AddPolicy(Politicas.Gestion, p => p
                .RequireAuthenticatedUser()
                .RequireRole(Roles.AdminFep, Roles.PersonalFep, Roles.FederacionAutonomica)
                .RequireClaim("amr", "mfa"))
            .AddPolicy(Politicas.Partner, p => p
                .RequireAuthenticatedUser()
                .RequireClaim("client_id")
                .RequireClaim("federacion"))
            .AddPolicy(Politicas.Legacy, p => p
                .RequireAuthenticatedUser()
                .RequireClaim("org_id"));

        foreach (var permiso in Permisos.Todos)
        {
            autorizacion.AddPolicy(Permisos.Politica(permiso), p => p
                .RequireAuthenticatedUser()
                .RequireClaim("amr", "mfa")
                .RequireAssertion(c => c.User.IsInRole(Roles.AdminFep) || c.User.HasClaim("permiso", permiso)));
        }

        return services;
    }
}
