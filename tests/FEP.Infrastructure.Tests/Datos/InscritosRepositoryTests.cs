using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de los inscritos de un torneo contra el SQL Server temporal (055-competicion-inscritos.sql).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class InscritosRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<IInscritosRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IInscritosRepository>());
    }

    [FactConDocker]
    public async Task Los_inscritos_de_una_categoria_van_por_puntos_con_la_federacion_de_cada_jugador()
    {
        var filas = await Repo(r => r.InscritosAsync(5001, "M", "ABSOLUTO", null, default));

        Assert.Equal([9001, 9002], filas.Select(f => f.IdInsc));   // no la borrada ni la femenina
        Assert.Equal(("MAD", "MAD"), (filas[0].Jug1Fed, filas[0].Jug2Fed));
        Assert.Null(filas[1].Jug1Fed);                             // licencia sin JugadorUltimoAno
        Assert.Equal(("345", "123"), (filas[0].SunpadJug1, filas[0].IdSunpadJug1));
        Assert.Equal(150.5m, filas[0].PtPareja);
    }

    [FactConDocker]
    public async Task Los_de_una_categoria_de_liga_no_filtran_genero()
    {
        var filas = await Repo(r => r.InscritosAsync(5001, "M", "7", 7, default));

        Assert.Equal([9004], filas.Select(f => f.IdInsc));
    }

    [FactConDocker]
    public async Task El_listado_ordena_por_categoria_genero_y_puntos_y_filtra_si_se_pide()
    {
        var todos = await Repo(r => r.ListadoAsync(5001, null, null, OrdenListadoInscritos.CategoriaGeneroPuntos, default));
        var femenino = await Repo(r => r.ListadoAsync(5001, null, "F", OrdenListadoInscritos.Puntos, default));

        Assert.Equal([9003, 9001, 9002, 9004], todos.Select(f => f.IdInsc));   // ABSOLUTO F, ABSOLUTO M (150,5 y 90), Primera Equipos
        Assert.Equal("X0000001A", todos[1].Jug1Dni);
        Assert.Equal([9003], femenino.Select(f => f.IdInsc));
    }

    [FactConDocker]
    public async Task El_sorteo_trae_su_orden_y_su_codigo_y_wildcard()
    {
        var filas = await Repo(r => r.SorteoAsync(5002, default));

        Assert.Equal([(9012, "SORTEO-2", "S"), (9011, "SORTEO-1", "N")], filas.Select(f => (f.IdInsc, f.Aleatorio, f.Wildcard)));
    }

    [FactConDocker]
    public async Task Las_eliminadas_y_los_coaches()
    {
        var eliminada = Assert.Single(await Repo(r => r.EliminadasAsync(5001, default)));
        var coach = Assert.Single(await Repo(r => r.CoachesAsync(5001, 2027, default)));

        Assert.Equal((9005, "TPV-PRUEBA-1", "0000"), (eliminada.IdInsc, eliminada.IdTpv, eliminada.PagoTpv));
        Assert.Equal(new CoachFila(900002, "Luis Ejemplo Ensayo"), coach);
        Assert.Empty(await Repo(r => r.CoachesAsync(5001, 2025, default)));   // sin licencia de técnico de ese año (la de 2026 también vale)
    }

    [FactConDocker]
    public async Task El_torneo_trae_su_fin_de_inscripcion_y_su_anio()
    {
        Assert.Equal((true, new DateTime(2026, 12, 20, 20, 0, 0), 2027), await Repo(r => r.TorneoAsync(5001, default)));
        Assert.Equal((false, null, null), await Repo(r => r.TorneoAsync(99999, default)));
    }
}
