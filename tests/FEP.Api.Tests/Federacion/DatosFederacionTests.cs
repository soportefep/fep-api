using System.Net;
using System.Text.Json.Nodes;
using FEP.Application.Comun;
using FEP.Application.Federacion;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Federacion;

/// <summary>Ficha y estadísticas de una federación (Datos_Federacion.asp).</summary>
public sealed class DatosFederacionTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private sealed class Falso : IDatosFederacionRepository, IReloj
    {
        public int? UltimoAnio { get; private set; }

        public DateTimeOffset AhoraUtc => new(2031, 12, 31, 23, 30, 0, TimeSpan.Zero);

        // 31/12 a las 23:30 UTC ya es 2032 en Madrid: el año es el de Madrid.
        public DateTimeOffset AhoraMadrid => new(2032, 1, 1, 0, 30, 0, TimeSpan.FromHours(1));

        public DateOnly HoyMadrid => new(2032, 1, 1);

        public Task<FichaFederacionFila?> FichaAsync(int id, CancellationToken ct) => Task.FromResult(id switch
        {
            13 => new FichaFederacionFila(13, "Federación de Madrid ", "MAD", 13, "Presidencia ", " ", "28013", "Madrid", null, " 910000013 ",
                "fed@madrid.example", "www.madrid.example"),
            0 => new FichaFederacionFila(0, "FEP", "FEP", 0, null, null, null, null, null, null, null, "https://www.padelfederacion.es"),
            _ => null,
        });

        public Task<EstadisticasFederacionFila> EstadisticasAsync(int id, int anio, CancellationToken ct)
        {
            UltimoAnio = anio;
            return Task.FromResult(new EstadisticasFederacionFila(
                id == 0 ? 30 : 10, 4, 2, 7, 6, 4, 1, 2, 3, 4,
                [new(1, 12), new(13, 10), new(8, 10), new(2, 3)],
                [new(2031, 9), new(2012, 5), new(2032, 999)]));
        }
    }

    private readonly Falso falso = new();

    private WebApplicationFactory<Program> Api() => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IDatosFederacionRepository>(falso);
        s.AddSingleton<IReloj>(falso);
    }));

    private async Task<HttpResponseMessage> Respuesta(string ruta) => await Api().CreateClient().GetAsync(new Uri(ruta, UriKind.Relative));

    private async Task<string> Get(string ruta) => await Api().CreateClient().GetStringAsync(new Uri(ruta, UriKind.Relative));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    [Fact]
    public async Task La_ficha_con_telefonos_sin_vacios_web_con_esquema_y_bandera()
    {
        IgualQue("""
            {"id":13,"nombre":"Federación de Madrid","abreviatura":"MAD","idComunidad":13,"presidente":"Presidencia","direccion":null,
             "codigoPostal":"28013","localidad":"Madrid","telefonos":["910000013"],"email":"fed@madrid.example",
             "web":"https://www.madrid.example","banderaUrl":"https://www.padelfederacion.es/refs/images/13.jpg"}
            """, await Get("/api/v1/federacion/federaciones/13"));
    }

    [Fact]
    public async Task Las_estadisticas_del_anio_de_Madrid_con_puesto_desempatado_por_id()
    {
        IgualQue("""
            {"anio":2032,"licenciasJugador":10,"puesto":3,"licenciasTecnico":4,"licenciasArbitro":2,"clubes":7,
             "genero":{"masculino":6,"femenino":4},"edades":{"menores":1,"sub23":2,"senior":3,"veteranos":4},
             "evolucion":[{"anio":2012,"licencias":5},{"anio":2031,"licencias":9},{"anio":2032,"licencias":10}]}
            """, await Get("/api/v1/federacion/federaciones/13/estadisticas"));
        Assert.Equal(2032, falso.UltimoAnio);
    }

    [Fact]
    public async Task La_FEP_no_tiene_puesto()
    {
        var json = JsonNode.Parse(await Get("/api/v1/federacion/federaciones/0/estadisticas"))!;

        Assert.Null(json["puesto"]);
        Assert.Equal(30, json["licenciasJugador"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("/api/v1/federacion/federaciones/7")]
    [InlineData("/api/v1/federacion/federaciones/7/estadisticas")]
    [InlineData("/api/v1/federacion/federaciones/abc")]
    public async Task Lo_que_no_existe_es_404(string ruta)
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Respuesta(ruta)).StatusCode);
    }
}
