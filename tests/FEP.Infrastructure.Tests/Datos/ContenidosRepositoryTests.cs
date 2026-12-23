using FEP.Application.Contenidos;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de contenidos (lote 1) contra el SQL Server temporal (085-contenidos.sql).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class ContenidosRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<IContenidosRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IContenidosRepository>());
    }

    [FactConDocker]
    public async Task Los_documentos_de_una_federacion_por_quien_los_subio()
    {
        var documentos = await Repo(r => r.DocumentosFederacionAsync(1, default));

        Assert.Equal(["Calendario 2030.pdf", "normativa.pdf", "antiguo.pdf"], documentos.Select(d => d.Archivo));
        Assert.Equal(("S", "Calendario temporada 2030 "), (documentos[0].Calendario, documentos[0].Descripcion));
        Assert.Empty(await Repo(r => r.DocumentosFederacionAsync(99, default)));
    }

    [FactConDocker]
    public async Task Las_destacadas_son_las_visibles_de_la_FEP_en_portada_por_orden()
    {
        var destacadas = await Repo(r => r.NoticiasDestacadasAsync(6, default));

        Assert.Equal([5002, 5001, 5003], destacadas.Select(n => n.IdNoticia));   // no la oculta, la de Canarias ni la de orden 0
        Assert.Equal([5002], (await Repo(r => r.NoticiasDestacadasAsync(1, default))).Select(n => n.IdNoticia));
    }

    [FactConDocker]
    public async Task Banners_avisos_y_patrocinadores_visibles_de_la_FEP()
    {
        var eventos = await Repo(r => r.BannersAsync(TipoBanner.Evento, default));
        var avisos = await Repo(r => r.AvisosAsync(default));
        var patrocinadores = await Repo(r => r.PatrocinadoresAsync(default));

        Assert.Equal(["Open de prueba", "Campeonato de España"], eventos.Select(b => b.Titulo));
        Assert.Single(await Repo(r => r.BannersAsync(TipoBanner.Interes, default)));
        Assert.Equal(["Aviso de las dos webs", "Cierre de <a href=\"javascript:alert(1)\" onclick=\"x()\">licencias</a>"], avisos.Select(a => a.Texto));
        Assert.Equal(["Colabora", "Marca Uno"], patrocinadores.Select(p => p.Nombre));
        Assert.Equal([null, 1], patrocinadores.Select(p => p.Nivel));   // columna Nivel de 098
    }

    [FactConDocker]
    public async Task Las_ultimas_fotos_solo_de_galerias_y_fotos_visibles()
    {
        var fotos = await Repo(r => r.UltimasFotosAsync(3, default));

        Assert.Equal(["podio.jpg", "final 1.jpg"], fotos.Select(f => f.Archivo));
        Assert.Equal(new DateTime(2029, 12, 20), fotos[0].FechaEvento);
    }

    [FactConDocker]
    public async Task El_menu_de_la_FEP_en_dos_niveles_y_las_redes()
    {
        var menu = await Repo(r => r.MenuAsync(default));
        var redes = await Repo(r => r.RedesSocialesAsync(default));

        Assert.Equal([10, 20, 12, 11], menu.Select(o => o.IdOpcion));   // sin la de Canarias
        Assert.Equal(["X", "Instagram"], redes.Select(r => r.Nombre));
    }
}

