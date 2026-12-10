using FEP.Application.Licencias;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL del buscador de licencias contra el SQL Server temporal (097-licencias-buscador.sql).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class BuscadorLicenciasRepositoryTests(BaseDatosPruebas bd)
{
    private static FiltroBusquedaLicencias Filtro(
        TipoLicenciaBuscada tipo, int? federacion, string texto, DateOnly? nacimiento = null, int limite = 50) =>
        new(tipo, federacion, texto.Split(' ', StringSplitOptions.RemoveEmptyEntries), nacimiento, limite);

    private async Task<IReadOnlyList<LicenciaEncontradaFila>> Buscar(FiltroBusquedaLicencias filtro)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await ambito.ServiceProvider.GetRequiredService<IBuscadorLicenciasRepository>().BuscarAsync(filtro, default);
    }

    [FactConDocker]
    public async Task Jugadores_de_la_federacion_de_su_ultima_licencia_por_apellidos()
    {
        var federacion13 = await Buscar(Filtro(TipoLicenciaBuscada.Jugador, 13, "ejemplo"));
        var federacion1 = await Buscar(Filtro(TipoLicenciaBuscada.Jugador, 1, "ejemplo"));

        // 900005 tuvo licencia en la federación 1, pero la última es de la 13.
        Assert.Equal([900005, 900002, 900001], federacion13.Select(f => f.Licencia));
        Assert.Empty(federacion1);
    }

    [FactConDocker]
    public async Task Todas_las_palabras_sin_distinguir_mayusculas_ni_tildes()
    {
        Assert.Equal([900003], (await Buscar(Filtro(TipoLicenciaBuscada.Jugador, 13, "MARTA nuñez"))).Select(f => f.Licencia));
        Assert.Empty(await Buscar(Filtro(TipoLicenciaBuscada.Jugador, 13, "marta ejemplo")));
    }

    [FactConDocker]
    public async Task Por_fecha_de_nacimiento_y_los_comodines_se_buscan_tal_cual()
    {
        Assert.Equal([900002], (await Buscar(Filtro(TipoLicenciaBuscada.Jugador, 13, "", new DateOnly(1990, 1, 1)))).Select(f => f.Licencia));
        Assert.Empty(await Buscar(Filtro(TipoLicenciaBuscada.Jugador, 13, "%")));
    }

    [FactConDocker]
    public async Task Tecnicos_y_arbitros_por_su_licencia_sin_federacion_y_con_tope()
    {
        Assert.Equal([900002], (await Buscar(Filtro(TipoLicenciaBuscada.Tecnico, null, "luis"))).Select(f => f.Licencia));
        Assert.Equal([700003], (await Buscar(Filtro(TipoLicenciaBuscada.Arbitro, null, "marta"))).Select(f => f.Licencia));
        // Devuelve una de más para saber que hay más resultados.
        Assert.Equal(2, (await Buscar(Filtro(TipoLicenciaBuscada.Jugador, 13, "ejemplo", limite: 1))).Count);
    }
}
