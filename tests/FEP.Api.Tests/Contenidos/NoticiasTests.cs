using System.Net;
using System.Text.Json.Nodes;
using FEP.Application.Contenidos;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Contenidos;

/// <summary>Contenidos (lote 3): noticias.</summary>
public sealed class NoticiasTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private static readonly NoticiaFila Relacionada = new(5101, new DateTime(2029, 6, 1, 9, 0, 0), "Noticia de 2029", null, null, "noticia.asp?Idnoticia=5101", 2, 1, "Menores");

    private sealed class Falso : INoticiasRepository
    {
        public FiltroNoticias? UltimoFiltro { get; private set; }

        public Task<(int Total, IReadOnlyList<NoticiaFila> Pagina)> NoticiasAsync(FiltroNoticias filtro, CancellationToken ct)
        {
            UltimoFiltro = filtro;
            return Task.FromResult<(int, IReadOnlyList<NoticiaFila>)>((7, [
                new(5002, new DateTime(2030, 3, 2, 10, 0, 0), "Segunda ``destacada``", "Resumen <b>dos</b>", "2222222222.jpg", "https://externa.example/nota", 1, null, "Absoluto ,Menores, ,absoluto"),
                Relacionada]));
        }

        public Task<IReadOnlyList<int>> AniosAsync(CancellationToken ct, SeccionNoticias seccion = SeccionNoticias.General) =>
            Task.FromResult<IReadOnlyList<int>>(seccion == SeccionNoticias.Menores ? [2025] : [2030, 2029]);

        public Task<IReadOnlyList<string>> EtiquetasAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>(["Absoluto", "Menores"]);

        public Task<(NoticiaDetalleFila? Noticia, IReadOnlyList<AdjuntoNoticiaFila> Adjuntos, IReadOnlyList<NoticiaFila> Relacionadas)> NoticiaAsync(
            int id, int relacionadas, CancellationToken ct) =>
            Task.FromResult<(NoticiaDetalleFila?, IReadOnlyList<AdjuntoNoticiaFila>, IReadOnlyList<NoticiaFila>)>(id != 5001 ? (null, [], []) : (
                new NoticiaDetalleFila(5001, new DateTime(2030, 3, 1, 10, 0, 0), new DateTime(2030, 3, 5, 12, 0, 0), "Primera ``destacada``", null,
                    "<p onclick=\"x()\">Cuerpo <b>uno</b></p><script>alert(1)</script><iframe src=\"https://x.example\"></iframe>", "1111111111.jpg", "grande 1.jpg", 1, null, "Menores"),
                [new("https://torneo.example", "Web del torneo", "WEB "), new("bases.pdf", "Bases", null)],
                [Relacionada]));
    }

    private readonly Falso falso = new();

    private WebApplicationFactory<Program> Api() =>
        fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<INoticiasRepository>(falso)));

    private async Task<HttpResponseMessage> Respuesta(string ruta) => await Api().CreateClient().GetAsync(new Uri(ruta, UriKind.Relative));

    private async Task<string> Get(string ruta) => await Api().CreateClient().GetStringAsync(new Uri(ruta, UriKind.Relative));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    private const string RelacionadaJson = """
        {"id":5101,"titulo":"Noticia de 2029","resumen":null,"fecha":"2029-06-01T09:00:00","imagenUrl":null,
         "enlace":"https://www.padelfederacion.es/noticia.asp?Idnoticia=5101","externo":false,"visitas":1,"etiquetas":["Menores"]}
        """;

    [Fact]
    public async Task El_listado_paginado_con_etiquetas_separadas_y_sin_html()
    {
        IgualQue($$"""
            {"total":7,"pagina":2,"limite":2,"items":[
             {"id":5002,"titulo":"Segunda \"destacada\"","resumen":"Resumen dos","fecha":"2030-03-02T10:00:00",
              "imagenUrl":"https://www.padelfederacion.es/refs/Noticias/2222222222.jpg","enlace":"https://externa.example/nota","externo":true,
              "visitas":0,"etiquetas":["Absoluto","Menores"]},
             {{RelacionadaJson}}]}
            """, await Get("/api/v1/contenidos/noticias?seccion=Mujer-y-Padel&anio=2030&mes=3&etiqueta=%20Menores%20&pagina=2&limite=2"));
        Assert.Equal(new FiltroNoticias(SeccionNoticias.MujerYPadel, 2030, 3, "Menores", 2, 2), falso.UltimoFiltro);

        await Get("/api/v1/contenidos/noticias");
        Assert.Equal(new FiltroNoticias(SeccionNoticias.General, null, null, null, 1, 20), falso.UltimoFiltro);
    }

    [Fact]
    public async Task Las_del_circuito_de_menores_solo_llevan_enlace_si_es_una_direccion_completa()
    {
        var noticias = JsonNode.Parse(await Get("/api/v1/contenidos/noticias?seccion=menores"))!["items"]!;
        Assert.Equal(new FiltroNoticias(SeccionNoticias.Menores, null, null, null, 1, 20), falso.UltimoFiltro);
        Assert.Equal("https://externa.example/nota", (string?)noticias[0]!["enlace"]);
        Assert.Null((string?)noticias[1]!["enlace"]);   // noticia.asp?Idnoticia=: se abre en su página
        IgualQue("[2025]", await Get("/api/v1/contenidos/noticias/anios?seccion=menores"));
        Assert.False((bool)JsonNode.Parse(await Get("/api/v1/contenidos/noticias/5001"))!["circuitoMenores"]!);
    }

    [Theory]
    [InlineData("/api/v1/contenidos/noticias/anios?seccion=otra")]
    [InlineData("/api/v1/contenidos/noticias?seccion=otra")]
    [InlineData("/api/v1/contenidos/noticias?mes=3")]   // el mes va con un año
    [InlineData("/api/v1/contenidos/noticias?anio=2030&mes=0")]
    [InlineData("/api/v1/contenidos/noticias?limite=101")]
    [InlineData("/api/v1/contenidos/noticias?q=a")]   // texto de menos de 2 caracteres
    [InlineData("/api/v1/contenidos/noticias?q=a%20b%20c")]   // sin ninguna palabra de 2 letras
    public async Task Parametros_no_validos_son_400(string ruta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Respuesta(ruta)).StatusCode);
    }

    [Fact]
    public async Task Busca_por_texto_cada_palabra_una_vez_y_como_mucho_cinco()
    {
        await Get("/api/v1/contenidos/noticias?q=%20Campeonato%20de%20ESPAÑA%20campeonato%20a%20menores%20veteranos%20silla%20extra%20&anio=2030");

        var filtro = falso.UltimoFiltro!;
        Assert.Equal(2030, filtro.Anio);
        Assert.Equal(["Campeonato", "de", "ESPAÑA", "menores", "veteranos"], filtro.Palabras);

        // Sin texto (o solo espacios), sin búsqueda.
        await Get("/api/v1/contenidos/noticias?q=%20%20");
        Assert.Null(falso.UltimoFiltro!.Palabras);
        Assert.Equal(HttpStatusCode.BadRequest, (await Respuesta("/api/v1/contenidos/noticias?q=" + new string('x', 101))).StatusCode);
    }

    [Fact]
    public async Task El_detalle_con_el_cuerpo_saneado_adjuntos_y_relacionadas()
    {
        var json = await Get("/api/v1/contenidos/noticias/5001");
        var noticia = JsonNode.Parse(json)!;
        var cuerpo = (string)noticia["cuerpoHtml"]!;

        Assert.Equal("<p>Cuerpo <b>uno</b></p>", cuerpo);
        Assert.Equal(("Primera \"destacada\"", "2030-03-05T12:00:00", "https://www.padelfederacion.es/refs/Noticias/grande%201.jpg"),
            ((string)noticia["titulo"]!, (string)noticia["fechaModificacion"]!, (string)noticia["imagenCuerpoUrl"]!));
        IgualQue("""
            [{"titulo":"Web del torneo","url":"https://torneo.example","tipo":"web"},
             {"titulo":"Bases","url":"https://www.padelfederacion.es/refs/Noticias/bases.pdf","tipo":null}]
            """, noticia["adjuntos"]!.ToJsonString());
        IgualQue("[" + RelacionadaJson + "]", noticia["relacionadas"]!.ToJsonString());
    }

    [Fact]
    public async Task Una_noticia_que_no_se_publica_es_404_y_anios_y_etiquetas()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Respuesta("/api/v1/contenidos/noticias/5104")).StatusCode);
        IgualQue("[2030,2029]", await Get("/api/v1/contenidos/noticias/anios"));
        IgualQue("""["Absoluto","Menores"]""", await Get("/api/v1/contenidos/noticias/etiquetas"));
    }
}
