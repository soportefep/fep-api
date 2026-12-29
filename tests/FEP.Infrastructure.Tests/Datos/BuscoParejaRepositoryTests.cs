using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de «Busco pareja» contra el SQL Server temporal (105-competicion-busco-pareja.sql; torneos 7101 y 7102).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class BuscoParejaRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<IBuscoParejaRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IBuscoParejaRepository>());
    }

    [FactConDocker]
    public async Task El_torneo_trae_modalidad_y_fin_de_inscripcion()
    {
        var torneo = await Repo(r => r.TorneoAsync(7101, default));

        Assert.NotNull(torneo);
        Assert.Equal(("Master Menores Prueba", "MENORES", new DateTime(2031, 3, 1, 20, 0, 0)), (torneo.Nombre, torneo.Modalidad, torneo.FinInscripcion));
        Assert.Null(await Repo(r => r.TorneoAsync(6002, default)));   // no visible
    }

    [FactConDocker]
    public async Task La_lista_solo_trae_las_altas_en_estado_P_por_fecha()
    {
        var lista = await Repo(r => r.DisponiblesAsync(7101, default));

        Assert.Equal([990101, 990103], lista.Select(a => a.Licencia));
        Assert.Equal(("INFANTIL", "DRIVE", "TOLEDO", "pablo@ejemplo.test"), (lista[0].Categoria, lista[0].Lado, lista[0].Provincia, lista[0].Email));
        Assert.True(await Repo(r => r.EnListaAsync(7101, 990101, default)));
        Assert.False(await Repo(r => r.EnListaAsync(7101, 990102, default)));   // inscrita (V)
    }

    [FactConDocker]
    public async Task La_clave_se_compara_exacta_y_sin_espacios_y_sin_clave_nunca_vale()
    {
        Assert.True(await Repo(r => r.ClaveCorrectaAsync(990101, "ClaveP1", default)));
        Assert.False(await Repo(r => r.ClaveCorrectaAsync(990101, "clavep1", default)));
        Assert.False(await Repo(r => r.ClaveCorrectaAsync(990102, "ClaveP1", default)));
        Assert.False(await Repo(r => r.ClaveCorrectaAsync(990103, "", default)));
    }

    [FactConDocker]
    public async Task La_situacion_trae_la_edad_los_anios_del_torneo_y_si_ya_esta_inscrito()
    {
        await using var conexion = new Microsoft.Data.SqlClient.SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        async Task Sql(string sql)
        {
            await using var orden = conexion.CreateCommand();
            orden.CommandText = sql;
            await orden.ExecuteNonQueryAsync();
        }

        const string limpiar = "DELETE FROM dbo.SFEP_Torneos_Desglose WHERE IdPrueba = 7101; DELETE FROM dbo.SFEP_Inscripciones WHERE IdPrueba = 7101;";
        await Sql(limpiar);
        try
        {
            Assert.Equal(new SituacionBuscoPareja(2014, null, false), await Repo(r => r.SituacionAsync(7101, 990101, "CADETE", default)));

            await Sql("""
                INSERT INTO dbo.SFEP_Torneos_Desglose (IdPrueba, Genero, Tipo, AnoMin, AnoMax, Borrado, DosCategorias) VALUES
                    (7101, 'M', 'CADETE', 2015, 2016, 'N', 'S'), (7101, 'M', 'JUNIOR', 2013, 2014, 'N', 'N'), (7101, 'M', 'OTRA', 1990, 2014, 'S', 'S');
                INSERT INTO dbo.SFEP_Inscripciones (IdPrueba, Jug1_Licencia, Jug2_Licencia, Categoria, Borrado) VALUES
                    (7101, 990103, 990101, 'INFANTIL', 'N'), (7101, 990102, 990103, 'CADETE', 'S');
                """);
            Assert.Equal(new SituacionBuscoPareja(2014, 2013, true), await Repo(r => r.SituacionAsync(7101, 990101, "INFANTIL", default)));
            Assert.Equal(new SituacionBuscoPareja(2014, 2013, false), await Repo(r => r.SituacionAsync(7101, 990101, "CADETE", default)));   // puede jugar dos
            Assert.True((await Repo(r => r.SituacionAsync(7101, 990101, "JUNIOR", default))).YaInscrito);                                      // no puede
            Assert.False((await Repo(r => r.SituacionAsync(7101, 990102, "CADETE", default))).YaInscrito);                                     // inscripción borrada
        }
        finally
        {
            await Sql(limpiar);
        }
    }

    [FactConDocker]
    public async Task Alta_cambio_contacto_y_baja()
    {
        var fecha = new DateTime(2031, 2, 10, 12, 0, 0);
        var id = await Repo(r => r.CrearAsync(new NuevaAltaBuscoPareja(
            7101, 990102, "IRENE MENOR ENSAYO", "F", "CADETE", "AMBOS", "MADRID", "irene@ejemplo.test", "Otra vez", fecha), default));
        Assert.True(id > 0);

        await Repo(async r => { await r.ModificarAsync(new CambioAltaBuscoPareja(id, "JUNIOR", "REVES", "SORIA", "irene2@ejemplo.test", null), default); return 0; });
        var alta = await Repo(r => r.AltaAsync(id, default));
        Assert.Equal(("JUNIOR", "REVES", "SORIA", "irene2@ejemplo.test", (string?)null, "P"),
            (alta!.Categoria, alta.Lado, alta.Provincia, alta.Email, alta.Observaciones, alta.Estado));

        await Repo(async r => { await r.GuardarContactoAsync(new NuevoContactoBuscoPareja(id, 990101, "PABLO MENOR PRUEBA", "pablo@ejemplo.test", "Hola", fecha), default); return 0; });
        var recientes = await Repo(r => r.ContactosRecientesAsync(id, 990101, "pablo@ejemplo.test", fecha.AddDays(-1), default));
        Assert.Equal(new ContactosRecientes(1, 1, 1, 1), recientes);
        var antiguos = await Repo(r => r.ContactosRecientesAsync(id, 990101, "pablo@ejemplo.test", fecha.AddMinutes(1), default));
        Assert.Equal(new ContactosRecientes(0, 0, 0, 0), antiguos);

        await Repo(async r => { await r.BajaAsync(id, fecha.AddDays(1), default); return 0; });
        Assert.Equal("B", (await Repo(r => r.AltaAsync(id, default)))!.Estado);
    }
}
