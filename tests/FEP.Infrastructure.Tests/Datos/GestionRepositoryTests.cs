using FEP.Application.Gestion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>
/// SQL de la gestión nueva (FEP.Gestion) contra el SQL Server temporal (126-gestion-noticias.sql): login con usuario del
/// SFEP y noticias. Las escrituras van a la web «PRU», que solo existe en las pruebas.
/// </summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class GestionRepositoryTests(BaseDatosPruebas bd)
{
    private const string Web = "PRU";
    private static readonly DateTime Ahora = new(2031, 6, 1, 12, 0, 0);

    private async Task<T> Con<TRepo, T>(Func<TRepo, Task<T>> accion) where TRepo : notnull
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<TRepo>());
    }

    private Task<T> Noticias<T>(Func<INoticiasGestionRepository, Task<T>> accion) => Con(accion);

    private Task<UsuarioGestion?> Acceso(string usuario, params string[] claves) =>
        Con<IUsuariosGestionRepository, UsuarioGestion?>(r => r.AccesoAsync(usuario, claves, default));

    private static NoticiaAGuardar Nueva(int id = 0, int orden = 0, bool visible = true, string hashtag = "", IReadOnlyList<DocumentoAGuardar>? docs = null) =>
        new(Id: id, Site: Web, Usuario: 9001, Fecha: new DateTime(2031, 5, 30, 9, 15, 0), Titulo: "Título de prueba", Resumen: "Entradilla",
            Cuerpo: "<p>Cuerpo</p>", FotoNueva: "", Link: "", TextoLink: "Ver la noticia", Ventana: "_parent", Plantilla: 0, Visible: visible,
            Tipo: 2, Etiquetas: "Absoluto", Torneo: 0, Apartado: 0, Microsite: 0, Myd: false, Adaptado: false, Orden: orden, Hashtag: hashtag,
            Docs: docs ?? [], Ahora: Ahora, LinkPropio: "noticia.asp?Idnoticia=");

    // ---------- Login ----------

    [FactConDocker]
    public async Task El_usuario_bueno_entra_con_sus_permisos_y_su_correo_limpio()
    {
        var u = await Acceso("prueba.fep", "otra", "Clave-Gestion-1");

        Assert.NotNull(u);
        Assert.Equal((9001, "Persona de Comunicación", "comunicacion@ejemplo.es", 0), (u.IdUsuario, u.Nombre, u.Email, u.Federacion));
        Assert.Equal(["3-2", "7-1"], u.Opciones.Order());   // el 7-2 está a «N»
    }

    [FactConDocker]
    public async Task Federacion_con_espacios_permiso_en_minusculas_y_sin_nombre()
    {
        var u = await Acceso("prueba.can", "clave-can");

        Assert.NotNull(u);
        Assert.Equal((13, "prueba.can"), (u.Federacion, u.Nombre));
        Assert.Equal(["7-1"], u.Opciones);
    }

    [FactConDocker]
    public async Task La_clave_distingue_mayusculas()
    {
        Assert.Null(await Acceso("prueba.fep", "clave-gestion-1"));
        Assert.Null(await Acceso("prueba.fep", ""));
    }

    [FactConDocker]
    public async Task No_entran_ni_las_bajas_ni_los_borrados_ni_los_repetidos_ni_una_federacion_rara()
    {
        Assert.Null(await Acceso("prueba.baja", "clave-baja"));
        Assert.Null(await Acceso("prueba.borrado", "clave-borrado"));
        Assert.Null(await Acceso("repetido", "clave-rep"));
        Assert.Null(await Acceso("prueba.rara", "clave-rara"));
        Assert.Null(await Acceso("nadie", "x"));
    }

    // ---------- Lectura ----------

    [FactConDocker]
    public async Task Una_noticia_con_su_torneo_su_primer_hashtag_y_sus_documentos()
    {
        var n = await Noticias(r => r.NoticiaAsync(9203, Web, default));
        var docs = await Noticias(r => r.DocumentosAsync(9203, default));

        Assert.NotNull(n);
        Assert.Equal((3, 9301, "Torneo de pruebas", "PrimerHashtag", "<p>Tres</p>"), (n.TipoNoticia, n.Torneo, n.TorneoTexto, n.Hashtag, n.Cuerpo));
        Assert.Equal(("bases.pdf", "Bases", "pdf"), (docs[0].Archivo, docs[0].Link, docs[0].Icono));
        Assert.Null(await Noticias(r => r.NoticiaAsync(9203, "GAL", default)));   // otra web
        Assert.Null(await Noticias(r => r.NoticiaAsync(9204, Web, default)));     // borrada
    }

    [FactConDocker]
    public async Task Catalogos_de_la_web()
    {
        var apartados = await Noticias(r => r.ApartadosAsync(Web, default));
        var torneos = await Noticias(r => r.TorneosAsync(0, new DateTime(2031, 1, 1), default));
        var hashtags = await Noticias(r => r.HashtagsAsync(Web, default));

        Assert.Equal([(9101, "Licencias")], apartados.Select(a => (a.Id, a.Texto)));
        Assert.Contains(torneos, t => t.IdPrueba == 9301 && t.Ciudad == "Mérida");
        Assert.Contains("SegundoHashtag", hashtags);
        Assert.Equal("Licencias.asp", await Noticias(r => r.LinkApartadoAsync(9101, Web, default)));
        Assert.Null(await Noticias(r => r.LinkApartadoAsync(9102, Web, default)));
        Assert.True(await Noticias(r => r.TorneoDeFederacionAsync(9301, 0, default)));
        Assert.False(await Noticias(r => r.TorneoDeFederacionAsync(9301, 13, default)));
    }

    // ---------- Escritura (en orden: comparten la web de pruebas) ----------

    [FactConDocker]
    public async Task Crear_editar_ordenar_ocultar_y_borrar_en_la_BD()
    {
        // Nueva, destacada en la posición 1: las dos que había pasan a 2 y 3.
        var (estado, id) = await Noticias(r => r.GuardarAsync(Nueva(orden: 1, hashtag: "NuevoHashtag",
            docs: [new DocumentoAGuardar(0, "reglamento-abc.pdf", "Reglamento", "pdf")]), default));
        Assert.Equal(EstadoEscrituraNoticia.Correcto, estado);
        Assert.True(id > 9204);

        var guardada = await Noticias(r => r.NoticiaAsync(id, Web, default));
        Assert.NotNull(guardada);
        Assert.Equal(("noticia.asp?Idnoticia=" + id, "NuevoHashtag", (int?)2031), (guardada.Link, guardada.Hashtag, guardada.Fecha?.Year));
        Assert.Equal([id, 9201, 9202], (await Noticias(r => r.DestacadasAsync(Web, default))).Select(n => n.IdNoticia));
        Assert.Equal([1, 2, 3], (await Noticias(r => r.DestacadasAsync(Web, default))).Select(n => n.Orden));
        var doc = Assert.Single(await Noticias(r => r.DocumentosAsync(id, default)));

        // Editar: cambia el texto del documento, el hashtag de 9203 no se toca si no cambia (conserva el segundo).
        var editada = Nueva(id, orden: 3, docs: [new DocumentoAGuardar(doc.IdArchivo, "reglamento-abc.pdf", "Reglamento 2031", "pdf")]) with { Titulo = "Editada" };
        Assert.Equal(EstadoEscrituraNoticia.Correcto, (await Noticias(r => r.GuardarAsync(editada, default))).Estado);
        Assert.Equal("Reglamento 2031", Assert.Single(await Noticias(r => r.DocumentosAsync(id, default))).Link);
        Assert.Equal([9201, 9202, id], (await Noticias(r => r.DestacadasAsync(Web, default))).Select(n => n.IdNoticia));

        // Un documento de otra noticia no se puede colar: no cambia nada.
        var ajeno = Nueva(id, docs: [new DocumentoAGuardar(doc.IdArchivo + 1000, "x.pdf", "x", "pdf")]) with { Titulo = "No debe guardarse" };
        Assert.Equal(EstadoEscrituraNoticia.DocumentoAjeno, (await Noticias(r => r.GuardarAsync(ajeno, default))).Estado);
        Assert.Equal("Editada", (await Noticias(r => r.NoticiaAsync(id, Web, default)))!.Titulo);

        // Orden: tiene que llegar el conjunto exacto.
        Assert.Equal(EstadoEscrituraNoticia.Conflicto, await Noticias(r => r.OrdenarAsync(Web, [9201, 9202], default)));
        Assert.Equal(EstadoEscrituraNoticia.Correcto, await Noticias(r => r.OrdenarAsync(Web, [id, 9202, 9201], default)));
        Assert.Equal([id, 9202, 9201], (await Noticias(r => r.DestacadasAsync(Web, default))).Select(n => n.IdNoticia));

        // Ocultar la quita de destacadas; sin foto no se puede publicar.
        Assert.Equal(EstadoEscrituraNoticia.Correcto, await Noticias(r => r.CambiarVisibleAsync(9202, Web, false, 9001, Ahora, default)));
        Assert.Equal([id, 9201], (await Noticias(r => r.DestacadasAsync(Web, default))).Select(n => n.IdNoticia));
        Assert.Equal(EstadoEscrituraNoticia.Incompleta, await Noticias(r => r.CambiarVisibleAsync(id, Web, true, 9001, Ahora, default)));
        Assert.Equal(EstadoEscrituraNoticia.NoExiste, await Noticias(r => r.CambiarVisibleAsync(9202, "GAL", true, 9001, Ahora, default)));

        // Borrar: lógico, y desaparece del listado y de las destacadas.
        Assert.Equal(EstadoEscrituraNoticia.Correcto, await Noticias(r => r.EliminarAsync(id, Web, 9001, Ahora, default)));
        Assert.Null(await Noticias(r => r.NoticiaAsync(id, Web, default)));
        Assert.Equal([9201], (await Noticias(r => r.DestacadasAsync(Web, default))).Select(n => n.IdNoticia));
        Assert.Equal([1], (await Noticias(r => r.DestacadasAsync(Web, default))).Select(n => n.Orden));
        Assert.Equal(EstadoEscrituraNoticia.NoExiste, await Noticias(r => r.EliminarAsync(id, Web, 9001, Ahora, default)));
        Assert.DoesNotContain(id, (await Noticias(r => r.DelAnioAsync(Web, 2031, default))).Select(n => n.IdNoticia));
    }

    [FactConDocker]
    public async Task Editar_una_que_no_es_de_la_web_no_existe()
    {
        Assert.Equal(EstadoEscrituraNoticia.NoExiste, (await Noticias(r => r.GuardarAsync(Nueva(5104), default))).Estado);
    }
}
