using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>Equipos de la Copa sin pagar con tarjeta, contra el SQL Server temporal (131-competicion-copa-sin-pagar.sql).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class CopaSinPagarRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Con<T>(Func<ICopaSinPagarRepository, Task<T>> consulta)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await consulta(ambito.ServiceProvider.GetRequiredService<ICopaSinPagarRepository>());
    }

    [FactConDocker]
    public async Task Del_pedido_trae_solo_los_que_siguen_sin_pagar()
    {
        var r = await Con(s => s.DelPedidoAsync(75010, false, default));

        var e = Assert.Single(r);
        Assert.Equal((75011, 7501, "Copa Sin Pagar Prueba", "Madrid Sin Pagar", "M", 2), (e.IdEquipo, e.IdTorneo, e.Torneo, e.NombreEquipo, e.Genero, e.Categoria));
        Assert.Equal((160m, 13, "Federación de Madrid (prueba)", "equipo75011@ejemplo.test"), (e.Importe, e.IdFederacion, e.Federacion, e.Email));
        Assert.Equal(new DateTime(2031, 9, 20, 12, 0, 0), e.FinInscripcion);

        Assert.Equal([75014], (await Con(s => s.DelPedidoAsync(75011, true, default))).Select(x => x.IdEquipo));
        Assert.Empty(await Con(s => s.DelPedidoAsync(75011, false, default)));
    }

    [FactConDocker]
    public async Task Los_eliminados_son_los_de_la_federacion_con_el_pago_rechazado()
    {
        Assert.Equal([75014], (await Con(s => s.EliminadosAsync(7501, 13, default))).Select(x => x.IdEquipo));
        Assert.Equal([75016], (await Con(s => s.EliminadosAsync(7501, 1, default))).Select(x => x.IdEquipo));
        Assert.Equal(new DateTime(2031, 9, 20, 12, 0, 0), await Con(s => s.FinInscripcionAsync(7501, default)));
        Assert.Null(await Con(s => s.FinInscripcionAsync(999999, default)));
    }
}
