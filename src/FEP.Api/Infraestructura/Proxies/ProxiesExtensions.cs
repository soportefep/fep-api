using System.ComponentModel.DataAnnotations;
using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace FEP.Api.Infraestructura.Proxies;

/// <summary>
/// Sección <c>Proxies</c>: servidores propios (la web pública y FEP.Gestion) que llaman a la API en nombre de un visitante
/// y mandan su IP en <c>X-Forwarded-For</c>. Solo a ellos se les cree esa cabecera; a cualquier otro, no.
/// </summary>
public sealed class ProxiesOptions : IValidatableObject
{
    public const string Seccion = "Proxies";

    /// <summary>IP de cada servidor de confianza, p. ej. <c>10.0.0.12</c>. El propio equipo (localhost) siempre lo es.</summary>
    public IList<string> Conocidos { get; init; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var ip in Conocidos.Where(ip => !IPAddress.TryParse(ip, out _)))
        {
            yield return new ValidationResult($"IP de proxy no válida: '{ip}'. Debe ser una IP, sin máscara ni puerto.", [nameof(Conocidos)]);
        }
    }
}

/// <summary>
/// IP real del visitante: cuando la petición viene de un proxy conocido, la conexión pasa a tener la IP de
/// <c>X-Forwarded-For</c> (solo el último salto). Así los límites por IP cuentan a cada persona y no al servidor de la web,
/// por el que pasan todas. Si la cabecera llega de otra IP, se ignora: nadie puede hacerse pasar por otro.
/// </summary>
internal static class ProxiesExtensions
{
    public static IServiceCollection AddFepProxies(this IServiceCollection services, IConfiguration configuracion)
    {
        services.AddOptions<ProxiesOptions>()
            .Bind(configuracion.GetSection(ProxiesOptions.Seccion))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<ForwardedHeadersOptions>().Configure<IOptions<ProxiesOptions>>((o, proxies) =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
            o.ForwardLimit = 1;
            o.RequireHeaderSymmetry = false;
            o.KnownIPNetworks.Clear();
            o.KnownProxies.Clear();
            o.KnownProxies.Add(IPAddress.Loopback);
            o.KnownProxies.Add(IPAddress.IPv6Loopback);
            foreach (var ip in proxies.Value.Conocidos)
            {
                o.KnownProxies.Add(IPAddress.Parse(ip));
            }
        });
        return services;
    }
}
