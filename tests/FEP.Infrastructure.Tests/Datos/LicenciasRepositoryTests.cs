using FEP.Application.Licencias;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de fichas, licencias y tarifas contra el SQL Server temporal (080-licencias.sql; año de prueba 2030).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class LicenciasRepositoryTests(BaseDatosPruebas bd)
{
    private static FiltroJugadores Filtro(
        string? busqueda = null, string? renovado = null, int? federacion = null, int? min = null, int? max = null, int limite = 100000) =>
        new(null, null, renovado, min, max, min is not null || max is not null, federacion, busqueda, null, false, limite, 1, 2030);

    private async Task<T> Repo<T>(Func<ILicenciasRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<ILicenciasRepository>());
    }

    [FactConDocker]
    public async Task La_ficha_con_su_licencia_del_anio_el_club_nacional_y_los_rankings_visibles()
    {
        var (ficha, licencia, rankings) = await Repo(r => r.FichaAsync(900101, 2030, default));

        Assert.NotNull(ficha);
        Assert.Equal((new DateTime(2012, 2, 20), "SIP-PRUEBA", "0000000000"), (ficha.FechaNac, ficha.NumSip, ficha.Cuenta));
        Assert.NotNull(licencia);
        Assert.Equal(("0280001", true, "PADEL CENTRO PRUEBA", 14, 45.5m),
            (licencia.ClubLicencia, licencia.ClubNacionalExiste, licencia.ClubNacionalNombre, licencia.Federacion, licencia.Precio));
        var ranking = Assert.Single(rankings);
        Assert.Equal((1234m, 1230.5m), (ranking.Posicion, ranking.Puntos));
    }

    [FactConDocker]
    public async Task La_ficha_sin_licencia_del_anio_o_con_club_nacional_inexistente()
    {
        var (_, semanal, _) = await Repo(r => r.FichaAsync(900102, 2030, default));
        var (ficha, ninguna, _) = await Repo(r => r.FichaAsync(900103, 2030, default));

        Assert.NotNull(semanal);
        Assert.Equal((false, "N", "AUT", new DateTime(2030, 3, 15)), (semanal.ClubNacionalExiste, semanal.Tramitado, semanal.TorneoAut, semanal.FechaFinLicencia1));
        Assert.NotNull(ficha);
        Assert.Null(ninguna);   // su licencia es de 2029
        Assert.Null((await Repo(r => r.FichaAsync(1, 2030, default))).Ficha);
    }

    [FactConDocker]
    public async Task Los_datos_basicos_con_la_federacion_de_la_ultima_licencia()
    {
        var (jugador, tiene, federacion) = await Repo(r => r.JugadorAsync(900102, default));

        Assert.NotNull(jugador);
        Assert.Equal(("X0000102B", new DateTime(1990, 6, 1), true, "AND"), (jugador.Dni, jugador.FechaNac, tiene, federacion));
        Assert.Null((await Repo(r => r.JugadorAsync(1, default))).Jugador);
    }

    [FactConDocker]
    public async Task Jugadores_filtra_con_parametros_y_pagina()
    {
        var (total, pagina) = await Repo(r => r.JugadoresAsync(Filtro(busqueda: "Licencia"), default));
        Assert.Equal(1, total);   // 900103 tiene una provincia que no existe en los datos de prueba
        Assert.Equal(900101, Assert.Single(pagina).LicenciaJugador);

        var (sinTramitar, filas) = await Repo(r => r.JugadoresAsync(Filtro(renovado: "N"), default));
        Assert.Equal((1, 900102), (sinTramitar, Assert.Single(filas).LicenciaJugador));

        Assert.Equal(1, (await Repo(r => r.JugadoresAsync(Filtro(busqueda: "Licencia", min: 2010, max: 2015), default))).Total);
        Assert.Equal(0, (await Repo(r => r.JugadoresAsync(Filtro(busqueda: "Licencia", min: 2010), default))).Total);   // el otro extremo cuenta como 0
        Assert.Equal(0, (await Repo(r => r.JugadoresAsync(Filtro(busqueda: "' OR '1'='1"), default))).Total);
        Assert.Empty((await Repo(r => r.JugadoresAsync(Filtro(busqueda: "Licencia", limite: 1) with { Pagina = 2 }, default))).Pagina);
    }

    [FactConDocker]
    public async Task Las_tarifas_por_tipo_y_en_orden_de_alta()
    {
        var jugador = await Repo(r => r.TarifasPorTipoAsync(1, "2030", "J", default));
        var todas = await Repo(r => r.TarifasAsync(1, "2030", default));

        Assert.Equal([1900, 2012], jugador.Select(t => t.AnoInicial ?? 0));
        Assert.Equal(["J", "J", "T", "x", "A"], todas.Select(t => t.Tipo));
        Assert.Empty(await Repo(r => r.TarifasAsync(1, "2031", default)));
    }

    [FactConDocker]
    public async Task Los_numeros_territoriales_y_la_comprobacion_de_dni_y_fecha()
    {
        var numeros = await Repo(r => r.NumerosTerritorialesAsync(default));

        Assert.Contains(numeros, n => n is { LicenciaJugador: 900101, NumTerritorial: "50101" });
        Assert.DoesNotContain(numeros, n => n.LicenciaJugador == 900102);
        Assert.True(await Repo(r => r.ExisteFichaAsync("X0000101A", new DateTime(2012, 2, 20), default)));
        Assert.False(await Repo(r => r.ExisteFichaAsync("X0000101A", new DateTime(2012, 2, 21), default)));
    }
}
