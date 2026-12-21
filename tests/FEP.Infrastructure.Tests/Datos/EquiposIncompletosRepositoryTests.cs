using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>Equipos que no llegan al mínimo al cierre, contra el SQL Server temporal (128-competicion-equipos-incompletos.sql).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class EquiposIncompletosRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<IReadOnlyList<EquipoIncompletoFila>> Incompletos(DateTime desde, DateTime hasta)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await ambito.ServiceProvider.GetRequiredService<IEquiposIncompletosRepository>().IncompletosAsync(desde, hasta, default);
    }

    [FactConDocker]
    public async Task Trae_los_equipos_no_borrados_que_no_llegan_al_minimo_de_su_genero_en_los_torneos_cerrados_en_el_intervalo()
    {
        var r = await Incompletos(new DateTime(2031, 9, 15, 11, 0, 0), new DateTime(2031, 9, 15, 13, 0, 0));

        Assert.Equal([74811, 74813], r.Select(e => e.Id));
        var m = r[0];
        Assert.Equal((7481, "Cto. Equipos Minimo Prueba", "M", 2, 4, "equipo74811@ejemplo.test"), (m.IdTorneo, m.Torneo, m.Genero, m.Jugadores, m.Minimo, m.Email));
        Assert.Equal((new DateTime(2031, 9, 15, 12, 0, 0), 2, "CLUBES"), (m.FinInscripcion!.Value, m.NumEquipo, m.ClaseEquipos));
        Assert.Equal((1, 2), (r[1].Jugadores, r[1].Minimo));
    }

    [FactConDocker]
    public async Task Antes_del_cierre_no_trae_nada()
    {
        Assert.Empty(await Incompletos(new DateTime(2031, 9, 15, 11, 0, 0), new DateTime(2031, 9, 15, 12, 0, 0)));
    }
}
