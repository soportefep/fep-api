using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>Excel de posibles clasificados de la Copa, contra el SQL Server temporal (129-competicion-excel-copa.sql).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class ExcelCopaRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<ExcelCopaTorneoFila?> Torneo(int id)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await ambito.ServiceProvider.GetRequiredService<IExcelCopaRepository>().TorneoAsync(id, default);
    }

    [FactConDocker]
    public async Task Trae_la_Copa_por_el_circuito_con_las_claves_de_sus_federaciones()
    {
        var t = await Torneo(7491);

        Assert.NotNull(t);
        Assert.Equal(("Copa Excel Prueba", "S", true), (t.Torneo, t.Visible, t.Copa));
        Assert.Equal(new DateTime(2031, 9, 15, 23, 59, 0), t.FinInscripcion);
        Assert.Equal(
            [(13, "CLAVE-EXCEL-MAD", "madrid7491@ejemplo.test"), (1, "CLAVE-EXCEL-AND", (string?)null)],
            t.Accesos.OrderBy(a => a.IdAcceso).Select(a => (a.IdFederacion, a.Clave, a.Email)));
        Assert.Contains("Madrid", t.Accesos.Single(a => a.IdFederacion == 13).Federacion, StringComparison.Ordinal);
    }

    [FactConDocker]
    public async Task Otro_circuito_no_es_de_la_Copa_y_un_torneo_que_no_existe_da_null()
    {
        Assert.False((await Torneo(7492))!.Copa);
        Assert.Null(await Torneo(7499));
    }
}
