using FEP.Application.Formacion;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Application;

/// <summary>Registro de los servicios de la capa de aplicación.</summary>
public static class DependencyInjection
{
    /// <summary>Registra los casos de uso de todos los módulos.</summary>
    public static IServiceCollection AddFepApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Formación
        services.AddScoped<ObtenerConvocatoriasAbiertas>();

        return services;
    }
}