/// <summary>SQL de contenidos (lote 2: documentos por categoría y circulares) contra el SQL Server temporal (086).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class DocumentosWebRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<IDocumentosWebRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IDocumentosWebRepository>());
    }

    [FactConDocker]
    public async Task Los_documentos_de_la_FEP_de_cada_categoria_en_el_orden_de_su_pagina()
    {
        var normativas = await Repo(r => r.DocumentosAsync("normativa", true, default));
        var reglamentos = await Repo(r => r.DocumentosAsync("reglamento", false, default));
        var mantenimiento = await Repo(r => r.DocumentosAsync("mantenimiento", true, default));

        Assert.Equal(["normativa 2030.pdf", "normativa 2029.pdf"], normativas.Select(d => d.Archivo));   // revisión descendente
        Assert.Equal(["anexo.pdf", "reglamento.pdf"], reglamentos.Select(d => d.Archivo));                // por texto
        Assert.Equal(["pistas.pdf"], mantenimiento.Select(d => d.Archivo));                               // sin la de otra federación
    }

    [FactConDocker]
    public async Task Las_circulares_visibles_filtradas_y_paginadas()
    {
        var (total, todas) = await Repo(r => r.CircularesAsync(new FiltroCirculares(null, null, null, 1, 50), default));
        Assert.Equal(3, total);
        Assert.Equal(["CIRCULAR 02-2030-SG", "CIRCULAR 01-2030-SG", "CIRCULAR 18-2029-SG"], todas.Select(c => c.Nombre));

        Assert.Equal(2, (await Repo(r => r.CircularesAsync(new FiltroCirculares(2030, null, null, 1, 50), default))).Total);
        Assert.Equal(1, (await Repo(r => r.CircularesAsync(new FiltroCirculares(2030, 1, null, 1, 50), default))).Total);
        Assert.Equal(1, (await Repo(r => r.CircularesAsync(new FiltroCirculares(null, null, "10%", 1, 50), default))).Total);
        Assert.Equal(0, (await Repo(r => r.CircularesAsync(new FiltroCirculares(null, null, "_", 1, 50), default))).Total);   // «_» literal, no comodín
        var (_, segunda) = await Repo(r => r.CircularesAsync(new FiltroCirculares(null, null, null, 2, 2), default));
        Assert.Equal(["CIRCULAR 18-2029-SG"], segunda.Select(c => c.Nombre));
        Assert.Equal([2030, 2029], await Repo(r => r.AniosCircularesAsync(default)));
    }
}

/// <summary>SQL de noticias (lote 3) contra el SQL Server temporal (085 y 087).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class NoticiasRepositoryTests(BaseDatosPruebas bd)
{
    private static FiltroNoticias Filtro(SeccionNoticias seccion = SeccionNoticias.General, int? anio = null, int? mes = null, string? etiqueta = null) =>
        new(seccion, anio, mes, etiqueta, 1, 50);

    private async Task<T> Repo<T>(Func<INoticiasRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<INoticiasRepository>());
    }

    [FactConDocker]
    public async Task El_listado_general_solo_publicadas_de_la_FEP_sin_adaptado()
    {
        var (total, noticias) = await Repo(r => r.NoticiasAsync(Filtro(), default));

        Assert.Equal(5, total);
        Assert.Equal([5006, 5003, 5002, 5001, 5101], noticias.Select(n => n.IdNoticia));
        Assert.Equal(1, (await Repo(r => r.NoticiasAsync(Filtro(anio: 2029), default))).Total);
        Assert.Equal(4, (await Repo(r => r.NoticiasAsync(Filtro(anio: 2030, mes: 3), default))).Total);
    }

    [FactConDocker]
    public async Task La_etiqueta_se_busca_entera_y_las_secciones_filtran()
    {
        Assert.Equal([5001, 5101], (await Repo(r => r.NoticiasAsync(Filtro(etiqueta: "Menores"), default))).Pagina.Select(n => n.IdNoticia));
        Assert.Equal(0, (await Repo(r => r.NoticiasAsync(Filtro(etiqueta: "Menor"), default))).Total);
        Assert.Equal(0, (await Repo(r => r.NoticiasAsync(Filtro(etiqueta: "%"), default))).Total);
        Assert.Equal([5102], (await Repo(r => r.NoticiasAsync(Filtro(SeccionNoticias.Adaptado), default))).Pagina.Select(n => n.IdNoticia));
        Assert.Equal([5002], (await Repo(r => r.NoticiasAsync(Filtro(SeccionNoticias.MujerYPadel), default))).Pagina.Select(n => n.IdNoticia));
        Assert.Equal([2030, 2029], await Repo(r => r.AniosAsync(default)));
        Assert.Equal(["Absoluto", "Menores", "Veteranos"], await Repo(r => r.EtiquetasAsync(default)));
    }

    [FactConDocker]
    public async Task El_detalle_con_adjuntos_y_relacionadas_del_mismo_hashtag()
    {
        var (noticia, adjuntos, relacionadas) = await Repo(r => r.NoticiaAsync(5001, 6, default));

        Assert.NotNull(noticia);
        Assert.Equal((1, "grande.jpg"), (noticia.Plantilla, noticia.Foto1));
        Assert.Equal(["Web del torneo", "Bases del torneo"], adjuntos.Select(a => a.Texto));
        Assert.Equal([5101], relacionadas.Select(n => n.IdNoticia));   // sin la borrada ni la de Galicia
        Assert.Equal([5003], (await Repo(r => r.NoticiaAsync(5006, 6, default))).Relacionadas.Select(n => n.IdNoticia));   // sin hashtag: las del «1»
    }

    [FactConDocker]
    public async Task Las_del_circuito_de_menores_van_en_su_seccion_y_se_relacionan_entre_ellas()
    {
        var (total, noticias) = await Repo(r => r.NoticiasAsync(Filtro(SeccionNoticias.Menores), default));
        Assert.Equal(2, total);
        Assert.Equal([5105, 5106], noticias.Select(n => n.IdNoticia));
        Assert.Equal([2030, 2029], await Repo(r => r.AniosAsync(default, SeccionNoticias.Menores)));

        var (noticia, _, relacionadas) = await Repo(r => r.NoticiaAsync(5105, 6, default));
        Assert.True(noticia!.Circuito);
        Assert.Equal([5106], relacionadas.Select(n => n.IdNoticia));   // no las de la FEP del mismo hashtag
        Assert.False((await Repo(r => r.NoticiaAsync(5001, 6, default))).Noticia!.Circuito);
        Assert.Null((await Repo(r => r.NoticiaAsync(5107, 6, default))).Noticia);
    }

    [FactConDocker]
    public async Task Una_noticia_borrada_oculta_o_de_otra_web_no_existe()
    {
        foreach (var id in new[] { 5103, 5004, 5104, 1 })
        {
            var (noticia, adjuntos, relacionadas) = await Repo(r => r.NoticiaAsync(id, 6, default));
            Assert.Null(noticia);
            Assert.Empty(adjuntos);
            Assert.Empty(relacionadas);
        }
    }
}

