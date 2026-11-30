using System.Text.Json.Nodes;
using FEP.Application.Federacion;
using FEP.Application.Integraciones;
using FEP.Application.Territorios;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Legacy;

/// <summary>
/// Fachada Legacy de territorios: para los mismos datos, la respuesta es la MISMA que escribe hoy la API antigua en
/// producción (ver docs/api-antigua/territorios.md), por GET o POST y con las credenciales en query o formulario.
/// </summary>
public sealed class TerritoriosLegacyTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Credenciales = "Org_id=ORG&Secret_Key=CLAVE";

    private sealed class Falsos : ITerritoriosRepository, IFederacionesRepository, ICredencialesLegacy
    {
        public Task<int?> ValidarAsync(string? orgId, string? secretKey, CancellationToken ct) =>
            Task.FromResult<int?>(orgId == "ORG" && secretKey == "CLAVE" ? 1 : null);

        public Task<IReadOnlyList<Pais>> ObtenerPaisesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Pais>>([new(1, "España"), new(2, "Francia")]);

        public Task<IReadOnlyList<Comunidad>> ObtenerComunidadesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Comunidad>>([new(1, "Andalucía"), new(13, "Madrid")]);

        public Task<IReadOnlyList<Provincia>> ObtenerProvinciasAsync(int? idComunidad, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Provincia>>(idComunidad == 13 ? [new(28, "Madrid", 13)] : [new(28, "Madrid", 13), new(41, "Sevilla", 1)]);

        public Task<IReadOnlyList<FederacionFila>> ObtenerFederacionesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<FederacionFila>>([new(0, "Federación Española de Pádel", "FEP", 0)]);
    }

    private WebApplicationFactory<Program> Api() => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        var falsos = new Falsos();
        s.AddSingleton<ITerritoriosRepository>(falsos);
        s.AddSingleton<IFederacionesRepository>(falsos);
        s.AddSingleton<ICredencialesLegacy>(falsos);
    }));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    // Lo que escribe hoy cada .asp para estos datos (mismas claves, mismo orden de campos, mismos tipos).
    [Theory]
    [InlineData("provincias", """{"result":"100","provincias":[{"id":28,"provincia":"Madrid","comunidad":13},{"id":41,"provincia":"Sevilla","comunidad":1}]}""")]
    [InlineData("provincias?comunidad=13", """{"result":"100","provincias":[{"id":28,"provincia":"Madrid","comunidad":13}]}""")]
    [InlineData("comunidades", """{"result":"100","comunidades":[{"id":1,"comunidad":"Andalucía"},{"id":13,"comunidad":"Madrid"}]}""")]
    [InlineData("paises", """{"resultado":"100","paises":[{"id":1,"Paises":"España"},{"id":2,"Paises":"Francia"}]}""")]
    [InlineData("Historico", """{"resultado":"100","paises":[{"id":1,"Paises":"España"},{"id":2,"Paises":"Francia"}]}""")]
    [InlineData("federaciones", """{"result":"100","comunidades":[{"id":0,"federacion":"Federación Española de Pádel","abreviatura":"FEP","comunidad":0}]}""")]
    public async Task Responde_igual_que_la_API_antigua(string operacion, string esperado)
    {
        var separador = operacion.Contains('?', StringComparison.Ordinal) ? "&" : "?";

        var recibido = await Api().CreateClient().GetStringAsync(new Uri($"/API/Produccion/{operacion}{separador}{Credenciales}", UriKind.Relative));

        IgualQue(esperado, recibido);
    }

    [Theory]
    [InlineData("provincias", """{"result":"001","provincias":[]}""")]
    [InlineData("comunidades", """{"result":"001","comunidades":[]}""")]
    [InlineData("paises", """{"resultado":"001","paises":[]}""")]
    [InlineData("Historico", """{"resultado":"001","paises":[]}""")]
    [InlineData("federaciones", """{"result":"001","comunidades":[]}""")]
    public async Task Con_credenciales_incorrectas_responde_001_con_JSON_valido(string operacion, string esperado)
    {
        var recibido = await Api().CreateClient().GetStringAsync(new Uri($"/API/Produccion/{operacion}?Org_id=ORG&Secret_Key=MAL", UriKind.Relative));

        IgualQue(esperado, recibido);
    }

    [Fact]
    public async Task Acepta_POST_con_las_credenciales_en_el_formulario()
    {
        using var formulario = new FormUrlEncodedContent(new Dictionary<string, string> { ["Org_id"] = "ORG", ["Secret_Key"] = "CLAVE", ["comunidad"] = "13" });

        var respuesta = await Api().CreateClient().PostAsync(new Uri("/API/Produccion/provincias", UriKind.Relative), formulario);

        IgualQue("""{"result":"100","provincias":[{"id":28,"provincia":"Madrid","comunidad":13}]}""", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task La_ruta_no_distingue_mayusculas_como_IIS()
    {
        // La documentación pública escribe «Provincias»; el web.config, «provincias».
        var recibido = await Api().CreateClient().GetStringAsync(new Uri($"/API/Produccion/Provincias?{Credenciales}&comunidad=13", UriKind.Relative));

        IgualQue("""{"result":"100","provincias":[{"id":28,"provincia":"Madrid","comunidad":13}]}""", recibido);
    }

    [Fact]
    public async Task Una_comunidad_no_numerica_responde_400_en_vez_de_error_500()
    {
        var respuesta = await Api().CreateClient().GetAsync(new Uri($"/API/Produccion/provincias?{Credenciales}&comunidad=abc", UriKind.Relative));

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, respuesta.StatusCode);
    }
}
