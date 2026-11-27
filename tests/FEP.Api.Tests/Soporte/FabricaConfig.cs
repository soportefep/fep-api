using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace FEP.Api.Tests.Soporte;

/// <summary>Crea una API en memoria con valores de configuración propios del test (sobre la base de <see cref="FabricaApi"/>).</summary>
internal static class FabricaConfig
{
    public static WebApplicationFactory<Program> Con(this FabricaApi fabrica, params (string Clave, string Valor)[] valores) =>
        fabrica.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(valores.Select(v => new KeyValuePair<string, string?>(v.Clave, v.Valor)))));
}
