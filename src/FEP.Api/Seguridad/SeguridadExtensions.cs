using FEP.Application.Comun;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace FEP.Api.Seguridad;

/// <summary>Registro de la autorización y del usuario actual.</summary>
internal static class SeguridadExtensions
{
    /// <summary>
    /// Políticas por superficie y por permiso de gestión. Autenticación: la sesión de Mi Portal (licencia + clave
    /// personal, ver <see cref="SesionPortalOptions"/>) si hay clave de firma configurada; si no, ninguna y todo endpoint
    /// protegido responde 401: nada queda abierto por error. FEP.Identity (OIDC) la sustituirá más adelante.
    /// La fachada Legacy no usa estas políticas: comprueba Org_id/Secret_Key en cada operación, como la API antigua.
    /// </summary>
    public static IServiceCollection AddFepSeguridad(this IServiceCollection services, IConfiguration configuracion)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<IUsuarioActual, UsuarioActualHttp>();

        var sesion = configuracion.GetSection(SesionPortalOptions.Seccion).Get<SesionPortalOptions>() ?? new SesionPortalOptions();
        services.AddSingleton(sesion);
        services.AddSingleton<EmisorSesionPortal>();

        if (!sesion.Activa)
        {
            // Sin clave de sesión: nadie se autentica y lo protegido responde 401.
            services.AddAuthentication(SinAutenticacionHandler.Esquema)
                .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, SinAutenticacionHandler>(
                    SinAutenticacionHandler.Esquema, null);
        }
        else
        {
            // Sesión de Mi Portal: token firmado por la propia API, de vida corta, que solo guarda el servidor de la web.
            // El de Mi Portal y Mi Club no lleva «amr=mfa» (nunca da acceso a gestión); el de gestión (FEP.Gestion) sí, y solo
            // tras el código por correo. Ninguno lleva «client_id» (nunca abren partners).
            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(o =>
                {
                    o.MapInboundClaims = false;
                    o.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidIssuer = SesionPortalOptions.Emisor,
                        ValidAudience = SesionPortalOptions.Audiencia,
                        IssuerSigningKey = sesion.ClaveFirma(),
                        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        RequireExpirationTime = true,
                        ClockSkew = TimeSpan.FromSeconds(30),
                        NameClaimType = "name",
                        RoleClaimType = "role",
                    };
                });
        }

        var autorizacion = services.AddAuthorizationBuilder()
            .AddPolicy(Politicas.UsuarioFep, p => p
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Jugador, Roles.Tecnico, Roles.Arbitro, Roles.Club))
            .AddPolicy(Politicas.Federado, p => p
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Jugador, Roles.Tecnico, Roles.Arbitro))
            .AddPolicy(Politicas.ClubSesion, p => p
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Club)
                .RequireClaim("club"))
            .AddPolicy(Politicas.Gestion, p => p
                .RequireAuthenticatedUser()
                .RequireRole(Roles.AdminFep, Roles.PersonalFep, Roles.FederacionAutonomica)
                .RequireClaim("amr", "mfa"))
            .AddPolicy(Politicas.Partner, p => p
                .RequireAuthenticatedUser()
                .RequireClaim("client_id")
                .RequireClaim("federacion"));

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
