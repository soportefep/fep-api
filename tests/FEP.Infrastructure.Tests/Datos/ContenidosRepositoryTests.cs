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
