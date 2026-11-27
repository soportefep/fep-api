using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace FEP.Api.Infraestructura.Limites;

/// <summary>Nombres de las políticas de límite de peticiones que pueden usar los endpoints (<c>[EnableRateLimiting]</c>).</summary>
public static class PoliticasLimite
{
    /// <summary>Búsquedas que devuelven datos personales (buscador de licencias, verificación de licencia…).</summary>
    public const string BusquedaSensible = "busqueda-sensible";
}

/// <summary>
/// Límite de peticiones por IP: uno global para toda la API (salvo <c>/health</c>) y políticas más estrictas para
/// endpoints concretos. Al superarlo se responde 429 en ProblemDetails con la cabecera <c>Retry-After</c>.
/// </summary>
internal static class LimitesExtensions
{
    public static IServiceCollection AddFepLimites(this IServiceCollection services, IConfiguration configuracion)
    {
        services.AddOptions<LimitesOptions>()
            .Bind(configuracion.GetSection(LimitesOptions.Seccion))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>().Configure<IOptions<LimitesOptions>>((o, limites) =>
        {
            var l = limites.Value;
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                http.Request.Path.StartsWithSegments("/health")
                    ? RateLimitPartition.GetNoLimiter("salud")
                    : PorMinuto(Ip(http), l.PeticionesPorMinuto));

            o.AddPolicy(PoliticasLimite.BusquedaSensible, http => PorMinuto(Ip(http), l.BusquedasSensiblesPorMinuto));

            o.OnRejected = async (contexto, ct) =>
            {
                var http = contexto.HttpContext;
                if (contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
                {
                    http.Response.Headers.RetryAfter = ((int)Math.Ceiling(espera.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await http.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = http,
                    ProblemDetails = { Status = StatusCodes.Status429TooManyRequests, Title = "Demasiadas peticiones. Espera un momento y vuelve a intentarlo." },
                }).ConfigureAwait(false);
            };
        });

        return services;
    }

    private static string Ip(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "desconocida";

    private static RateLimitPartition<string> PorMinuto(string clave, int permitidas) =>
        RateLimitPartition.GetFixedWindowLimiter(clave, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitidas,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
}
