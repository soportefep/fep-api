using Microsoft.Extensions.DependencyInjection;

namespace FEP.Application;

/// <summary>Registro de los servicios de la capa de aplicación.</summary>
public static class DependencyInjection
{
    /// <summary>Registra los casos de uso de todos los módulos (se irán añadiendo módulo a módulo).</summary>
    public static IServiceCollection AddFepApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services;
    }
}
