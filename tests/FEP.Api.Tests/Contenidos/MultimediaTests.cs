using System.Net;
using System.Text.Json.Nodes;
using FEP.Application.Contenidos;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Contenidos;

/// <summary>Contenidos (lote 4): galerías multimedia y micrositios.</summary>
public sealed class MultimediaTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private static readonly GaleriaFila Fotos = new(1, "Campeonato de prueba", new DateTime(2029, 12, 20), "FOT", "ABSOLUTO ", "2030/portada 1.jpg", 3, 15, "#");
    private static readonly GaleriaFila Videos = new(3, "Vídeos", new DateTime(2030, 1, 6), "VID", null, null, null, null, "https://album.example/fep");

    private sealed class Falso : IMultimediaRepository
    {
        public FiltroGalerias? UltimoFiltro { get; private set; }

        public Task<(int Total, IReadOnlyList<GaleriaFila> Pagina)> GaleriasAsync(FiltroGalerias filtro, CancellationToken ct)
        {
            UltimoFiltro = filtro;
            return Task.FromResult<(int, IReadOnlyList<GaleriaFila>)>((2, [Videos, Fotos]));
        }

        public Task<IReadOnlyList<int>> AniosGaleriasAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<int>>([2030, 2029]);

        public Task<(GaleriaFila? Galeria, IReadOnlyList<ElementoGaleriaFila> Elementos)> GaleriaAsync(int id, CancellationToken ct) =>
            Task.FromResult<(GaleriaFila?, IReadOnlyList<ElementoGaleriaFila>)>(id switch
            {
                1 => (Fotos, [new("final 1.jpg", "Final", 1)]),
                3 => (Videos, [new("https://www.youtube.com/embed/abcdefghijk", "Uno", 1), new("dQw4w9WgXcQ", null, 2), new("javascript:alert(1)", null, 3)]),
                _ => (null, []),
            });

        public Task<(MicrositioFila? Micrositio, IReadOnlyList<OpcionMicrositioFila> Opciones)> MicrositioAsync(int id, CancellationToken ct) =>
            Task.FromResult<(MicrositioFila?, IReadOnlyList<OpcionMicrositioFila>)>(id is 7 or 25
                ? (new MicrositioFila(id, "Circuito de prueba", new DateTime(2030, 3, 1, 10, 0, 0)), [new(71, "Presentación", "NORMAL ", 1), new(72, "Inscripción", "SIMPOSIO", 2)])
                : (null, []));

        public Task<(PostMicrositioFila? Post, IReadOnlyList<ArchivoMicrositioFila> Archivos)> PublicacionAsync(int idMicrositio, int idOpcion, CancellationToken ct) =>
            Task.FromResult<(PostMicrositioFila?, IReadOnlyList<ArchivoMicrositioFila>)>((
                new PostMicrositioFila("Bienvenida", "<p>Texto</p><script>alert(1)</script>"),
                [new("Bases", "bases circuito.pdf", "PDF"), new("Web", "https://circuito.example", null)]));
    }

    private readonly Falso falso = new();

    private WebApplicationFactory<Program> Api() =>
        fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IMultimediaRepository>(falso)));

    private async Task<HttpResponseMessage> Respuesta(string ruta) => await Api().CreateClient().GetAsync(new Uri(ruta, UriKind.Relative));

    private async Task<string> Get(string ruta) => await Api().CreateClient().GetStringAsync(new Uri(ruta, UriKind.Relative));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    private const string FotosJson = """
        {"id":1,"titulo":"Campeonato de prueba","fecha":"2029-12-20T00:00:00","tipo":"fotos","categoria":"absoluto",
         "portadaUrl":"https://www.padelfederacion.es/refs/Multimedia/2030/portada%201.jpg","numElementos":3,"visitas":15,"urlExterna":null}
        """;

    [Fact]
    public async Task Las_galerias_paginadas_con_portada_y_url_externa()
    {
        IgualQue($$"""
            {"total":2,"pagina":1,"limite":20,"items":[
             {"id":3,"titulo":"Vídeos","fecha":"2030-01-06T00:00:00","tipo":"videos","categoria":null,"portadaUrl":null,"numElementos":0,"visitas":0,
              "urlExterna":"https://album.example/fep"},
             {{FotosJson}}]}
            """, await Get("/api/v1/contenidos/multimedia/galerias?anio=2030&tipo=Videos&categoria=veteranos"));
        Assert.Equal(new FiltroGalerias(2030, "VID", "VETERANOS", 1, 20), falso.UltimoFiltro);
        IgualQue("[2030,2029]", await Get("/api/v1/contenidos/multimedia/galerias/anios"));
    }

    [Theory]
    [InlineData("/api/v1/contenidos/multimedia/galerias?tipo=audio")]
    [InlineData("/api/v1/contenidos/multimedia/galerias?categoria=junior")]
    [InlineData("/api/v1/contenidos/multimedia/galerias?limite=0")]
    public async Task Parametros_no_validos_son_400(string ruta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Respuesta(ruta)).StatusCode);
    }

    [Fact]
    public async Task Las_fotos_en_la_carpeta_del_anio_del_evento_y_los_videos_por_codigo_o_url()
    {
        IgualQue($$"""
            {"galeria":{{FotosJson}},"elementos":[
             {"url":"https://www.padelfederacion.es/refs/Multimedia/2029/final%201.jpg","subtitulo":"Final","orden":1,"youtubeId":null}]}
            """, await Get("/api/v1/contenidos/multimedia/galerias/1"));
        IgualQue("""
            [{"url":"https://www.youtube.com/embed/abcdefghijk","subtitulo":"Uno","orden":1,"youtubeId":"abcdefghijk"},
             {"url":"https://www.youtube.com/embed/dQw4w9WgXcQ","subtitulo":null,"orden":2,"youtubeId":"dQw4w9WgXcQ"},
             {"url":null,"subtitulo":null,"orden":3,"youtubeId":null}]
            """, JsonNode.Parse(await Get("/api/v1/contenidos/multimedia/galerias/3"))!["elementos"]!.ToJsonString());
        Assert.Equal(HttpStatusCode.NotFound, (await Respuesta("/api/v1/contenidos/multimedia/galerias/2")).StatusCode);
    }

    [Fact]
    public async Task El_micrositio_y_sus_opciones()
    {
        IgualQue("""
            {"id":7,"titulo":"Circuito de prueba","actualizado":"2030-03-01T10:00:00","opcionInicial":71,"opciones":[
             {"id":71,"titulo":"Presentación","tipo":"normal","orden":1},{"id":72,"titulo":"Inscripción","tipo":"simposio","orden":2}]}
            """, await Get("/api/v1/contenidos/micrositios/7"));
        IgualQue("""
            {"id":71,"micrositioId":7,"micrositio":"Circuito de prueba","titulo":"Presentación","tipo":"normal","subtitulo":"Bienvenida",
             "html":"<p>Texto</p>","archivos":[
              {"titulo":"Bases","url":"https://www.padelfederacion.es/Paginas/Microsites/bases%20circuito.pdf","tipo":"pdf"},
              {"titulo":"Web","url":"https://circuito.example","tipo":null}]}
            """, await Get("/api/v1/contenidos/micrositios/7/opciones/71"));
        IgualQue("""
            {"id":72,"micrositioId":7,"micrositio":"Circuito de prueba","titulo":"Inscripción","tipo":"simposio","subtitulo":null,"html":null,"archivos":[]}
            """, await Get("/api/v1/contenidos/micrositios/7/opciones/72"));
    }

    [Theory]
    [InlineData("/api/v1/contenidos/micrositios/8")]               // no se publica
    [InlineData("/api/v1/contenidos/micrositios/25")]              // Asamblea: módulo Federación
    [InlineData("/api/v1/contenidos/micrositios/25/opciones/71")]
    [InlineData("/api/v1/contenidos/micrositios/7/opciones/99")]   // opción de otro micrositio u oculta
    public async Task Lo_que_no_se_publica_es_404(string ruta)
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Respuesta(ruta)).StatusCode);
    }
}
