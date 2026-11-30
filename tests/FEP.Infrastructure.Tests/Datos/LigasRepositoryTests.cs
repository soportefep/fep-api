using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de las ligas por equipos contra el SQL Server temporal (070-ligas.sql).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class LigasRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<ILigasRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<ILigasRepository>());
    }

    [FactConDocker]
    public async Task La_liga_y_sus_grupos_visibles_por_genero_o_por_fase()
    {
        var (existe, torneo, anio, info) = await Repo(r => r.LigaAsync(7001, default));
        var grupos = await Repo(r => r.GruposAsync(7001, default));
        var conFase = await Repo(r => r.GruposConFaseAsync(7001, default));

        Assert.Equal((true, "Liga Prueba Equipos ", 2027), (existe, torneo, anio));
        Assert.StartsWith("Hasta el 09/01.", info, StringComparison.Ordinal);
        Assert.Equal([702, 701, 704], grupos.Select(g => g.IdCat));   // F, M, Z; no el oculto
        Assert.Equal([701, 702], conFase.Select(g => g.IdCat));       // la fase 9 no tiene nombre
        Assert.Equal(2, conFase[1].Fase);
    }

    [FactConDocker]
    public async Task Equipos_de_un_grupo_clasificacion_y_documentos()
    {
        var equipos = await Repo(r => r.EquiposGrupoAsync(7001, 702, default));
        var clasificacion = await Repo(r => r.ClasificacionAsync(7001, "702", default));
        var documento = Assert.Single(await Repo(r => r.DocumentosAsync(7001, default)));

        Assert.Equal([45000, 45001], equipos.Select(e => e.IdEquipo));                 // no el borrado
        Assert.Equal([45000, 45001], clasificacion.Select(c => c.NumPareja ?? 0));      // por posición
        Assert.Equal(("pdf.png", "Normativa liga.pdf", "Normativa"), (documento.Icono, documento.Archivo, documento.Link));
    }

    [FactConDocker]
    public async Task El_equipo_con_su_grupo_y_todos_sus_jugadores()
    {
        var (equipo, jugadores) = await Repo(r => r.EquipoAsync(45000, default));

        Assert.Equal(new EquipoLigaFila("Equipo Uno ", "1ª Femenina", "Capitana Uno"), equipo);
        Assert.Equal(3, jugadores.Count);   // también el borrado, como el ASP
        Assert.Null((await Repo(r => r.EquipoAsync(1, default))).Equipo);
    }

    [FactConDocker]
    public async Task Los_datos_completos_del_equipo_traen_contacto_clave_limites_y_jugadores()
    {
        var (equipo, minimo, maximo, jugadores) = await Repo(r => r.DatosEquipoAsync(45000, default));

        Assert.NotNull(equipo);
        Assert.Equal(("600000011", "uno@ejemplo.test", "CLAVE-PRUEBA-1"), (equipo.Telefono, equipo.Email, equipo.Clave));
        Assert.Equal((4, 8), (minimo, maximo));
        Assert.Equal(3, jugadores.Count);
        Assert.Null((await Repo(r => r.DatosEquipoAsync(1, default))).Equipo);
    }

    [FactConDocker]
    public async Task Los_equipos_del_torneo_son_los_de_clubes_existentes_con_sus_jugadores_no_borrados()
    {
        var (equipos, jugadores) = await Repo(r => r.EquiposTorneoAsync(7001, default));

        Assert.Equal([45000, 45001, 45002], equipos.Select(e => e.IdEquipo));
        Assert.Equal("Club de Pádel Ejemplo", equipos[0].Club);
        Assert.Equal([900001, 900003], jugadores.Select(j => j.NumLicencia ?? 0));
        Assert.Equal("X0000001A", jugadores[0].Dni);
    }
}
