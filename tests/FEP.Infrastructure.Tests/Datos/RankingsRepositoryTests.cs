using FEP.Application.Rankings;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de rankings (reglas de la API antigua) contra el SQL Server temporal con datos inventados (030-rankings.sql).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class RankingsRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<IRankingsRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IRankingsRepository>());
    }

    [FactConDocker]
    public async Task Los_tipos_excluyen_ocultos_y_sumas_y_ordenan_por_modalidad_categoria_y_tipo()
    {
        var tipos = await Repo(r => r.TiposAsync(13, default));

        Assert.Equal([101, 102, 114, 116], tipos.Select(t => t.TipoRanking));
    }

    [FactConDocker]
    public async Task Los_tipos_de_un_jugador_son_los_rankings_visibles_donde_aparece()
    {
        var tipos = await Repo(r => r.TiposDeJugadorAsync(900001, default));

        Assert.Equal([(101, 13), (114, 13), (10000, 0)], tipos.Select(t => (t.TipoRanking, t.IdFederacion)));
    }

    [FactConDocker]
    public async Task La_clasificacion_excluye_sin_puntos_y_trae_el_dni()
    {
        var puestos = await Repo(r => r.ClasificacionAsync(13, [101], null, null, default));

        Assert.Equal([900002, 900001, 900005, 900004], puestos.Select(p => p.NumLicencia));
        Assert.Equal("X0000001A", puestos[1].Dni);
        Assert.Null(puestos[0].Dni);
        Assert.Equal(1200.50m, puestos[0].Puntos);
    }

    [FactConDocker]
    public async Task Por_provincia_usa_la_del_club_de_la_ultima_licencia_o_la_de_la_ficha()
    {
        var madrid = await Repo(r => r.ClasificacionAsync(13, [101], 28, null, default));
        var canarias = await Repo(r => r.ClasificacionAsync(6, [601], null, 35, default));
        var canariasPorClub = await Repo(r => r.ClasificacionAsync(6, [601], 35, null, default));

        Assert.Equal([900002, 900001, 900004], madrid.Select(p => p.NumLicencia));   // 900004: club de su licencia de 2025
        Assert.Single(canarias);
        Assert.Empty(canariasPorClub);   // su club es de Sevilla
    }

    [FactConDocker]
    public async Task Varios_tipos_se_juntan_en_una_clasificacion()
    {
        var puestos = await Repo(r => r.ClasificacionAsync(13, ReglasRankings.Tipos(13, 125), null, null, default));

        Assert.Equal([(114, 900001), (116, 900002)], puestos.Select(p => (p.TipoRanking, p.NumLicencia)));
    }

    [FactConDocker]
    public async Task Ranking_FEP_lee_nombre_y_fecha_del_tipo_e_incluye_a_los_que_no_tienen_puntos()
    {
        var puestos = await Repo(r => r.ClasificacionFepAsync(10000, default));

        Assert.Equal([900002, 900005, 900001], puestos.Select(p => p.NumLicencia));
        Assert.Equal("Ranking Único Masculino", puestos[0].Ranking?.TrimEnd());
        Assert.Equal(new DateTime(2026, 11, 2), puestos[0].FechaAct);
    }

    [FactConDocker]
    public async Task El_ranking_unico_trae_solo_con_puntos_y_los_torneos_que_suman()
    {
        var (puestos, torneos) = await Repo(r => r.RankingUnicoAsync(10000, default));

        Assert.Equal([900002, 900005], puestos.Select(p => p.NumLicencia));
        Assert.Equal("12345", puestos[0].NumTerritorial);
        Assert.Equal([(900002, 1001), (900002, 1005), (900005, 1001)],
            torneos.Select(t => (t.IdJugador, t.Torneo == "Campeonato de Prueba" ? 1001 : 1005)));
    }

    [FactConDocker]
    public async Task Los_puntos_de_un_torneo_van_de_mas_a_menos_y_solo_de_su_federacion()
    {
        var filas = await Repo(r => r.PuntosTorneoAsync(1002, 13, 101, default));

        Assert.Equal([(900002, 500m), (900001, 300m)], filas.Select(f => (f.Licencia, f.Puntos ?? 0)));
    }

    [FactConDocker]
    public async Task La_federacion_del_jugador_es_la_de_su_licencia_mas_reciente()
    {
        Assert.Equal(13, await Repo(r => r.FederacionDeJugadorAsync(900005, default)));
        Assert.Null(await Repo(r => r.FederacionDeJugadorAsync(999999, default)));
    }

    [FactConDocker]
    public async Task El_historial_marca_los_torneos_que_cuentan_y_no_escribe_en_la_BD()
    {
        var (filas, torneosAverage) = await Repo(r => r.HistorialAsync(900002, 101, 13, default));

        Assert.Equal(2, torneosAverage);
        Assert.Equal([1002, 1003, 1004, 1005, 1006], filas.Select(f => f.IdPrueba));
        Assert.Equal([true, true, true, false, true], filas.Select(f => f.Cuenta));
        Assert.Equal(["S", "S", "N", "N", "N"], filas.Select(f =>
            ReglasRankings.TorneosQueSuman(filas, torneosAverage).Contains(f.IdPrueba) ? "S" : "N"));
    }
}
