using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de la ficha de torneo (Datos_Torneo) contra el SQL Server temporal (050-competicion-ficha.sql).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class DatosTorneoRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<IDatosTorneoRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IDatosTorneoRepository>());
    }

    [FactConDocker]
    public async Task El_torneo_trae_su_club_y_los_textos_tal_cual()
    {
        var t = await Repo(r => r.TorneoAsync(4001, default));

        Assert.NotNull(t);
        Assert.Equal(("Club de Pádel Ejemplo", "0280001", "40.4168", "28"), (t.Club, t.IdClub, t.Latitud, t.Provincia));
        Assert.Equal("Línea 1\r\nPremios 2022", t.InfoAdicional);
        Assert.Null(t.NumCoach);
        Assert.Null(await Repo(r => r.TorneoAsync(2007, default)));   // borrado
        Assert.Equal("Club de Pádel Ejemplo y Pistas Prueba", (await Repo(r => r.TorneoAsync(90002, default)))!.Club);
        Assert.Equal("Polideportivo Prueba", (await Repo(r => r.TorneoAsync(90001, default)))!.Club);   // sin club, solo la segunda sede
    }

    [FactConDocker]
    public async Task El_directo_trae_los_marcadores_activos_y_el_video_de_la_gestion()
    {
        var d = await Repo(r => r.DirectoAsync(4001, default));

        Assert.Equal(   // el borrado no; el oculto sí (no se publica su marcador, pero su vídeo cuenta)
            [new MarcadorFila(71, "ABC123", true, "https://www.youtube.com/live/AbCdEfGhIj1?si=x"), new MarcadorFila(72, "OCULTO", false, "https://youtu.be/ZyXwVuTsRq2")],
            d.Marcadores);
        Assert.Equal(("S", "https://youtu.be/L34o95OpQMo"), (d.VisibleVideo?.Trim(), d.Youtube));
        Assert.Empty((await Repo(r => r.DirectoAsync(2001, default))).Marcadores);
    }

    [FactConDocker]
    public async Task Los_clasificatorios_son_los_visibles_de_cada_federacion_con_sus_ligados()
    {
        var filas = await Repo(r => r.ClasificatoriosAsync(90020, default));

        // Ni el propio torneo (es su padre), ni el oculto, ni el borrado, ni un ligado de otra federación.
        Assert.Equal([(90021, 1, "AND"), (90022, 13, "MAD"), (90023, 13, "MAD")], filas.Select(f => (f.IdPrueba, f.IdFederacion, f.Federacion!.Trim())));
        Assert.Empty(await Repo(r => r.ClasificatoriosAsync(4001, default)));
    }

    [FactConDocker]
    public async Task Las_categorias_del_desglose_son_las_visibles_con_sus_territorios()
    {
        var categorias = await Repo(r => r.CategoriasDesgloseAsync(4001, default));

        Assert.Equal([("ABSOLUTO", "M"), ("ABSOLUTO", "F")], categorias.Select(c => (c.Categoria, c.Genero)));
        Assert.Equal((13, "Madrid", 28, "Madrid"), (categorias[0].ClubAutonomia, categorias[0].ClubAutonomiaNombre, categorias[0].ClubProvincia, categorias[0].ClubProvinciaNombre));
        Assert.Equal(15.50m, categorias[0].Cuota);
        Assert.False(await Repo(r => r.HayInscripcionesDeLigaAsync(4001, default)));
    }

    [FactConDocker]
    public async Task Las_categorias_de_liga_traen_su_id()
    {
        var categorias = await Repo(r => r.CategoriasLigaAsync(4002, default));

        var categoria = Assert.Single(categorias);
        Assert.Equal("Primera Equipos", categoria.Categoria);
        Assert.NotNull(categoria.IdCat);
        Assert.Equal("Sevilla", categoria.ResidenciaProvinciaNombre);
    }

    [FactConDocker]
    public async Task Jueces_no_borrados_y_documentos()
    {
        var juez = Assert.Single(await Repo(r => r.JuecesAsync(4001, default)));
        var documento = Assert.Single(await Repo(r => r.DocumentosAsync(4001, default)));

        Assert.Equal(("Marta Ñúñez", "600000000", "JUEZ ARBITRO"), (juez.NombreCompleto, juez.Movil, juez.Tipo));
        Assert.Equal(("reglamento.pdf", "Reglamento "), (documento.Archivo, documento.Link));
    }

    [FactConDocker]
    public async Task Los_cuadros_traen_parejas_tamano_e_inscripcion_en_una_consulta()
    {
        var (grupos, cuadros) = await Repo(r => r.CuadrosAsync(4001, default));

        Assert.Equal([("F", "ABSOLUTO"), ("M", "ABSOLUTO")], grupos.Select(g => (g.Genero, g.Cat)));   // a igual categoría, por género
        var final = cuadros.Single(c => c.Genero == "M" && c.Cuadro?.TrimEnd() == "Final");
        Assert.Equal((4, 2), (final.NumParejas, final.Tamano));
        Assert.Equal((true, null, "ABSOLUTO"), (final.HayInscripciones, final.CatLigaInscripcion, final.CategoriaInscripcion));
        Assert.False(final.TieneNombre);
        var consola = cuadros.Single(c => c.Genero == "M" && c.Cuadro?.TrimEnd() == "Consola");
        Assert.Equal((2, 1), (consola.NumParejas, consola.Tamano));
        var femenino = cuadros.Single(c => c.Genero == "F");
        Assert.Equal((0, false), (femenino.NumParejas, femenino.HayInscripciones));
    }

    [FactConDocker]
    public async Task Los_desgloses_traen_todas_sus_columnas_sin_distinguir_mayusculas()
    {
        var desgloses = await Repo(r => r.DesglosesAsync(4001, default));

        Assert.Equal("S", desgloses[("M", "ABSOLUTO")]["verprimera"]);
        Assert.Equal("N", desgloses[("F", "ABSOLUTO")]["VerPrimera"]);
        Assert.True(desgloses.ContainsKey(("M", "CADETE")));
    }
}
