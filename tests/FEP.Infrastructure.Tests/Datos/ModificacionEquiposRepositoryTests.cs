using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de modificar un equipo contra el SQL Server temporal (115-competicion-equipos-eliminar.sql, torneos 7401 y 7408;
/// 133-competicion-modificar-equipo.sql, torneo 7531).</summary>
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

    [FactConDocker]
    public async Task Guardar_da_de_baja_y_alta_recalcula_los_puntos_renumera_el_club_y_deja_historial()
    {
        // Como Camp_Equipos_Equipo_Intro.asp: los que siguen conservan sus puntos, el nuevo entra con 0, el equipo suma los de
        // sus 2 mejores (200 + 100 = 300) y, como el club tiene dos equipos masculinos, se renumeran por puntos: el 75312
        // (450) pasa a ser el Equipo 1 y el 75311 el Equipo 2. El de otro club no se toca.
        var nuevo = new JugadorNuevoFila(990537, "Siete", "Modificar", "Prueba", "ESP", "00000000T", new DateTime(1990, 5, 4),
            "600000000", "siete@ejemplo.test", 0m, "ABS", "M");
        var cambios = new GuardadoEquipo(
            75311, 7531, "0280002", "M", PorClubes: true, JugadoresPuntuan: 2, new DateTime(2031, 9, 1, 10, 30, 0),
            "J", 990532, "Dos Modificar Prueba", "600000000", "equipo@ejemplo.test", null,
            [0, 0, 0, 0, 0], Quitar: [990531], Nuevos: [nuevo], IdAcceso: 7);

        Assert.True(await Repo(r => r.GuardarAsync(cambios, default)));
        Assert.False(await Repo(r => r.GuardarAsync(cambios with { Id = 75399 }, default)));

        await using var conexion = new SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        async Task<string> Texto(string sql)
        {
            await using var cmd = new SqlCommand(sql, conexion);
            await using var lector = await cmd.ExecuteReaderAsync();
            List<string> filas = [];
            while (await lector.ReadAsync())
            {
                filas.Add(string.Join(" ", Enumerable.Range(0, lector.FieldCount).Select(i => lector.IsDBNull(i) ? "-" : Convert.ToString(lector.GetValue(i), System.Globalization.CultureInfo.InvariantCulture))));
            }
            return string.Join(" | ", filas);
        }

        Assert.Equal("75311 2 300.00 990532 | 75312 1 450.00 - | 75313 0 100.00 -",
            await Texto("SELECT IdEquipo, NumEquipo, Puntos, LicenciaCapitan FROM dbo.SFEP_Inscripciones_Equipos WHERE IdPrueba = 7531 ORDER BY IdEquipo"));
        Assert.Equal("990531 S 300.00 - - | 990532 N 200.00 - - | 990533 N 100.00 - - | 990537 N 0.00 ESP M",
            await Texto("SELECT NumLicencia, Borrado, Puntos, Nacionalidad, Genero FROM dbo.SFEP_Inscripciones_Equipos_Jugadores WHERE IdEquipo = 75311 ORDER BY NumLicencia"));
        Assert.Equal("7 Dos Modificar Prueba 990532 Dos Modificar Prueba | 7 Dos Modificar Prueba 990533 Tres Modificar Prueba | 7 Dos Modificar Prueba 990537 Siete Modificar Prueba",
            await Texto("SELECT IdAcceso, Capitan, Licencia, Jugador FROM dbo.SFEP_Inscripciones_Equipos_Historial WHERE IdEquipo = 75311 ORDER BY Licencia"));
    }
}

