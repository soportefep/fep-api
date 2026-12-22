using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>Quién puntúa en un equipo, contra el SQL Server temporal (130-competicion-puntua.sql).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class PuntuaEquiposRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Con<T>(Func<IPuntuaEquiposRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IPuntuaEquiposRepository>());
    }

    [FactConDocker]
    public async Task Trae_el_plazo_el_codigo_cuantos_puntuan_y_los_jugadores_no_borrados()
    {
        var plazo = await Con(r => r.PlazoAsync(7541, default));
        var e = await Con(r => r.EquipoAsync(75411, default));

        Assert.Equal(new DateTime(2031, 9, 20, 14, 0, 0), plazo!.FechaLimite);
        Assert.NotNull(e);
        Assert.Equal((7541, "75411-M-9191", 3, new DateTime(2031, 9, 20, 14, 0, 0), 2), (e.IdTorneo, e.Codigo, e.Puntuan, e.FechaLimite!.Value, e.NumEquipo));
        Assert.Equal([990491, 990492, 990493, 990494, 990495], e.Jugadores.Select(j => j.Licencia).Order());
        var tres = e.Jugadores.Single(j => j.Licencia == 990493);
        Assert.Equal(("Tres Puntua Prueba", "S", "S"), (tres.Nombre, tres.Puntua, tres.Variable));
        Assert.Null(await Con(r => r.EquipoAsync(75499, default)));
    }

    [FactConDocker]
    public async Task Guardar_solo_cambia_los_que_se_pueden_cambiar()
    {
        await Con(async r => { await r.GuardarAsync(75411, [990495], default); return 0; });
        var e = await Con(r => r.EquipoAsync(75411, default));

        var puntua = e!.Jugadores.ToDictionary(j => j.Licencia, j => j.Puntua);
        Assert.Equal("S", puntua[990491]);
        Assert.Equal("N", puntua[990492]);
        Assert.Equal("N", puntua[990493]);
        Assert.Equal("N", puntua[990494]);
        Assert.Equal("S", puntua[990495]);

        // Vuelve a dejarlo como estaba para las demás pruebas.
        await Con(async r => { await r.GuardarAsync(75411, [990493], default); return 0; });
    }
}
