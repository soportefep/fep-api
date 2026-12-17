using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de las alineaciones contra el SQL Server temporal (120-competicion-alineaciones.sql; torneo 7402).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class AlineacionesEquiposRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<IAlineacionesEquiposRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IAlineacionesEquiposRepository>());
    }

    private Task<bool> Guardar(int equipo, int lado, int rival, int licencia1, int licencia2) => Repo(async r =>
    {
        static JugadorAlineacionFila J(int licencia) => new(licencia, "JUGADOR", null, null, 0, null, true);
        await r.GuardarAsync(new(equipo, 7402, "M", "VETERANOS", "Final", 1, 1, 1, lado, rival, new DateTime(2031, 6, 8, 9, 30, 0),
            [(J(licencia1), J(licencia2))]), default);
        return true;
    });

    [FactConDocker]
    public async Task El_equipo_trae_su_torneo_y_su_codigo()
    {
        var e = await Repo(r => r.EquipoAsync(74021, default));
        Assert.NotNull(e);
        Assert.Equal((7402, "74021-M-1111", "Maximo Masculino", 2031), (e.IdTorneo, e.Codigo, e.NombreEquipo, e.Anio));
        Assert.Null(await Repo(r => r.EquipoAsync(-1, default)));
    }

    [FactConDocker]
    public async Task Cada_equipo_guarda_su_lado_sin_tocar_el_del_otro()
    {
        await Guardar(74021, 1, 74022, 11, 12);
        await Guardar(74022, 2, 74021, 21, 22);
        await Guardar(74021, 1, 74022, 13, 14);   // la cambia

        Assert.Equal((13, 14), (await Repo(r => r.GuardadasAsync(74021, 7402, default))).Select(p => (p.Licencia1!.Value, p.Licencia2!.Value)).Single());
        Assert.Equal((21, 22), (await Repo(r => r.GuardadasAsync(74022, 7402, default))).Select(p => (p.Licencia1!.Value, p.Licencia2!.Value)).Single());

        await using var conexion = new SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        await using var historico = new SqlCommand("SELECT COUNT(*) FROM dbo.SFEP_Torneos_Alineaciones WHERE IdEquipo IN (74021, 74022)", conexion);
        Assert.Equal(3, await historico.ExecuteScalarAsync());
    }
}
