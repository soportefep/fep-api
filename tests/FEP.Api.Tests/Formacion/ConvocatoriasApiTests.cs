using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using FEP.Application.Formacion;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Formacion;

/// <summary>
/// GET /api/v1/formacion/convocatorias con un repositorio falso (sin BD): misma ruta, mismo JSON que la API de
/// web-fep-002 (comparado con su mock, que es lo que consume la web) y errores en ProblemDetails.
/// </summary>
public sealed class ConvocatoriasApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Ruta = "/api/v1/formacion/convocatorias";

    private sealed class RepositorioFalso : IConvocatoriasRepository
    {
        public Task<IReadOnlyList<ConvocatoriaFormacion>> ObtenerAbiertasAsync(
            IReadOnlyCollection<string> categoriasBd, DateTime ahoraMadrid, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ConvocatoriaFormacion>>(
            [
                // La misma convocatoria que el mock de web-fep-002 (Contratos/formacion-convocatorias.json).
                new("Curso de Juez Árbitro de Pádel en Silla", "Juez", new DateTime(2026, 11, 28), new DateTime(2026, 11, 28),
                    "ON LINE", "ON LINE", new DateTime(2026, 11, 20)),
            ]);
    }

    private HttpClient Cliente() => fabrica
        .WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<IConvocatoriasRepository, RepositorioFalso>()))
        .CreateClient();

    [Fact]
    public async Task Devuelve_exactamente_el_mismo_JSON_que_la_API_actual()
    {
        var esperado = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Contratos", "formacion-convocatorias.json")));

        var recibido = JsonNode.Parse(await Cliente().GetStringAsync(new Uri(Ruta, UriKind.Relative)));

        Assert.True(JsonNode.DeepEquals(esperado, recibido), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");
    }

    [Fact]
    public async Task Una_categoria_no_valida_responde_400_ProblemDetails_con_el_campo()
    {
        var respuesta = await Cliente().GetAsync(new Uri(Ruta + "?categoria=tenis", UriKind.Relative));
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.Equal("peticion-no-valida", cuerpo.GetProperty("code").GetString());
        Assert.True(cuerpo.GetProperty("errors").TryGetProperty("categoria", out _));
    }

    [Fact]
    public async Task Es_contenido_publico_cacheable()
    {
        var respuesta = await Cliente().GetAsync(new Uri(Ruta + "?categoria=juez", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.True(respuesta.Headers.CacheControl?.Public);
    }
}
