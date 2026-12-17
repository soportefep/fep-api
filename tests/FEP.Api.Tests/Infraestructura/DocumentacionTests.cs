using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Api.Tests.Soporte;

namespace FEP.Api.Tests.Infraestructura;

/// <summary>
/// La documentación (OpenAPI y /docs) solo se publica en desarrollo o si se activa <c>Documentacion:Publicar</c>.
/// Los tests se ejecutan en el entorno «Testing», donde por defecto no se publica.
/// </summary>
public sealed class DocumentacionTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private static readonly Uri OpenApi = new("/openapi/v1.json", UriKind.Relative);
    private static readonly Uri Docs = new("/docs", UriKind.Relative);

    [Fact]
    public async Task Por_defecto_no_se_publica_la_documentacion()
    {
        var cliente = fabrica.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(OpenApi)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(Docs)).StatusCode);
    }

    [Fact]
    public async Task Activada_publica_el_documento_OpenAPI_con_la_informacion_de_la_FEP()
    {
        var cliente = fabrica.Con(("Documentacion:Publicar", "true")).CreateClient();

        var documento = await cliente.GetFromJsonAsync<JsonElement>(OpenApi);

        Assert.Equal("API de la Federación Española de Pádel", documento.GetProperty("info").GetProperty("title").GetString());
        Assert.Equal("v1", documento.GetProperty("info").GetProperty("version").GetString());
    }

    [Fact]
    public async Task Activada_publica_la_documentacion_navegable_sin_la_CSP_estricta()
    {
        var cliente = fabrica.Con(("Documentacion:Publicar", "true")).CreateClient();

        var respuesta = await cliente.GetAsync(Docs);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("text/html", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.False(respuesta.Headers.Contains("Content-Security-Policy"));
    }

    [Fact]
    public async Task Los_campos_de_un_formulario_con_ficheros_van_en_un_solo_objeto()
    {
        var cliente = fabrica.Con(("Documentacion:Publicar", "true")).CreateClient();

        var documento = await cliente.GetFromJsonAsync<JsonElement>(OpenApi);

        var formulario = documento.GetProperty("paths").GetProperty("/api/v1/competicion/torneos/{id}/preinscripcion").GetProperty("post")
            .GetProperty("requestBody").GetProperty("content").GetProperty("multipart/form-data").GetProperty("schema");
        Assert.Equal(["autorizacion", "datos", "justificante"], formulario.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order());
        Assert.False(formulario.TryGetProperty("allOf", out _));
    }

    [Fact]
    public async Task El_contrato_no_depende_del_sistema_operativo()
    {
        // Si un texto llevara \r\n (Windows), el contrato generado en la CI (Linux) no coincidiría con el subido.
        var cliente = fabrica.Con(("Documentacion:Publicar", "true")).CreateClient();

        var documento = await cliente.GetStringAsync(OpenApi);

        Assert.DoesNotContain("\\r\\n", documento, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", documento, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_resto_de_respuestas_mantienen_la_CSP_estricta()
    {
        var respuesta = await fabrica.CreateClient().GetAsync(new Uri("/health/live", UriKind.Relative));

        Assert.Equal("default-src 'none'; frame-ancestors 'none'", respuesta.Headers.GetValues("Content-Security-Policy").Single());
    }
}
