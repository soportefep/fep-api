using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>
/// SQL de los inscritos y cuadros públicos de un torneo contra el SQL Server temporal (055, 060 y
/// 099-competicion-torneo-publico.sql), y el caso de uso completo encima.
/// </summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class TorneoCompeticionRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<ITorneoCompeticionRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<ITorneoCompeticionRepository>());
    }

    [FactConDocker]
    public async Task Los_inscritos_son_los_no_borrados_con_su_federacion_y_sin_datos_personales()
    {
        var d = await Repo(r => r.InscritosAsync(5001, default));

        Assert.NotNull(d);
        Assert.Null(d.Torneo.MinutosTopeAlineaciones);
        Assert.Equal("S", d.Torneo.Visible?.Trim());
        Assert.Equal(2, d.Desgloses.Count);
        Assert.Equal([9001, 9002, 9003, 9004], d.Inscritos.Select(i => i.IdInsc));   // 9005 está borrada
        var primera = d.Inscritos[0];
        Assert.Equal(("Ana", "Ejemplo", "Prueba", "MAD"), (primera.Jug1Nombre, primera.Jug1Apellido1, primera.Jug1Apellido2, primera.Jug1Fed));
        Assert.Equal((150.5m, 80m, 900005), (primera.PtPareja, primera.PtJug1, primera.Jug2Licencia));
        Assert.Equal(0, d.Inscritos[1].Jug2Licencia);   // busca pareja
        Assert.Null(await Repo(r => r.InscritosAsync(99999, default)));
    }

    [FactConDocker]
    public async Task En_un_torneo_de_silla_la_federacion_es_la_de_la_licencia_de_silla()
    {
        // El número 990361 es la licencia de silla de una persona (MAD) y la de jugador/a de otra (AND).
        Assert.Equal("MAD", Assert.Single((await Repo(r => r.InscritosAsync(7247, default)))!.Inscritos).Jug1Fed);
        Assert.Equal("AND", Assert.Single((await Repo(r => r.InscritosAsync(7248, default)))!.Inscritos).Jug1Fed);
    }

    [FactConDocker]
    public async Task Los_coach_inscritos_incluyen_al_segundo_de_la_pareja_una_vez_cada_uno()
    {
        var d = await Repo(r => r.InscritosAsync(7245, default));

        // La que es primera coach en una pareja y segunda en otra enlaza la primera; el de la pareja borrada no sale.
        Assert.Equal([(990345, "Primera Coach Prueba", 724503, 1), (990346, "Segundo Coach Prueba", 724501, 2)],
            d!.Coaches!.OrderBy(c => c.IdLicencia).Select(c => (c.IdLicencia, c.Nombre!, c.IdInsc!.Value, c.Puesto)));
        Assert.False(d.Coaches!.Single(c => c.IdLicencia == 990346).AceptaClausulas);   // envió el formulario con guiones, sin aceptar
    }

    [FactConDocker]
    public async Task Los_cuadros_traen_todas_las_lineas_jugadores_y_solo_los_horarios_visibles()
    {
        var d = await Repo(r => r.CuadrosAsync(6001, default));

        Assert.NotNull(d);
        Assert.Equal(45, d.Torneo.MinutosTopeAlineaciones);
        Assert.Equal(35, d.Torneo.Provincia);
        // Orden de presentación: los de SFEP_Torneos_OrdenCuadros y después el resto (la previa, nivel 21).
        Assert.Equal([("Final", 1), ("Consola", 1), ("GrupoA", 1), ("Final", 21)], d.Cuadros.Select(c => (c.Cuadro?.Trim(), c.Nivel ?? 0)));
        Assert.Equal(14, d.Lineas.Count);
        Assert.Equal(6, d.Jugadores.Count);
        var horario = Assert.Single(d.Horarios);   // la semifinal (78) está oculta
        Assert.Equal((77, new DateTime(2027, 1, 12, 18, 30, 0), "S"), (horario.IdPartido, horario.Dia, horario.Vs?.Trim()));
        Assert.Equal(2, d.Resultados.Count);
        Assert.Equal("N", Assert.Single(d.Desgloses).Texto("VerSegunda"));
    }

    [FactConDocker]
    public async Task El_caso_de_uso_arma_el_cuadro_final_con_rondas_partidos_y_campeon()
    {
        var cuadros = await Repo(r => new ConsultarCompeticionTorneo(r).CuadrosAsync(6001, default));

        Assert.NotNull(cuadros);
        var final = cuadros[0];
        Assert.Equal(("ABSOLUTO", "M", 1, "Final", "ABSOLUTO - MASCULINO - Cuadro Final"), (final.Categoria, final.Genero, final.Nivel, final.Fase, final.Titulo));
        Assert.Equal(["Semifinales", "Final"], final.Rondas.Select(r => r.Nombre));
        var semis = final.Rondas[0].Partidos;
        Assert.Equal(["Ana A", "Bea B"], semis[0].Pareja1!.Jugadores);
        Assert.Equal(["BYE"], semis[0].Pareja2!.Jugadores);
        Assert.Equal((78, 1, "6/4 y lesión", "lesión"), (semis[0].IdPartido, semis[0].Ganador, semis[0].Resultado, semis[0].Incidencia));
        Assert.Null(semis[0].Horario);   // horario oculto
        var partidoFinal = Assert.Single(final.Rondas[1].Partidos);
        Assert.Equal(new DateTimeOffset(2027, 1, 12, 18, 30, 0, TimeSpan.FromHours(1)), partidoFinal.Horario);
        Assert.Equal((77, "Pista central", "1", true), (partidoFinal.IdPartido, partidoFinal.Lugar, partidoFinal.Pista, partidoFinal.Streaming));
        Assert.Equal((1, 3), (final.Campeon?.IdPareja, final.Finalista?.IdPareja));
        Assert.Null(await Repo(r => new ConsultarCompeticionTorneo(r).CuadrosAsync(6002, default)));   // no visible
    }

    [FactConDocker]
    public async Task Cada_genero_de_un_torneo_por_equipos_lleva_el_maximo_de_jugadores_del_desglose()
    {
        var d = await Repo(r => new ConsultarCompeticionTorneo(r).EquiposAsync(7402, default));

        Assert.NotNull(d);
        Assert.Equal([("M", (int?)15), ("F", null)], d.Grupos.Select(g => (g.Genero, g.MaxJugadores)));   // la mayor; la borrada no cuenta
        // La fecha de inscripción (FechaInsc), si consta.
        Assert.Equal([new DateTime(2031, 5, 2, 10, 30, 0), (DateTime?)null], d.Grupos.Select(g => g.Equipos[0].FechaInscripcion));
    }
}
