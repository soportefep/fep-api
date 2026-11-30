using System.Net;
using System.Text.Json.Nodes;
using FEP.Application.Contenidos;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Contenidos;

/// <summary>Contenidos (lote 2): documentos por categoría y circulares.</summary>
public sealed class DocumentosWebTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private sealed class Falso : IDocumentosWebRepository
    {
        public (string Pagina, bool PorRevision)? UltimaCategoria { get; private set; }

        public FiltroCirculares? UltimoFiltro { get; private set; }

        public Task<IReadOnlyList<DocumentoCategoriaFila>> DocumentosAsync(string pagina, bool porRevision, CancellationToken ct)
        {
            UltimaCategoria = (pagina, porRevision);
            return Task.FromResult<IReadOnlyList<DocumentoCategoriaFila>>([
                new("Normativa de <b>competición</b>", "normativa 2030.pdf", "PDF ", "2030-01 "), new(null, null, null, null)]);
        }

        public Task<(int Total, IReadOnlyList<CircularFila> Pagina)> CircularesAsync(FiltroCirculares filtro, CancellationToken ct)
        {
            UltimoFiltro = filtro;
            return Task.FromResult<(int, IReadOnlyList<CircularFila>)>((3, [
                new(2, "CIRCULAR 02-2030-SG", "Descuento del 10% en <i>licencias</i>", new DateTime(2030, 2, 20), "CIRCULAR 02-2030-SG.pdf")]));
        }

        public Task<IReadOnlyList<int>> AniosCircularesAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<int>>([2030, 2029]);
    }

    private readonly Falso falso = new();

    private WebApplicationFactory<Program> Api() =>
        fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IDocumentosWebRepository>(falso)));

    private async Task<string> Get(string ruta) => await Api().CreateClient().GetStringAsync(new Uri(ruta, UriKind.Relative));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    [Fact]
    public async Task Los_documentos_de_una_categoria_con_url_codificada_y_titulo_sin_html()
    {
        IgualQue("""
            {"categoria":"normativas","elementos":[
             {"titulo":"Normativa de competición","revision":"2030-01","url":"https://www.padelfederacion.es/refs/docs/normativa%202030.pdf","tipo":"pdf"},
             {"titulo":"","revision":null,"url":null,"tipo":null}]}
            """, await Get("/api/v1/contenidos/documentos?categoria=Normativas"));
        Assert.Equal(("normativa", true), falso.UltimaCategoria);

        await Get("/api/v1/contenidos/documentos?categoria=tarifas-arbitraje");
        Assert.Equal(("tarifas", false), falso.UltimaCategoria);
    }

    [Theory]
    [InlineData("/api/v1/contenidos/documentos")]
    [InlineData("/api/v1/contenidos/documentos?categoria=dopaje")]   // hoy la página no pinta su lista
    [InlineData("/api/v1/contenidos/circulares?mes=13")]
    [InlineData("/api/v1/contenidos/circulares?limite=101")]
    [InlineData("/api/v1/contenidos/circulares?pagina=0")]
    public async Task Parametros_no_validos_son_400(string ruta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Api().CreateClient().GetAsync(new Uri(ruta, UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Las_circulares_paginadas_con_su_propio_fichero()
    {
        IgualQue("""
            {"total":3,"pagina":2,"limite":1,"items":[
             {"id":2,"referencia":"CIRCULAR 02-2030-SG","asunto":"Descuento del 10% en licencias","fecha":"2030-02-20T00:00:00",
              "url":"https://www.padelfederacion.es/refs/docs/CIRCULAR%2002-2030-SG.pdf"}]}
            """, await Get("/api/v1/contenidos/circulares?anio=2030&mes=2&texto=%20descuento%20&pagina=2&limite=1"));
        Assert.Equal(new FiltroCirculares(2030, 2, "descuento", 2, 1), falso.UltimoFiltro);
        IgualQue("[2030,2029]", await Get("/api/v1/contenidos/circulares/anios"));
    }
}