/// <summary>SQL de galerías y micrositios (lote 4) contra el SQL Server temporal (085 y 088).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class MultimediaRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<IMultimediaRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IMultimediaRepository>());
    }

    [FactConDocker]
    public async Task Las_galerias_visibles_de_la_FEP_filtradas_y_por_fecha()
    {
        var (total, galerias) = await Repo(r => r.GaleriasAsync(new FiltroGalerias(null, null, null, 1, 20), default));

        Assert.Equal(3, total);
        Assert.Equal([3, 1, 5], galerias.Select(g => g.IdGaleria));   // sin la oculta ni la de otra federación
        Assert.Equal([1, 5], (await Repo(r => r.GaleriasAsync(new FiltroGalerias(null, "FOT", null, 1, 20), default))).Pagina.Select(g => g.IdGaleria));
        Assert.Equal([3], (await Repo(r => r.GaleriasAsync(new FiltroGalerias(null, null, "VETERANOS", 1, 20), default))).Pagina.Select(g => g.IdGaleria));
        Assert.Equal([1], (await Repo(r => r.GaleriasAsync(new FiltroGalerias(2029, null, null, 1, 20), default))).Pagina.Select(g => g.IdGaleria));
        Assert.Equal([2030, 2029, 2028], await Repo(r => r.AniosGaleriasAsync(default)));
    }

    [FactConDocker]
    public async Task Una_galeria_con_sus_elementos_visibles_por_orden()
    {
        var (galeria, fotos) = await Repo(r => r.GaleriaAsync(1, default));
        var (_, videos) = await Repo(r => r.GaleriaAsync(3, default));

        Assert.Equal("2030/portada.jpg", galeria?.Imagen);
        Assert.Equal(["final 1.jpg", "podio.jpg"], fotos.Select(f => f.Archivo));
        Assert.Equal(["https://www.youtube.com/embed/abc", "dQw4w9WgXcQ"], videos.Select(v => v.Archivo));
        Assert.Null((await Repo(r => r.GaleriaAsync(2, default))).Galeria);   // oculta
        Assert.Null((await Repo(r => r.GaleriaAsync(4, default))).Galeria);   // de otra federación
    }

    [FactConDocker]
    public async Task El_micrositio_con_su_menu_visible_y_la_primera_publicacion()
    {
        var (micrositio, opciones) = await Repo(r => r.MicrositioAsync(7, default));
        var (post, archivos) = await Repo(r => r.PublicacionAsync(7, 71, default));

        Assert.Equal("Circuito de prueba", micrositio?.Titulo);
        Assert.Equal([71, 72], opciones.Select(o => o.IdMenu));
        Assert.Equal("Bienvenida", post?.Subtitulo);
        Assert.Equal(["Bases", "Web"], archivos.Select(a => a.Texto));   // no los de la publicación borrada
        Assert.Null((await Repo(r => r.MicrositioAsync(8, default))).Micrositio);
        Assert.Null((await Repo(r => r.PublicacionAsync(7, 72, default))).Post);
    }
}
