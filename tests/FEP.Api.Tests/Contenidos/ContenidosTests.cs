using System.Net;
using System.Text.Json.Nodes;
using FEP.Application.Contenidos;
using FEP.Application.Integraciones;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Contenidos;

/// <summary>Contenidos (lote 1): portada y fachada Legacy de Documentos, con el HTML saneado de verdad.</summary>
public sealed class ContenidosTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string C = "Org_id=ORG&Secret_Key=CLAVE";

    private sealed class Falsos : IContenidosRepository, ICredencialesLegacy
    {
        public int UltimoLimite { get; private set; }

        public Task<int?> ValidarAsync(string? orgId, string? secretKey, CancellationToken ct) =>
            Task.FromResult<int?>(orgId == "ORG" && secretKey == "CLAVE" ? 1 : null);

        public Task<IReadOnlyList<DocumentoFederacionFila>> DocumentosFederacionAsync(int federacion, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DocumentoFederacionFila>>(federacion != 1 ? [] : [
                new("Calendario 2030.pdf", "Calendario temporada 2030 ", "S"), new("normativa.pdf", "Normativa \"competición\"", "N "), new(null, null, null)]);

        public Task<IReadOnlyList<NoticiaDestacadaFila>> NoticiasDestacadasAsync(int limite, CancellationToken ct)
        {
            UltimoLimite = limite;
            return Task.FromResult<IReadOnlyList<NoticiaDestacadaFila>>([
                new(5002, new DateTime(2030, 3, 2, 10, 0, 0), "Segunda destacada", null, "2222222222.jpg", "https://externa.example/nota", "_blank", 1),
                new(5001, new DateTime(2030, 3, 1, 10, 0, 0), "Primera ``destacada``", "Resumen <b>uno</b>", "1111111111.jpg", "noticia.asp?Idnoticia=5001", "_parent", 2),
                new(5003, null, "Solo titular", null, null, "#", "_parent ", 3)]);
        }

        public Task<IReadOnlyList<BannerFila>> BannersAsync(TipoBanner tipo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<BannerFila>>(tipo switch
            {
                TipoBanner.Evento => [new(1, "Campeonato de España", "06 NOV <script>alert(1)</script><b>ZARAGOZA</b>", "cto 2030.jpg", "Camp_Equipos.asp?Id=1", "_blank ", 2)],
                TipoBanner.Destacado => [new(5, "Pádel adaptado", null, "adaptado.jpg", "Padel-Adaptado.asp", "_parent", 1)],
                _ => [new(4, "Consejo Superior", null, "csd.png", "https://csd.example", "_blank", 1)],
            });

        public Task<IReadOnlyList<AvisoFila>> AvisosAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AvisoFila>>([
                new(1, new DateTime(2030, 3, 10, 9, 30, 0), "Cierre de <a href=\"javascript:alert(1)\" onclick=\"x()\">licencias</a> <a href=\"https://x.example\">aquí</a>", "Licencias_Intro.asp", "_parent")]);

        public Task<IReadOnlyList<PatrocinadorFila>> PatrocinadoresAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PatrocinadorFila>>([
                new(2, "Colabora", "colabora.png", "https://colabora.example", 1, "C"), new(1, "Marca Uno", "marca1.png", "www.marca1.example", 2, "P", 1)]);

        public Task<IReadOnlyList<FotoGaleriaFila>> UltimasFotosAsync(int limite, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<FotoGaleriaFila>>([new(1, "final 1.jpg", "Final", new DateTime(2029, 12, 20), new DateTime(2030, 1, 2, 12, 0, 0))]);

        public Task<IReadOnlyList<OpcionMenuFila>> MenuAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<OpcionMenuFila>>([
                new(10, "Federación", 1, "#", "_parent", null, 1, null), new(20, "Tienda", 2, "https://tienda.example", "_blank", "tienda.png", 1, null),
                new(12, "Estatutos", 1, "Documentos_Estatutos.asp", "_parent", null, 2, 10), new(11, "Órganos de gobierno", 2, "Organos_De_Gobierno", "_parent", null, 2, 10)]);

        public Task<IReadOnlyList<RedSocialFila>> RedesSocialesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<RedSocialFila>>([new("X", "https://x.example/fep", "x.png", 1)]);
    }

    private readonly Falsos falsos = new();

    private WebApplicationFactory<Program> Api() => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IContenidosRepository>(falsos);
        s.AddSingleton<ICredencialesLegacy>(falsos);
    }));

    private async Task<string> Get(string ruta) => await Api().CreateClient().GetStringAsync(new Uri(ruta, UriKind.Relative));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    [Fact]
    public async Task Documentos_Legacy_responde_lo_mismo_que_el_ASP()
    {
        IgualQue("""
            {"result":"100","Documentos":[
             {"Nombre":"Calendario temporada 2030","Calendario":"S","url":"https://padelfederacion.es/Paginas/Docs/Calendario 2030.pdf"},
             {"Nombre":"Normativa \"competición\"","Calendario":"N ","url":"https://padelfederacion.es/Paginas/Docs/normativa.pdf"},
             {"Nombre":"","Calendario":"","url":"https://padelfederacion.es/Paginas/Docs/"}]}
            """, await Get("/API/Produccion/Documentos?federacion=1&" + C));
        IgualQue("""{"result":"100","Documentos":[]}""", await Get("/API/Produccion/Documentos?federacion=99&" + C));
        IgualQue("""{"result":"001","Documentos":[]}""", await Get("/API/Produccion/Documentos"));   // credenciales antes que federación
        IgualQue("""{"result":"002","Documentos":[]}""", await Get("/API/Produccion/Documentos?federacion=%20&" + C));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await Api().CreateClient().GetAsync(new Uri("/API/Produccion/Documentos?federacion=0%20OR%201%20LIKE%201&" + C, UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Las_destacadas_con_urls_absolutas_comillas_deshechas_y_sin_html()
    {
        IgualQue("""
            [{"id":5002,"titulo":"Segunda destacada","resumen":null,"fecha":"2030-03-02T10:00:00","imagenUrl":"https://www.padelfederacion.es/refs/Noticias/2222222222.jpg",
              "enlace":"https://externa.example/nota","ventana":"_blank","orden":1},
             {"id":5001,"titulo":"Primera \"destacada\"","resumen":"Resumen uno","fecha":"2030-03-01T10:00:00","imagenUrl":"https://www.padelfederacion.es/refs/Noticias/1111111111.jpg",
              "enlace":"https://www.padelfederacion.es/noticia.asp?Idnoticia=5001","ventana":"_parent","orden":2},
             {"id":5003,"titulo":"Solo titular","resumen":null,"fecha":null,"imagenUrl":null,"enlace":null,"ventana":"_parent","orden":3}]
            """, await Get("/api/v1/contenidos/noticias/destacadas"));
        Assert.Equal(6, falsos.UltimoLimite);
    }

    [Fact]
    public async Task Los_banners_de_cada_tipo_con_su_carpeta_y_el_html_saneado()
    {
        IgualQue("""
            [{"tipo":"evento","titulo":"Campeonato de España","textoHtml":"06 NOV <b>ZARAGOZA</b>",
              "imagenUrl":"https://www.padelfederacion.es/refs/images/Banners/cto%202030.jpg",
              "enlace":"https://www.padelfederacion.es/Camp_Equipos.asp?Id=1","ventana":"_blank","orden":2}]
            """, await Get("/api/v1/contenidos/banners?tipo=evento"));
        Assert.Contains("\"imagenUrl\":\"https://www.padelfederacion.es/refs/images/adaptado.jpg\"", await Get("/api/v1/contenidos/banners?tipo=Destacado"), StringComparison.Ordinal);
        Assert.Contains("\"imagenUrl\":\"https://www.padelfederacion.es/refs/images/banners/csd.png\"", await Get("/api/v1/contenidos/banners?tipo=interes"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/api/v1/contenidos/banners")]
    [InlineData("/api/v1/contenidos/banners?tipo=popup")]
    [InlineData("/api/v1/contenidos/banners?tipo=1")]
    [InlineData("/api/v1/contenidos/noticias/destacadas?limite=0")]
    [InlineData("/api/v1/contenidos/multimedia/fotos/ultimas?limite=51")]
    public async Task Parametros_no_validos_son_400(string ruta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Api().CreateClient().GetAsync(new Uri(ruta, UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Los_avisos_quitan_scripts_eventos_y_enlaces_javascript()
    {
        var aviso = JsonNode.Parse(await Get("/api/v1/contenidos/avisos"))![0]!;
        var texto = (string)aviso["textoHtml"]!;

        Assert.DoesNotContain("javascript", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick", texto, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("licencias", texto, StringComparison.Ordinal);
        Assert.Contains("href=\"https://x.example\"", texto, StringComparison.Ordinal);
        Assert.Equal(("2030-03-10T09:30:00", "https://www.padelfederacion.es/Licencias_Intro.asp"), ((string)aviso["fecha"]!, (string)aviso["enlace"]!));
    }

    [Fact]
    public async Task Patrocinadores_menu_redes_y_fotos()
    {
        IgualQue("""
            [{"nombre":"Colabora","tipo":"colaborador","logoUrl":"https://www.padelfederacion.es/refs/images/banners/colabora.png","enlace":"https://colabora.example","orden":1,"nivel":null},
             {"nombre":"Marca Uno","tipo":"patrocinador","logoUrl":"https://www.padelfederacion.es/refs/images/banners/marca1.png","enlace":"https://www.marca1.example","orden":2,"nivel":"principal"}]
            """, await Get("/api/v1/contenidos/patrocinadores"));
        IgualQue("""
            [{"id":10,"texto":"Federación","enlace":null,"ventana":"_parent","icono":null,"orden":1,"hijos":[
               {"id":12,"texto":"Estatutos","enlace":"https://www.padelfederacion.es/Documentos_Estatutos.asp","ventana":"_parent","icono":null,"orden":1,"hijos":[]},
               {"id":11,"texto":"Órganos de gobierno","enlace":"https://www.padelfederacion.es/Organos_De_Gobierno","ventana":"_parent","icono":null,"orden":2,"hijos":[]}]},
             {"id":20,"texto":"Tienda","enlace":"https://tienda.example","ventana":"_blank","icono":"tienda.png","orden":2,"hijos":[]}]
            """, await Get("/api/v1/contenidos/menu"));
        IgualQue("""[{"nombre":"X","url":"https://x.example/fep","icono":"x.png","orden":1}]""", await Get("/api/v1/contenidos/redes-sociales"));
        IgualQue("""
            [{"idGaleria":1,"url":"https://www.padelfederacion.es/refs/Multimedia/2029/final%201.jpg","subtitulo":"Final",
              "fechaEvento":"2029-12-20T00:00:00","fechaModificacion":"2030-01-02T12:00:00"}]
            """, await Get("/api/v1/contenidos/multimedia/fotos/ultimas"));
    }

    [Fact]
    public async Task La_portada_lo_junta_todo()
    {
        var portada = JsonNode.Parse(await Get("/api/v1/contenidos/portada"))!;

        Assert.Equal(3, portada["noticiasDestacadas"]!.AsArray().Count);
        Assert.Equal(("evento", "destacado", "interes"), (
            (string)portada["eventos"]![0]!["tipo"]!, (string)portada["destacados"]![0]!["tipo"]!, (string)portada["interes"]![0]!["tipo"]!));
        Assert.Equal((1, 2, 1, 2, 1), (portada["avisos"]!.AsArray().Count, portada["patrocinadores"]!.AsArray().Count,
            portada["fotosUltimas"]!.AsArray().Count, portada["menu"]!.AsArray().Count, portada["redesSociales"]!.AsArray().Count));
    }
}
