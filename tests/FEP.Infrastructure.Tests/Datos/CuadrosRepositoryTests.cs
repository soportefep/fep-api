using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de Cuadro, Enfrentamientos y ProximosPartidos contra el SQL Server temporal (060-competicion-cuadro.sql).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class CuadrosRepositoryTests(BaseDatosPruebas bd)
{
    private static readonly ClaveCuadro Final = new(6001, "M", "ABSOLUTO", "FINAL", 1);

    private async Task<T> Repo<TRepo, T>(Func<TRepo, Task<T>> accion) where TRepo : notnull
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<TRepo>());
    }

    private Task<T> Cuadros<T>(Func<ICuadrosRepository, Task<T>> accion) => Repo(accion);

    [FactConDocker]
    public async Task Existe_y_desglose_sin_distinguir_mayusculas_en_la_fase()
    {
        Assert.True(await Cuadros(r => r.ExisteAsync(Final, default)));
        Assert.False(await Cuadros(r => r.ExisteAsync(Final with { Nivel = 5 }, default)));
        Assert.Equal("S", (await Cuadros(r => r.DesgloseAsync(Final, default)))?["verprimera"]);
    }

    [FactConDocker]
    public async Task El_cuadro_final_trae_lineas_de_la_primera_ronda_al_campeon_y_sus_avances()
    {
        var d = await Cuadros(r => r.DatosAsync(Final, null, false, default));

        Assert.Equal(("N", "PAREJAS"), (d.Liga, d.TipoTorneo?.TrimEnd()));
        Assert.Equal((2, 2, 2, 0, 4), (d.AvanceMaxTitulo, d.AvanceMaxFinal, d.AvanceMaxFase, d.AvanceMinFase, d.ParejasDistintas));
        Assert.Equal([(2, 1), (2, 2), (2, 3), (2, 4), (1, 1), (1, 2), (0, 1)], d.Lineas.Select(l => (l.Avance ?? -1, l.Posicion ?? -1)));
        Assert.Equal(6, d.Jugadores.Count);
    }

    [FactConDocker]
    public async Task Cabezas_de_serie_con_sus_puntos_y_jugadores()
    {
        var d = await Cuadros(r => r.DatosAsync(Final, null, false, default));

        Assert.Equal([("1", 150m), ("2", 50m)], d.CabezasSerie.Select(c => (c.Cds?.Trim(), c.Puntos ?? 0)));
        Assert.Equal(["Ana A", "Bea B", "Eva E", "Fer F"], d.JugadoresCabezas.Select(j => j.Jugador));
    }

    [FactConDocker]
    public async Task Horarios_visibles_salvo_para_la_federacion_1_y_resultados_por_ronda()
    {
        var visibles = await Cuadros(r => r.DatosAsync(Final, null, false, default));
        var todos = await Cuadros(r => r.DatosAsync(Final, null, true, default));

        Assert.Equal([77], visibles.Horarios.Select(h => h.IdPartido ?? 0));
        Assert.Equal(2, todos.Horarios.Count);
        Assert.Equal([78, 79], visibles.Resultados.Select(r => r.IdPartido ?? 0));
    }

    [FactConDocker]
    public async Task La_consolacion_incluye_la_primera_ronda_del_final()
    {
        var d = await Cuadros(r => r.DatosAsync(Final with { Fase = "CONSOLA" }, null, false, default));

        Assert.Equal(6, d.Lineas.Count);   // 4 de la primera ronda del Final + 2 de la consolación
        Assert.Equal(2, d.Lineas[0].Avance);
    }

    [FactConDocker]
    public async Task La_liguilla_cuenta_parejas_y_trae_su_clasificacion_y_la_previa_su_menor_ronda()
    {
        var grupo = await Cuadros(r => r.DatosAsync(Final with { Fase = "GRUPOA" }, null, false, default));
        var previa = await Cuadros(r => r.DatosAsync(Final with { Nivel = 21 }, null, false, default));

        Assert.Equal(3, grupo.ParejasDistintas);
        Assert.Equal(["Ana A/Bea B", "Cid C/Dan D"], grupo.Clasificacion.Select(c => c.Pareja));
        Assert.Equal([1, 1, 2], grupo.Lineas.Select(l => l.Avance ?? -1));   // liguilla: de la primera jornada a la última
        Assert.Equal(1, previa.AvanceMinFase);
    }

    [FactConDocker]
    public async Task Los_partidos_de_un_jugador_traen_lugar_club_y_pareja_contraria()
    {
        var (comoPareja2, comoPareja1) = await Repo<IPartidosJugadorRepository, (IReadOnlyList<PartidoJugadorFila>, IReadOnlyList<PartidoJugadorFila>)>(
            r => r.PartidosAsync(800035, new DateTime(2023, 1, 1), default));

        Assert.Empty(comoPareja2);
        var partido = Assert.Single(comoPareja1);   // el horario oculto no sale
        Assert.Equal(("Pista central", "Club de Pádel Ejemplo", "Cid", "Dan"),
            (partido.Lugar, partido.ClubTorneo, partido.OponenteJug1Nombre, partido.OponenteJug2Nombre));
    }
}
