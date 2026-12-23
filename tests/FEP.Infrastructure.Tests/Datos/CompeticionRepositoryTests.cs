using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de competición (calendario, torneos, categorías) contra el SQL Server temporal con datos inventados (040-competicion.sql).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class CompeticionRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<ICompeticionRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<ICompeticionRepository>());
    }

    [FactConDocker]
    public async Task El_calendario_trae_solo_visibles_con_fecha_del_anio_y_filtra_por_categoria()
    {
        var todas = await Repo(r => r.CalendarioAsync(13, 2026, null, default));
        var absoluto = await Repo(r => r.CalendarioAsync(13, 2026, "absoluto", default));   // la BD no distingue mayúsculas
        var sinTilde = await Repo(r => r.CalendarioAsync(13, 2026, "CATEGORIA MENORES", default));   // sí acentos, como hoy

        Assert.Equal(["Copa Menores", "Campeonato Autonómico Absoluto"], todas.Select(f => f.Campeonato));
        Assert.Null(todas[0].FechaFin);
        Assert.Single(absoluto);
        Assert.Empty(sinTilde);
    }

    [FactConDocker]
    public async Task La_federacion_existe_o_no()
    {
        Assert.True(await Repo(r => r.FederacionExisteAsync(13, default)));
        Assert.False(await Repo(r => r.FederacionExisteAsync(77, default)));
    }

    [FactConDocker]
    public async Task Los_torneos_son_visibles_no_borrados_de_la_temporada_y_separan_las_ligas()
    {
        var torneos = await Repo(r => r.TorneosAsync(new FiltroTorneos(13, 2026, "N", null, null), default));
        var ligas = await Repo(r => r.TorneosAsync(new FiltroTorneos(13, 2026, "S", null, "EQUIPOS"), default));
        var otraModalidad = await Repo(r => r.TorneosAsync(new FiltroTorneos(13, 2026, "N", "MINI", null), default));

        Assert.Equal([2001, 2004], torneos.Select(t => t.IdPrueba));   // por fin de inscripción descendente
        // Ni el FIP (2008), ni el de empresas (2009), ni el del programa Impulso (2010), como Campeonatos.asp (100).
        Assert.Equal((null, "SILLA"), (torneos[0].Circuito, torneos[1].Circuito));
        Assert.Equal("Club de Pádel Ejemplo", torneos[0].Club);
        Assert.Null(torneos[1].Club);
        // Cartel y categoría de la prueba del calendario enlazada (095); el 2004 no tiene ninguno.
        Assert.Equal(("cartel open.jpg", "ABSOLUTO"), (torneos[0].FotoCartel, torneos[0].CategoriaCalendario));
        Assert.Equal((null, null), (torneos[1].FotoCartel, torneos[1].CategoriaCalendario));
        // Cartel desde el banner de eventos que enlaza al torneo (aunque esté oculto); el de IdTorneo=20041 no cuenta.
        Assert.Equal((null, "cartel 2004.png"), (torneos[0].CartelBanner, torneos[1].CartelBanner));
        Assert.Equal([2002], ligas.Select(t => t.IdPrueba));
        Assert.Empty(otraModalidad);
    }

    [FactConDocker]
    public async Task Los_de_empresas_son_los_visibles_de_la_FEP_de_todos_los_anios_y_el_mas_reciente_primero()
    {
        var torneos = await Repo(r => r.TorneosEmpresasAsync(default));

        // Ni el oculto (90003) ni el de otra federación (2009).
        Assert.Equal([90002, 90001], torneos.Select(t => t.IdPrueba));
        Assert.Equal(new DateTime(2018, 11, 30), torneos[0].FechaInicio);
        // La sede: el club «y» la segunda, o solo la segunda si no hay club (137).
        Assert.Equal(["Club de Pádel Ejemplo y Pistas Prueba", "Polideportivo Prueba"], torneos.Select(t => t.Club));
    }

    [FactConDocker]
    public async Task Los_del_Programa_Impulso_son_los_visibles_de_la_FEP_con_su_pagina_de_fuera()
    {
        var torneos = await Repo(r => r.TorneosImpulsoAsync(default));

        // Ni el oculto (90013) ni el de otra federación (2010).
        Assert.Equal([90012, 90011], torneos.Select(t => t.IdPrueba));
        Assert.Equal(["ejemplo.test/torneos/impulso", ""], torneos.Select(t => t.LinkCuadros));
    }

    [FactConDocker]
    public async Task Los_finalizados_son_de_parejas_de_su_federacion_y_de_la_FEP_y_se_paginan()
    {
        var antes = new DateTime(2026, 11, 30);
        var (total, pagina1) = await Repo(r => r.FinalizadosAsync(13, antes, 0, 1, default));
        var (_, pagina2) = await Repo(r => r.FinalizadosAsync(13, antes, 1, 1, default));

        Assert.Equal(2, total);                        // 2005 (FEP) y 2004; no el de Andalucía, el oculto ni el borrado
        Assert.Equal([2005], pagina1.Select(t => t.IdPrueba));
        Assert.Equal([2004], pagina2.Select(t => t.IdPrueba));
    }

    [FactConDocker]
    public async Task El_torneo_existe_si_no_esta_borrado()
    {
        Assert.True(await Repo(r => r.TorneoExisteAsync(2001, default)));
        Assert.False(await Repo(r => r.TorneoExisteAsync(2007, default)));
    }

    [FactConDocker]
    public async Task El_anio_de_nacimiento_sale_de_la_ficha_y_una_fecha_invalida_da_null()
    {
        Assert.Equal(new NacimientoFila(false, 2010), await Repo(r => r.NacimientoAsync(900001, default)));
        Assert.Equal(new NacimientoFila(false, null), await Repo(r => r.NacimientoAsync(900004, default)));
        Assert.Null(await Repo(r => r.NacimientoAsync(999999, default)));
    }

    [FactConDocker]
    public async Task Las_categorias_por_edad_incluyen_todos_los_anios_y_las_absolutas_van_al_final()
    {
        var uno = await Repo(r => r.CategoriasPorEdadAsync(2001, [2010], default));
        var dos = await Repo(r => r.CategoriasPorEdadAsync(2001, [2010, 1990], default));

        Assert.Equal(["CADETE", "ABSOLUTO"], uno.Select(c => c.Tipo));   // ABSOLUTO M y F se agrupan
        Assert.Equal(["ABSOLUTO"], dos.Select(c => c.Tipo));
    }

    [FactConDocker]
    public async Task La_federacion_del_jugador_es_la_de_su_licencia_mas_reciente()
    {
        Assert.Equal(13, await Repo(r => r.FederacionDeJugadorAsync(900005, default)));
    }
}
