using System.Globalization;
using System.Threading.RateLimiting;
using FEP.Application.Asistente;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace FEP.Api.Infraestructura.Limites;

/// <summary>Nombres de las políticas de límite de peticiones que pueden usar los endpoints (<c>[EnableRateLimiting]</c>).</summary>
public static class PoliticasLimite
{
    /// <summary>Búsquedas que devuelven datos personales (buscador de licencias, verificación de licencia…).</summary>
    public const string BusquedaSensible = "busqueda-sensible";

    /// <summary>Chat del asistente: preguntas por minuto y por hora y por IP (<c>Asistente:PreguntasPor*</c>).</summary>
    public const string Asistente = "asistente";

    /// <summary>
    /// Altas, cambios, bajas y contactos de «Busco pareja» (escriben en la BD, mandan correos o prueban claves):
    /// <c>Limites:BuscoParejaPorMinuto</c> por IP. Los contactos tienen además su propio límite por licencia y email.
    /// </summary>
    public const string BuscoPareja = "busco-pareja";

    /// <summary>Formularios que mandan un correo a la FEP (Portal de atención al federado/a): <c>Limites:ConsultasPorMinuto</c> por IP.</summary>
    public const string Consultas = "consultas";

    /// <summary>
    /// Alineaciones de los equipos: por equipo y no por IP, porque las piden desde el servidor de la web y todos los capitanes/as
    /// llegan con la misma IP justo antes de los partidos. Los códigos equivocados se cuentan aparte, también por equipo.
    /// </summary>
    public const string Alineaciones = "alineaciones";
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
            o.AddPolicy(PoliticasLimite.BuscoPareja, http => PorMinuto(Ip(http), l.BuscoParejaPorMinuto));
            o.AddPolicy(PoliticasLimite.Consultas, http => PorMinuto(Ip(http), l.ConsultasPorMinuto));
            o.AddPolicy(PoliticasLimite.Alineaciones, http => PorMinuto("equipo-" + http.Request.RouteValues["id"], l.BusquedasSensiblesPorMinuto));
            o.AddPolicy(PoliticasLimite.Asistente, http =>
            {
                var a = http.RequestServices.GetRequiredService<OpcionesAsistente>();
                // Dos ventanas: ráfagas (por minuto) y uso sostenido (por hora).
                return RateLimitPartition.Get(Ip(http), _ => RateLimiter.CreateChained(
                    new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = a.PreguntasPorMinuto, Window = TimeSpan.FromMinutes(1) }),
                    new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = a.PreguntasPorHora, Window = TimeSpan.FromHours(1) })));
            });

            o.OnRejected = async (contexto, ct) =>
            {
                var http = contexto.HttpContext;
                if (contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
                {
                    http.Response.Headers.RetryAfter = ((int)Math.Ceiling(espera.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                var problema = new ProblemDetailsContext
                {
                    HttpContext = http,
                    ProblemDetails = { Status = StatusCodes.Status429TooManyRequests, Title = "Demasiadas peticiones. Espera un momento y vuelve a intentarlo." },
                };

                // El chat ofrece el formulario de contacto (mismo contrato que web-fep-002).
                if (http.Request.Path.StartsWithSegments("/api/v1/asistente", StringComparison.OrdinalIgnoreCase))
                {
                    problema.ProblemDetails.Extensions["urlContacto"] = http.RequestServices.GetRequiredService<OpcionesAsistente>().UrlContacto;
                }

                await http.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(problema).ConfigureAwait(false);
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
