using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de eliminar un equipo y de los clubes preinscritos contra el SQL Server temporal (115-competicion-equipos-eliminar.sql; torneo 7401).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class InscripcionesEquiposRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<IInscripcionesEquiposRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IInscripcionesEquiposRepository>());
    }

    [FactConDocker]
    public async Task El_equipo_trae_torneo_cierre_codigo_club_numero_y_jugadores()
    {
        var e = await Repo(r => r.EquipoAsync(74011, default));

        Assert.NotNull(e);
        Assert.Equal((7401, "Cto. Equipos Eliminar Prueba", "74011-M-1234", "M"), (e.IdTorneo, e.Torneo, e.Codigo, e.Genero));
        Assert.Equal((new DateTime(2031, 6, 8), new DateTime(2031, 5, 20, 12, 0, 0)), (e.FechaInicio!.Value, e.FinInscripcion!.Value));
        Assert.Equal(("Club de Pádel Ejemplo", 2, "CLUBES", "Capitan Prueba", false), (e.Club, e.NumEquipo, e.ClaseEquipos, e.Capitan, e.Copa));
        Assert.Equal(["Rosa Eliminar Prueba", "Luis Eliminar Prueba"], e.Jugadores);
        Assert.Equal(("capitan@ejemplo.invalid", "responsable@ejemplo.invalid"), (e.Email, e.EmailResponsable));   // para el aviso
        // La Copa se reconoce por el torneo (número fijo o circuito COPA), como Camp_Equipos_ModificarEquipo.asp: un equipo con
        // Grupo2 en un torneo que no es de la Copa se elimina como los demás.
        Assert.False((await Repo(r => r.EquipoAsync(74013, default)))!.Copa);
        Assert.True((await Repo(r => r.EquipoAsync(75011, default)))!.Copa);
        Assert.Null(await Repo(r => r.EquipoAsync(74012, default)));   // borrado
    }

    [FactConDocker]
    public async Task Eliminar_marca_el_equipo_y_sus_jugadores_como_el_asp()
    {
        // Equipo propio (74014): los tests comparten la BD y el orden no está garantizado; si borrara el 74011, el test que
        // lo lee fallaría según el orden.
        Assert.True(await Repo(r => r.EliminarAsync(74014, new DateTime(2031, 5, 1, 11, 30, 5), default)));
        Assert.False(await Repo(r => r.EliminarAsync(74014, new DateTime(2031, 5, 1, 11, 31, 0), default)));   // ya estaba
        Assert.Null(await Repo(r => r.EquipoAsync(74014, default)));

        await using var conexion = new SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        await using var equipo = new SqlCommand(
            "SELECT Borrado + '|' + FechaMod + '|' + CAST(QuienMod AS varchar(5)) FROM dbo.SFEP_Inscripciones_Equipos WHERE IdEquipo = 74014", conexion);
        Assert.Equal("S|01/05/2031 11:30:05|48", await equipo.ExecuteScalarAsync());
        await using var jugadores = new SqlCommand(
            "SELECT COUNT(*) FROM dbo.SFEP_Inscripciones_Equipos_Jugadores WHERE IdEquipo = 74014 AND Borrado = 'S' AND QuienMod = 48 AND FechaMod = '2031-05-01T11:30:05'", conexion);
        Assert.Equal(2, await jugadores.ExecuteScalarAsync());
    }

    [FactConDocker]
    public async Task Los_clubes_preinscritos_no_borrados_con_su_comunidad()
    {
        var d = await Repo(r => r.ClubesPreinscritosAsync(7401, default));

        Assert.NotNull(d);
        Assert.Equal(("S", "ABSOLUTO", "CLUBES"), (d.Visible, d.Modalidad, d.ClaseEquipos));
        // Orden ordinal (el de la comparación): las mayúsculas van antes, «Club Sin…» antes que «Club de…».
        Assert.Equal(["Club Sin Código", "Club de Pádel Ejemplo"], d.Clubes.Select(c => c.Nombre).Order(StringComparer.Ordinal));
        var c = d.Clubes.Single(x => x.Nombre == "Club de Pádel Ejemplo");
        Assert.Equal((2, 1, (int?)null, "04/03/2031 9:15:00", new DateTime(2031, 3, 2, 10, 0, 0)), (c.EquiposMasc, c.EquiposFem, c.EquiposMix, c.MandadoMail, c.Fecha!.Value));
        Assert.NotNull(c.Comunidad);
        Assert.NotNull(c.Federacion);
        Assert.True(string.IsNullOrWhiteSpace(d.Clubes.Single(x => x.Nombre == "Club Sin Código").MandadoMail));
        Assert.Null(await Repo(r => r.ClubesPreinscritosAsync(-1, default)));
    }
}
