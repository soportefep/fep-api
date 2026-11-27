using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests;

/// <summary>
/// Arranca la API en memoria para los tests. Garantiza que NUNCA se usa una base de datos real:
/// <list type="bullet">
/// <item>Entorno «Testing»: no se cargan los user-secrets de desarrollo (donde podría haber una cadena real).</item>
/// <item>La cadena <c>ConnectionStrings:FEP</c> se fuerza a vacía como última fuente de configuración.</item>
/// </list>
/// Además registra los controladores de prueba de este proyecto (carpeta <c>Soporte/</c>).
/// </summary>
public sealed class FabricaApi : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = "" }));

        builder.ConfigureServices(services =>
            services.AddMvcCore().AddApplicationPart(typeof(FabricaApi).Assembly));
    }
}
