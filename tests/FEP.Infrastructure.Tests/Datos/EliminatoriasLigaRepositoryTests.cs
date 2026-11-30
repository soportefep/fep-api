using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL del calendario, las eliminatorias y las actas de las ligas contra el SQL Server temporal (075-ligas-eliminatorias.sql).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class EliminatoriasLigaRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<IEliminatoriasLigaRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IEliminatoriasLigaRepository>());
    }

    [FactConDocker]
    public async Task El_grupo_por_defecto_y_la_proxima_jornada()
    {
        Assert.Equal(701, await Repo(r => r.GrupoPorDefectoAsync(7001, default)));   // el de menor id, visible
        Assert.Null(await Repo(r => r.GrupoPorDefectoAsync(1, default)));
        Assert.Equal(1, await Repo(r => r.JornadaProximaAsync(7001, 702, new DateTime(2027, 1, 1), default)));
        Assert.Equal(2, await Repo(r => r.JornadaProximaAsync(7001, 702, new DateTime(2027, 3, 10), default)));
        Assert.Null(await Repo(r => r.JornadaProximaAsync(7001, 702, new DateTime(2027, 5, 1), default)));
    }

    [FactConDocker]
    public async Task El_calendario_de_la_jornada_1_trae_equipos_resultado_horario_y_quien_juega()
    {
        var f = await Repo(r => r.CalendarioAsync(7001, 702, 1, default));

        Assert.Equal("Liga Prueba Equipos ", f.Torneo);
        Assert.Equal([702, 701, 704], f.Grupos.Select(g => g.IdCat));
        Assert.Equal([1, 2], f.Jornadas);
        Assert.Equal([1], f.Avances);
        Assert.Equal([45000, 45001], f.Emparejamientos.Select(e => e.NumEquipo));
        Assert.Equal((2, 1), (Assert.Single(f.Resultados).PartidosEquipo1, f.Resultados[0].PartidosEquipo2));
        Assert.Equal(new DateTime(2027, 3, 7, 18, 30, 0), Assert.Single(f.Horarios).Dia);
        Assert.Equal((new DateTime(2027, 3, 5), new DateTime(2027, 3, 7)), (f.InicioJornada, f.FinJornada));
        Assert.Equal([true, true, false], f.EquiposGrupo.Select(e => e.Juega));
        Assert.Equal("Equipo Cinco", f.EquiposGrupo[^1].Equipo);
    }

    [FactConDocker]
    public async Task El_calendario_de_la_jornada_2_tiene_una_eliminatoria_sin_rival_y_un_horario_con_propuestas()
    {
        var f = await Repo(r => r.CalendarioAsync(7001, 702, 2, default));

        Assert.Equal([2, 3], f.Avances);
        Assert.Equal([45005, 45000, 45001], f.Emparejamientos.Select(e => e.NumEquipo));
        Assert.Empty(f.Resultados);
        var horario = Assert.Single(f.Horarios);
        Assert.Equal((null, new DateTime(2027, 3, 31, 19, 0, 0)), (horario.Dia, horario.Opcion1));
        Assert.All(f.EquiposGrupo, e => Assert.True(e.Juega));
    }

    [FactConDocker]
    public async Task Los_equipos_de_una_eliminatoria_por_posicion()
    {
        var equipos = await Repo(r => r.EquiposEliminatoriaAsync(7001, 1, 1, "702", default));

        Assert.Equal([(1, 45000, "Equipo Uno "), (2, 45001, "Equipo Dos")], equipos.Select(e => (e.Posicion ?? 0, e.NumEquipo, e.Equipo)));
        Assert.Empty(await Repo(r => r.EquiposEliminatoriaAsync(7001, 2, 1, "702", default)));   // otra jornada
    }

    [FactConDocker]
    public async Task El_detalle_omite_el_partido_con_una_licencia_sin_ficha()
    {
        var f = await Repo(r => r.DetalleEliminatoriaAsync(7001, 1, 1, 702, default));

        Assert.Equal((true, "1ª Femenina", 3), (f.GrupoExiste, f.Grupo, f.PartidosElim));
        var partido = Assert.Single(f.Partidos);
        Assert.Equal(("Ana Ejemplo", "Marta Ñúñez", "Luis Ejemplo", "Pablo Prueba"),
            (partido.Jugador1Local, partido.Jugador2Local, partido.Jugador1Visitante, partido.Jugador2Visitante));
        Assert.Equal(new DateTime(2027, 3, 7, 18, 30, 0), f.Dia);
        Assert.False((await Repo(r => r.DetalleEliminatoriaAsync(7001, 1, 1, 99999, default))).GrupoExiste);   // 1 y 2 existen (045/050)
    }

    [FactConDocker]
    public async Task El_acta_trae_los_dos_equipos_la_verificacion_y_todos_los_partidos()
    {
        var f = await Repo(r => r.ActaAsync(7001, 1, 702, default));

        Assert.Equal(("Liga Prueba Equipos ", "1ª Femenina", 3), (f.Torneo, f.Grupo, f.PartidosElim));
        Assert.Equal((45000, "Equipo Uno ", 45001, "Equipo Dos"), (f.NumLocal, f.EquipoLocal, f.NumVisitante, f.EquipoVisitante));
        Assert.NotNull(f.Resultado);
        Assert.Equal(("A", 48), (f.Resultado.VerificadoEstado, f.Resultado.VerificadoQuien));
        Assert.Equal([1, 2], f.Partidos.Select(p => p.Partido));
        Assert.Equal((800199, "Lesión ", 0), (f.Partidos[1].Lic2Visitante, f.Partidos[1].ObsLocal, f.Partidos[1].GanaPareja1));

        var vacia = await Repo(r => r.ActaAsync(7001, 9, 702, default));
        Assert.Equal((null, null, null), (vacia.NumLocal, vacia.NumVisitante, vacia.Resultado));
    }
}
