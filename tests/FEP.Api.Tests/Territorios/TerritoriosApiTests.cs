using System.Net;
using System.Text.Json.Nodes;
using FEP.Application.Federacion;
using FEP.Application.Territorios;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Territorios;

/// <summary>Endpoints públicos nuevos de territorios y federaciones (sin credenciales, JSON camelCase coherente).</summary>
public sealed class TerritoriosApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private sealed class Falsos : ITerritoriosRepository, IFederacionesRepository
    {
        public Task<IReadOnlyList<Pais>> ObtenerPaisesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Pais>>([new(1, "España")]);

        public Task<IReadOnlyList<Comunidad>> ObtenerComunidadesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Comunidad>>([new(13, "Madrid")]);

        public Task<IReadOnlyList<Provincia>> ObtenerProvinciasAsync(int? idComunidad, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Provincia>>([new(28, "Madrid", 13)]);

        public Task<IReadOnlyList<FederacionFila>> ObtenerFederacionesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<FederacionFila>>([new(13, "Federación de Madrid", "MAD", 13, "www.fmpadel.com")]);
    }

    private WebApplicationFactory<Program> Api() => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        var falsos = new Falsos();
        s.AddSingleton<ITerritoriosRepository>(falsos);
        s.AddSingleton<IFederacionesRepository>(falsos);
    }));

    [Theory]
    [InlineData("/api/v1/territorios/paises", """[{"id":1,"nombre":"España"}]""")]
    [InlineData("/api/v1/territorios/comunidades", """[{"id":13,"nombre":"Madrid"}]""")]
    [InlineData("/api/v1/territorios/provincias?comunidad=13", """[{"id":28,"nombre":"Madrid","idComunidad":13}]""")]
    [InlineData("/api/v1/federacion/federaciones", """[{"id":13,"nombre":"Federación de Madrid","abreviatura":"MAD","idComunidad":13,"web":"https://www.fmpadel.com","banderaUrl":"https://www.padelfederacion.es/refs/images/13.jpg"}]""")]
    public async Task Devuelve_JSON_coherente_sin_credenciales(string ruta, string esperado)
    {
        var recibido = await Api().CreateClient().GetStringAsync(new Uri(ruta, UriKind.Relative));

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), recibido);
    }

    [Fact]
    public async Task Una_comunidad_fuera_de_rango_responde_400()
    {
        var respuesta = await Api().CreateClient().GetAsync(new Uri("/api/v1/territorios/provincias?comunidad=0", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
    }
}
