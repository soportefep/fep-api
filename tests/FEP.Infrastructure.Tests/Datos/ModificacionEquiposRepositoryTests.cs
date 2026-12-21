using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de modificar un equipo contra el SQL Server temporal (115-competicion-equipos-eliminar.sql; torneos 7401 y 7408).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class ModificacionEquiposRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<IModificacionEquiposRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IModificacionEquiposRepository>());
    }

    [FactConDocker]
    public async Task Los_equipos_de_silla_se_marcan_como_de_silla()
    {
        // Como Camp_Equipos_Equipo_Modificar.asp, que manda los del circuito SILLA a Camp_Equipos_EquipoSilla_Modificar.asp: aquí
        // se modifican en el mismo formulario, pero con la licencia de silla en lugar de la de jugador/a.
        var silla = await Repo(r => r.EquipoAsync(74081, default));
        var clubes = await Repo(r => r.EquipoAsync(74011, default));

        Assert.NotNull(silla);
        Assert.True(silla.Silla);
        Assert.False(silla.OtroProceso);
        Assert.NotNull(clubes);
        Assert.False(clubes.Silla);
    }
}
