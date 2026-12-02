using System.Net;
using System.Text.Json.Nodes;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>Calendario de la web (Calendario.asp; docs/web-antigua/competicion.md, lote 1).</summary>
public sealed class CalendarioTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private sealed class Falso : ICalendarioRepository, IReloj
    {
        public (int Federacion, int Anio, int? Categoria)? Ultima { get; private set; }

        public DateTimeOffset AhoraUtc => new(2033, 5, 1, 10, 0, 0, TimeSpan.Zero);

        public DateTimeOffset AhoraMadrid => AhoraUtc;

        public DateOnly HoyMadrid => new(2033, 5, 1);

        public Task<IReadOnlyList<int>> AniosAsync(int federacion, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<int>>(federacion == 0 ? [2031, 2030] : []);

        public Task<IReadOnlyList<PruebaCalendarioFila>> PruebasAsync(int federacion, int anio, int? categoria, CancellationToken ct)
        {
            Ultima = (federacion, anio, categoria);
            return Task.FromResult<IReadOnlyList<PruebaCalendarioFila>>(
            [
                new(9, new DateTime(2031, 1, 5), null, "Con enlace almohadilla", 1, "Absoluto", null, 501, "#"),
                new(7, new DateTime(2031, 3, 10), new DateTime(2031, 3, 12), "Open FEP 2031 ", 1, "Absoluto", "Madrid ", 500, "Previo.asp"),
                new(8, new DateTime(2031, 3, 10, 9, 30, 0), null, "Menores", 2, "Menores", "Sevilla", 0, null),
            ]);
        }

        public Task<ArchivoCalendarioFila?> ArchivoAsync(CancellationToken ct) =>
            Task.FromResult<ArchivoCalendarioFila?>(new("calendario fep.pdf", new DateTime(2031, 1, 15, 10, 0, 0), "licitacion.pdf", null, "S "));

        public Task<IReadOnlyList<CategoriaCalendarioFila>> CategoriasAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CategoriaCalendarioFila>>([new(1, "ABSOLUTO", "Absoluto "), new(2, "MENORES", null)]);
    }

    private readonly Falso falso = new();

    private WebApplicationFactory<Program> Api() => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<ICalendarioRepository>(falso);
        s.AddSingleton<IReloj>(falso);
    }));

    private async Task<HttpResponseMessage> Respuesta(string ruta) => await Api().CreateClient().GetAsync(new Uri(ruta, UriKind.Relative));

    private async Task<string> Get(string ruta) => await Api().CreateClient().GetStringAsync(new Uri(ruta, UriKind.Relative));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    [Fact]
    public async Task El_calendario_de_la_FEP_con_ficheros_y_enlace_al_torneo_solo_si_lo_tiene()
    {
        IgualQue("""
            {"federacion":0,"anio":2031,"solicitudOrganizacionAbierta":true,
             "documentos":{"calendarioUrl":"https://www.padelfederacion.es/refs/docs/calendario%20fep.pdf","actualizado":"2031-01-15T10:00:00",
                           "licitacionUrl":"https://www.padelfederacion.es/refs/docs/licitacion.pdf","calendarioLicitacionUrl":null},
             "pruebas":[
              {"id":9,"fechaInicio":"2031-01-05","fechaFin":null,"campeonato":"Con enlace almohadilla","idCategoria":1,"categoria":"Absoluto","sede":null,"idTorneo":null,"grupos":["absoluto"]},
              {"id":7,"fechaInicio":"2031-03-10","fechaFin":"2031-03-12","campeonato":"Open FEP 2031","idCategoria":1,"categoria":"Absoluto","sede":"Madrid","idTorneo":500,"grupos":["absoluto"]},
              {"id":8,"fechaInicio":"2031-03-10","fechaFin":null,"campeonato":"Menores","idCategoria":2,"categoria":"Menores","sede":"Sevilla","idTorneo":null,"grupos":["menores"]}]}
            """, await Get("/api/v1/competicion/calendario"));
        Assert.Equal((0, 2031, (int?)null), falso.Ultima);
    }

    [Fact]
    public async Task Una_autonomica_sin_ficheros_y_sin_anios_usa_el_actual()
    {
        var json = JsonNode.Parse(await Get("/api/v1/competicion/calendario?federacion=13&categoria=2"))!;

        Assert.Null(json["documentos"]);
        Assert.Equal(2033, json["anio"]!.GetValue<int>());
        Assert.Equal((13, 2033, (int?)2), falso.Ultima);
        await Get("/api/v1/competicion/calendario?federacion=13&anio=2029");
        Assert.Equal((13, 2029, (int?)null), falso.Ultima);
    }

    [Fact]
    public async Task Los_anios_y_las_categorias()
    {
        IgualQue("[2031,2030]", await Get("/api/v1/competicion/calendario/anios"));
        IgualQue("[]", await Get("/api/v1/competicion/calendario/anios?federacion=13"));
        IgualQue("""[{"id":1,"nombre":"Absoluto","clave":"ABSOLUTO","grupos":["absoluto"]},{"id":2,"nombre":"MENORES","clave":"MENORES","grupos":["menores"]}]""",
            await Get("/api/v1/competicion/calendario/categorias"));
    }

    [Theory]
    [InlineData("/api/v1/competicion/calendario?federacion=100")]
    [InlineData("/api/v1/competicion/calendario?federacion=-1")]
    [InlineData("/api/v1/competicion/calendario?anio=1800")]
    [InlineData("/api/v1/competicion/calendario?categoria=0")]
    [InlineData("/api/v1/competicion/calendario?anio=dos")]
    [InlineData("/api/v1/competicion/calendario/anios?federacion=100")]
    public async Task Parametros_no_validos_son_400(string ruta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Respuesta(ruta)).StatusCode);
    }
}
