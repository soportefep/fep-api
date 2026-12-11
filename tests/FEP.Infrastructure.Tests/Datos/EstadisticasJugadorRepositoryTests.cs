using FEP.Application.Rankings;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de las estadísticas de jugador (Estadisticas.asp) contra el SQL Server temporal (115-rankings-estadisticas.sql).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class EstadisticasJugadorRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<IEstadisticasJugadorRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IEstadisticasJugadorRepository>());
    }

    [FactConDocker]
    public async Task Trae_la_ficha_y_la_evolucion_en_el_ranking_unico()
    {
        var d = await Repo(r => r.EstadisticasAsync(900002, default));

        Assert.NotNull(d);
        Assert.Equal(900002, d.Ficha.Licencia);
        Assert.Equal([new DateTime(2026, 11, 2), new DateTime(2026, 10, 26)], d.Historico.Select(h => h.Fecha));
        Assert.Equal(1500.40m, d.Historico[0].Puntos);
        Assert.Equal((new DateTime(2026, 11, 2), 1), (d.MejorPuesto!.Fecha, d.MejorPuesto.Posicion));
    }

    [FactConDocker]
    public async Task Sin_ficha_o_fallecido_no_hay_estadisticas()
    {
        Assert.Null(await Repo(r => r.EstadisticasAsync(999999, default)));
        Assert.Null(await Repo(r => r.EstadisticasAsync(900004, default)));
    }
}
