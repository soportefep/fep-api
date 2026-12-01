using FEP.Application.Federacion;
using FEP.Application.Integraciones;
using FEP.Application.Territorios;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de territorios, federaciones y credenciales de la API antigua contra el SQL Server temporal.</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class TerritoriosRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Usar<T>(Func<IServiceProvider, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider);
    }

    [FactConDocker]
    public async Task Los_paises_salen_todos_ordenados_por_identificador()
    {
        var paises = await Usar(s => s.GetRequiredService<ITerritoriosRepository>().ObtenerPaisesAsync(default));

        Assert.Equal(["España", "Francia", "Portugal"], paises.Select(p => p.Nombre));
    }

    [FactConDocker]
    public async Task Las_comunidades_excluyen_las_de_identificador_20_o_mayor()
    {
        var comunidades = await Usar(s => s.GetRequiredService<ITerritoriosRepository>().ObtenerComunidadesAsync(default));

        Assert.Equal([1, 2, 13], comunidades.Select(c => c.Id));
    }

    [FactConDocker]
    public async Task Las_provincias_excluyen_la_0_y_filtran_por_comunidad()
    {
        var todas = await Usar(s => s.GetRequiredService<ITerritoriosRepository>().ObtenerProvinciasAsync(null, default));
        var andalucia = await Usar(s => s.GetRequiredService<ITerritoriosRepository>().ObtenerProvinciasAsync(1, default));

        Assert.Equal([28, 29, 41, 50], todas.Select(p => p.Id));
        Assert.Equal(["Málaga", "Sevilla"], andalucia.Select(p => p.Nombre));
    }

    [FactConDocker]
    public async Task Las_federaciones_son_las_menores_de_100_sin_columnas_sensibles()
    {
        var federaciones = await Usar(s => s.GetRequiredService<IFederacionesRepository>().ObtenerFederacionesAsync(default));

        Assert.Equal([0, 1, 13], federaciones.Select(f => f.Id));
        Assert.Equal("Federación Andaluza (prueba)", federaciones[1].Nombre);
        Assert.Equal("https://federacion-andaluza.example", federaciones[1].Web);
    }

    [FactConDocker]
    public async Task Las_credenciales_validas_devuelven_la_federacion_sin_distinguir_mayusculas()
    {
        // La API antigua pasaba las credenciales a mayúsculas (limpiar) y la BD no distingue: hay que seguir aceptándolas.
        var exacta = await Usar(s => s.GetRequiredService<ICredencialesLegacy>().ValidarAsync("ORG-PRUEBA-AND", "clave-de-prueba-and", default));
        var mayusculas = await Usar(s => s.GetRequiredService<ICredencialesLegacy>().ValidarAsync("ORG-PRUEBA-AND", "CLAVE-DE-PRUEBA-AND", default));

        Assert.Equal(1, exacta);
        Assert.Equal(1, mayusculas);
    }

    [FactConDocker]
    public async Task Las_credenciales_incorrectas_o_vacias_no_son_validas()
    {
        var incorrecta = await Usar(s => s.GetRequiredService<ICredencialesLegacy>().ValidarAsync("ORG-PRUEBA-AND", "otra", default));
        var vacia = await Usar(s => s.GetRequiredService<ICredencialesLegacy>().ValidarAsync("", "", default));

        Assert.Null(incorrecta);
        Assert.Null(vacia);
    }
}
