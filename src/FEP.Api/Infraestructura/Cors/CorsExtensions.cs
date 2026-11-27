using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;

namespace FEP.Api.Infraestructura.Cors;

/// <summary>
/// CORS: solo las webs de <see cref="CorsFepOptions.OrigenesPermitidos"/> pueden leer las respuestas desde el navegador,
/// y solo con GET/HEAD (lo público). La zona privada de la web va por su BFF (servidor a servidor), sin CORS.
/// </summary>
internal static class CorsExtensions
{
    public static IServiceCollection AddFepCors(this IServiceCollection services, IConfiguration configuracion)
    {
        services.AddOptions<CorsFepOptions>()
            .Bind(configuracion.GetSection(CorsFepOptions.Seccion))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IOptions<CorsFepOptions>>((cors, fep) =>
            cors.AddDefaultPolicy(p => p
                .WithOrigins([.. fep.Value.OrigenesPermitidos])
                .WithMethods("GET", "HEAD")
                .WithHeaders("Accept", "Accept-Language", "Content-Type", "If-None-Match")
                .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));

        return services;
    }
}
