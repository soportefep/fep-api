using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de Cat_Visibles y CampeonatosJugador contra el SQL Server temporal (045-competicion-cuadros.sql).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class CuadrosJugadorRepositoryTests(BaseDatosPruebas bd)
{
    private static readonly DateTime Ahora = new(2026, 11, 30, 10, 0, 0);

    private async Task<T> Repo<T>(Func<ICuadrosJugadorRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<ICuadrosJugadorRepository>());
    }

    [FactConDocker]
    public async Task VerCuadros_del_torneo_y_de_cada_genero()
    {
        Assert.Equal((true, "S"), await Repo(r => r.VerCuadrosTorneoAsync(3001, default)));
        Assert.Equal((true, "N"), await Repo(r => r.VerCuadrosTorneoAsync(3002, default)));
        Assert.Equal((false, null), await Repo(r => r.VerCuadrosTorneoAsync(9999, default)));

        var porGenero = await Repo(r => r.VerCuadrosPorGeneroAsync(3001, default));
        Assert.Equal("S", porGenero["M"]);
        Assert.Equal("N", porGenero["F"]);
        Assert.False(porGenero.ContainsKey("X"));
    }

    [FactConDocker]
    public async Task Los_cuadros_son_solo_ABSOLUTO_agrupados_en_su_orden_y_con_su_consola_y_nombre()
    {
        var cuadros = await Repo(r => r.CuadrosAbsolutoAsync(3001, default));
        var masculinos = cuadros.Where(c => c.Genero == "M").ToList();

        Assert.Equal(["Final 1", "Consola 1", "Final 2", "GrupoA 1"], masculinos.Select(c => $"{c.Cuadro?.TrimEnd()} {c.Nivel}"));
        Assert.Equal(1, masculinos[1].ConsolaNivel);
        Assert.Equal(0, masculinos[0].Cat2);
        Assert.Equal((true, "Segunda Personalizada"), (masculinos[2].TieneNombre, masculinos[2].Nombre));
        Assert.False(masculinos[0].TieneNombre);
        Assert.Single(cuadros, c => c.Genero == "F");
    }

    [FactConDocker]
    public async Task El_jugador_es_su_licencia_mas_reciente_con_club()
    {
        Assert.Equal(new JugadorLicenciaFila(13, 28, 1990, "M"), await Repo(r => r.JugadorAsync(900002, default)));
        Assert.True(await Repo(r => r.FichaExisteAsync(900002, default)));
        Assert.False(await Repo(r => r.FichaExisteAsync(999999, default)));
    }

    [FactConDocker]
    public async Task Los_campeonatos_salen_por_bloques_como_en_el_ASP()
    {
        var jugador = new JugadorLicenciaFila(13, 28, 1990, "M");
        var filas = await Repo(r => r.CampeonatosAsync(900002, jugador, Ahora, default));

        Assert.Equal(
            [(EstadoCampeonato.Inscrito, 2001), (EstadoCampeonato.Compitiendo, 3003), (EstadoCampeonato.Abierto, 2001),
             (EstadoCampeonato.Abierto, 3004), (EstadoCampeonato.Abierto, 3006), (EstadoCampeonato.EnJuego, 3003)],
            filas.Select(f => (f.Estado, f.IdPrueba)));
        Assert.Equal("AB 12", filas[0].Aleatorio);
        Assert.Equal("CD34", filas[1].Aleatorio);
    }

    [FactConDocker]
    public async Task Sin_anio_de_nacimiento_no_puede_apuntarse_a_ninguno()
    {
        var filas = await Repo(r => r.CampeonatosAsync(900002, new JugadorLicenciaFila(13, 28, null, "M"), Ahora, default));

        Assert.DoesNotContain(filas, f => f.Estado == EstadoCampeonato.Abierto);
    }
}
