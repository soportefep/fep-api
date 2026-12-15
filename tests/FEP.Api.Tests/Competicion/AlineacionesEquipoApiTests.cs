using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Competicion;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>Las direcciones de las alineaciones de un equipo. Las reglas, en <c>AlineacionesEquipoTests</c> (FEP.Application.Tests).</summary>
public sealed class AlineacionesEquipoApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Base = "/api/v1/competicion/inscripciones/equipos/";

    /// <summary>Equipos inventados de un torneo sin cuadros.</summary>
    private sealed class Falso : IAlineacionesEquiposRepository, ITorneoCompeticionRepository
    {
        public int Guardados { get; private set; }

        public Task<CuadrosTorneoDatos?> CuadrosAsync(int idPrueba, CancellationToken ct) => Task.FromResult<CuadrosTorneoDatos?>(null);

        public Task<InscritosTorneoDatos?> InscritosAsync(int idPrueba, CancellationToken ct) => throw new NotSupportedException();

        public Task<EquiposTorneoDatos?> EquiposAsync(int idPrueba, CancellationToken ct) => throw new NotSupportedException();

        public Task<EquipoAlineacionFila?> EquipoAsync(int id, CancellationToken ct) => Task.FromResult(id is 901 or 902
            ? new EquipoAlineacionFila(id, 999999, "CTO. EQUIPOS", $"{id}-M-1234", "EQUIPO", "CAPITANA", 2031, [new(1, "ANA", null, null, 10, 1980, true)], "J", id == 901 ? 7 : null)
            : null);

        public Task<IReadOnlyList<ParejaGuardadaFila>> GuardadasAsync(int idEquipo, int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ParejaGuardadaFila>>([]);

        public Task<IReadOnlyDictionary<int, string>> CapitanesAsync(int idTorneo, IReadOnlyCollection<int> equipos, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<int, string>>(equipos.ToDictionary(x => x, x => "CAPITAN " + x));

        public Task GuardarAsync(GuardadoAlineacion alineacion, CancellationToken ct)
        {
            Guardados++;
            return Task.CompletedTask;
        }
    }

    private static HttpClient Cliente(FabricaApi fabrica, Falso falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IAlineacionesEquiposRepository>(falso);
        s.AddSingleton<ITorneoCompeticionRepository>(falso);
    })).CreateClient();

    private static Task<HttpResponseMessage> PostAsync(HttpClient cliente, string ruta, object cuerpo) =>
        cliente.PostAsJsonAsync(new Uri(Base + ruta, UriKind.Relative), cuerpo);

    [Fact]
    public async Task Con_el_codigo_da_el_equipo_y_sin_el_no()
    {
        using var cliente = Cliente(fabrica, new Falso());

        using var bien = await PostAsync(cliente, "901/alineaciones", new { codigo = "901-m-1234" });
        Assert.Equal(HttpStatusCode.OK, bien.StatusCode);
        Assert.True(bien.Headers.CacheControl?.NoStore);
        using var json = JsonDocument.Parse(await bien.Content.ReadAsStringAsync());
        Assert.Equal(30, json.RootElement.GetProperty("minutosAntes").GetInt32());
        Assert.Equal("ANA", json.RootElement.GetProperty("jugadores")[0].GetProperty("nombre").GetString());

        foreach (var (ruta, codigo, estado) in new[]
        {
            ("901/alineaciones", "902-M-1234", HttpStatusCode.Forbidden), ("901/alineaciones", "", HttpStatusCode.BadRequest),
            ("999/alineaciones", "901-M-1234", HttpStatusCode.NotFound),
        })
        {
            using var r = await PostAsync(cliente, ruta, new { codigo });
            Assert.Equal(estado, r.StatusCode);
        }
    }

    [Fact]
    public async Task No_guarda_un_partido_que_no_es_suyo()
    {
        var falso = new Falso();
        using var cliente = Cliente(fabrica, falso);
        using var r = await PostAsync(cliente, "901/alineaciones/guardar", new { codigo = "901-M-1234", clave = "inventada", parejas = new[] { new { licencia1 = 1, licencia2 = 2 } } });

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(0, falso.Guardados);
    }

    [Fact]
    public async Task El_codigo_no_se_manda_ni_se_ensena_a_quien_no_es_el_capitan()
    {
        using var cliente = Cliente(fabrica, new Falso());
        foreach (var (equipo, licencia, estado) in new (int, int?, HttpStatusCode)[]
        {
            (901, null, HttpStatusCode.BadRequest), (901, 8, HttpStatusCode.Forbidden), (902, 7, HttpStatusCode.Conflict), (999, 7, HttpStatusCode.NotFound),
        })
        {
            using var r = await PostAsync(cliente, $"{equipo}/codigo", new { licenciaCapitan = licencia });
            Assert.Equal(estado, r.StatusCode);
            Assert.DoesNotContain("-M-1234", await r.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task El_limite_es_por_equipo_y_no_por_la_ip_de_la_web()
    {
        using var cliente = Cliente(fabrica, new Falso());
        HttpStatusCode ultimo = default;
        for (var i = 0; i < 400 && ultimo != HttpStatusCode.TooManyRequests; i++)
        {
            using var r = await PostAsync(cliente, "901/alineaciones", new { codigo = "901-M-1234" });
            ultimo = r.StatusCode;
        }

        using var otro = await PostAsync(cliente, "902/alineaciones", new { codigo = "902-M-1234" });
        Assert.Equal((HttpStatusCode.TooManyRequests, HttpStatusCode.OK), (ultimo, otro.StatusCode));
    }
}
