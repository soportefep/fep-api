using FEP.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace FEP.Api.Infraestructura.Salud;

/// <summary>Comprobaciones de salud que consultan el servidor, el balanceador o la monitorización.</summary>
internal static class SaludExtensions
{
    private const string Listo = "ready";

    public static IServiceCollection AddFepSalud(this IServiceCollection services)
    {
        services.AddHealthChecks().AddFepBaseDatos(Listo);
        return services;
    }

    /// <summary>
    /// <c>/health/live</c>: el proceso responde (no consulta nada; si falla, hay que reiniciar).
    /// <c>/health/ready</c>: puede atender peticiones (la BD es accesible; si falla, no se le envía tráfico).
    /// Responden 200 (Healthy) o 503 (Unhealthy) con texto plano y sin caché.
    /// </summary>
    public static IEndpointRouteBuilder MapFepSalud(this IEndpointRouteBuilder app)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains(Listo) });
        return app;
    }
}
