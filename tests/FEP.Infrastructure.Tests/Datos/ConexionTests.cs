using FEP.Infrastructure.Datos;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>La conexión y la comprobación de salud de la API funcionan contra un SQL Server real (temporal).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class ConexionTests(BaseDatosPruebas bd)
{
    private ServiceProvider Servicios(string cadena)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = cadena })
            .Build();
        var servicios = new ServiceCollection().AddLogging();
        servicios.AddFepInfrastructure(configuracion);
        servicios.AddHealthChecks().AddFepBaseDatos();
        return servicios.BuildServiceProvider();
    }

    [FactConDocker]
    public async Task La_fabrica_abre_conexiones_a_la_BD()
    {
        await using var servicios = Servicios(bd.CadenaConexion);

        await using var conexion = await servicios.GetRequiredService<IDbConnectionFactory>().AbrirAsync();

        Assert.Equal(BaseDatosPruebas.NombreBd, conexion.Database);
    }

    [FactConDocker]
    public async Task Con_la_BD_accesible_la_salud_es_Healthy()
    {
        await using var servicios = Servicios(bd.CadenaConexion);

        var informe = await servicios.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        Assert.Equal(HealthStatus.Healthy, informe.Status);
    }

    [FactConDocker]
    public async Task Con_la_BD_inaccesible_la_salud_es_Unhealthy_sin_detalles_internos()
    {
        // Puerto cerrado en local: falla rápido y sin datos del servidor en el mensaje.
        await using var servicios = Servicios("Server=127.0.0.1,1;Database=x;User Id=x;Password=x;Connect Timeout=2;TrustServerCertificate=True");

        var informe = await servicios.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        Assert.Equal(HealthStatus.Unhealthy, informe.Status);
        Assert.Equal("No se puede conectar con la base de datos.", informe.Entries["base-datos"].Description);
    }
}
