using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>
/// SQL de la preinscripción de clubes contra el SQL Server temporal (115-competicion-equipos-eliminar.sql). Cada prueba
/// crea su torneo (7451) y lo borra al acabar, para no cambiar los listados que cuentan otras pruebas.
/// </summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class PreinscripcionesRepositoryTests(BaseDatosPruebas bd) : IAsyncLifetime
{
    private const int Torneo = 7451;
    private const string Limpiar = """
        DELETE FROM dbo.SFEP_TorneosEquipos_Acesso WHERE IdPrueba = 7451;
        DELETE FROM dbo.SFEP_Torneos_Equipos_Participantes WHERE IdPrueba = 7451;
        DELETE FROM dbo.SFEP_Torneos WHERE IdPrueba = 7451;
        DELETE FROM dbo.SFEP_Clubes WHERE IdClub = '1111111';
        """;

    public async Task InitializeAsync()
    {
        if (Soporte.Docker.Disponible)
        {
            await Sql(Limpiar + """
                INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, FechaPreInscripcion,
                    ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], ClaseEquipos, Preinscripcion)
                VALUES (7451, 745, 0, 'Cto. Preinscripciones Prueba', '2031-06-08', '2031-06-10', '2031-05-20T12:00:00', '2031-04-20T14:00:00',
                    'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'S', 2031, 'CLUBES', 'S');
                INSERT INTO dbo.SFEP_Clubes (IdClub, Club, Independiente, Baja, Borrado) VALUES ('1111111', 'TODOS LOS EQUIPOS', 'N', 'N', 'N');
                UPDATE dbo.SFEP_Federaciones SET ContadorPasarela = 500 WHERE IdFederacion = 0 AND ContadorPasarela IS NULL;
                """);
        }
    }

    public async Task DisposeAsync()
    {
        if (Soporte.Docker.Disponible)
        {
            await Sql(Limpiar);
        }
    }

    private async Task Sql(string sql)
    {
        await using var conexion = new SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        await using var orden = new SqlCommand(sql, conexion);
        await orden.ExecuteNonQueryAsync();
    }

    private async Task<object?> Valor(string sql)
    {
        await using var conexion = new SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        await using var orden = new SqlCommand(sql, conexion);
        return await orden.ExecuteScalarAsync();
    }

    private async Task<T> Repo<T>(Func<IPreinscripcionesRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IPreinscripcionesRepository>());
    }

    private static NuevaPreinscripcion Nueva(string codigo) => new(Torneo, "0280001", "Club de Pádel Ejemplo", "00000009X", "Responsable Prueba",
        "responsable@ejemplo.invalid", "600000000", codigo, 2, 1, 0, 555m, new DateTime(2031, 4, 1, 10, 0, 0));

    [FactConDocker]
    public async Task El_torneo_trae_los_dos_plazos_y_todos_los_equipos_no_lo_cierra_aunque_haya_un_club_con_ese_numero()
    {
        await Sql("INSERT INTO dbo.SFEP_Torneos_Equipos_Participantes (IdPrueba, Genero, Categoria, Equipo) VALUES (7451, 'M', 'ABSOLUTO', '1111111');");

        var t = await Repo(r => r.TorneoAsync(Torneo, default));

        Assert.NotNull(t);
        Assert.Equal((new DateTime(2031, 4, 20, 14, 0, 0), new DateTime(2031, 5, 20, 12, 0, 0)), (t.FinPreinscripcion!.Value, t.FinInscripcion!.Value));
        Assert.Equal(["1111111"], t.Participantes);
        Assert.False(t.ConClubesConcretos);
    }

    [FactConDocker]
    public async Task Con_un_club_en_la_lista_el_torneo_es_cerrado()
    {
        await Sql("INSERT INTO dbo.SFEP_Torneos_Equipos_Participantes (IdPrueba, Genero, Categoria, Equipo) VALUES (7451, 'M', 'ABSOLUTO', '0280001');");

        Assert.True((await Repo(r => r.TorneoAsync(Torneo, default)))!.ConClubesConcretos);
        Assert.Equal(["0280001"], (await Repo(r => r.ClubesAsync(Torneo, false, false, 2031, default))).Select(c => c.IdClub));
    }

    [FactConDocker]
    public async Task Dos_envios_a_la_vez_del_mismo_club_solo_guardan_uno_y_no_gastan_otro_pedido()
    {
        var antes = Convert.ToInt32(await Valor("SELECT ContadorPasarela FROM dbo.SFEP_Federaciones WHERE IdFederacion = 0"), System.Globalization.CultureInfo.InvariantCulture);
        async Task<string> Lento(int id)
        {
            await Task.Delay(300);
            return $"{id}-autorizacion.pdf";
        }

        var ids = await Task.WhenAll(Repo(r => r.GuardarAsync(Nueva("CLUB-142031-111111"), Lento, default)),
            Repo(r => r.GuardarAsync(Nueva("CLUB-142031-222222"), Lento, default)));

        var id = Assert.Single(ids, x => x is not null);
        Assert.Equal(1, await Valor("SELECT COUNT(*) FROM dbo.SFEP_TorneosEquipos_Acesso WHERE IdPrueba = 7451"));
        Assert.Equal($"{id}|{id}-autorizacion.pdf|555|{antes + 1}", await Valor(
            "SELECT CONCAT(IdAcceso, '|', Resguardo2, '|', Precio, '|', OrderPasarela) FROM dbo.SFEP_TorneosEquipos_Acesso WHERE IdPrueba = 7451"));
        Assert.Equal(antes + 1, await Valor("SELECT ContadorPasarela FROM dbo.SFEP_Federaciones WHERE IdFederacion = 0"));
        Assert.True(await Repo(r => r.YaPreinscritoAsync(Torneo, "0280001", default)));
    }

    [FactConDocker]
    public async Task Si_falla_el_pdf_no_queda_la_preinscripcion()
    {
        await Assert.ThrowsAsync<IOException>(() => Repo(r => r.GuardarAsync(Nueva("CLUB-142031-333333"), _ => throw new IOException("disco lleno"), default)));

        Assert.False(await Repo(r => r.YaPreinscritoAsync(Torneo, "0280001", default)));
    }
}
