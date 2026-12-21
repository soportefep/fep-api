using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Competicion;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>Las direcciones para elegir quién puntúa en un equipo. Las reglas, en <c>PuntuaEquipoTests</c> (FEP.Application.Tests).</summary>
public sealed class PuntuaEquipoApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Base = "/api/v1/competicion/equipos/puntua/";

    /// <summary>Equipo 901 con el plazo abierto (hasta 2099) y 902 con el plazo pasado (2001); torneo 29906 con plazo.</summary>
    private sealed class Falso : IPuntuaEquiposRepository
    {
        public List<int[]> Guardados { get; } = [];

        public Task<PlazoPuntuaFila?> PlazoAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult(idTorneo == 29906 ? new PlazoPuntuaFila(29906, new DateTime(2099, 1, 1, 12, 0, 0)) : null);

        public Task<EquipoPuntuaFila?> EquipoAsync(int id, CancellationToken ct) => Task.FromResult(id is 901 or 902
            ? new EquipoPuntuaFila(id, 29906, "CTO. EQUIPOS", $"{id}-M-1234", "EQUIPO", "CLUBES", null, null, 0,
                id == 901 ? new DateTime(2099, 1, 1, 12, 0, 0) : new DateTime(2001, 1, 1, 12, 0, 0), 2,
                [new(1, "ANA", 20, "S", "N"), new(2, "BEA", 10, "N", "S"), new(3, "CRIS", 5, "S", "S")])
            : null);

        public Task GuardarAsync(int idEquipo, IReadOnlyCollection<int> licencias, CancellationToken ct)
        {
            Guardados.Add([.. licencias]);
            return Task.CompletedTask;
        }
    }

    private static HttpClient Cliente(FabricaApi fabrica, Falso falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        s.AddSingleton<IPuntuaEquiposRepository>(falso))).CreateClient();

    private static Task<HttpResponseMessage> PostAsync(HttpClient cliente, string ruta, object cuerpo) =>
        cliente.PostAsJsonAsync(new Uri(Base + ruta, UriKind.Relative), cuerpo);

    [Fact]
    public async Task El_plazo_de_un_torneo_se_ve_sin_codigo()
    {
        using var cliente = Cliente(fabrica, new Falso());

        using var r = await cliente.GetAsync(new Uri(Base + "torneo/29906", UriKind.Relative));
        using var no = await cliente.GetAsync(new Uri(Base + "torneo/1", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using var json = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.GetProperty("abierto").GetBoolean());
        Assert.StartsWith("2099-01-01T12:00:00", json.RootElement.GetProperty("fechaLimite").GetString(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, no.StatusCode);
    }

    [Fact]
    public async Task Con_el_codigo_da_los_jugadores_y_sin_el_no()
    {
        using var cliente = Cliente(fabrica, new Falso());

        using var bien = await PostAsync(cliente, "901", new { codigo = "901-m-1234" });
        Assert.Equal(HttpStatusCode.OK, bien.StatusCode);
        Assert.True(bien.Headers.CacheControl?.NoStore);
        using var json = JsonDocument.Parse(await bien.Content.ReadAsStringAsync());
        Assert.Equal(2, json.RootElement.GetProperty("requeridos").GetInt32());
        Assert.Equal("ANA", json.RootElement.GetProperty("jugadores")[0].GetProperty("nombre").GetString());
        Assert.False(json.RootElement.GetProperty("jugadores")[0].GetProperty("variable").GetBoolean());

        foreach (var (ruta, codigo, estado) in new[]
        {
            ("901", "902-M-1234", HttpStatusCode.Forbidden), ("901", "", HttpStatusCode.BadRequest), ("999", "901-M-1234", HttpStatusCode.NotFound),
        })
        {
            using var r = await PostAsync(cliente, ruta, new { codigo });
            Assert.Equal(estado, r.StatusCode);
        }
    }

    [Fact]
    public async Task Guarda_con_el_plazo_abierto_y_no_despues()
    {
        var falso = new Falso();
        using var cliente = Cliente(fabrica, falso);

        using var bien = await PostAsync(cliente, "901/guardar", new { codigo = "901-M-1234", licencias = new[] { 2 } });
        using var cuentas = await PostAsync(cliente, "901/guardar", new { codigo = "901-M-1234", licencias = new[] { 2, 3 } });
        using var tarde = await PostAsync(cliente, "902/guardar", new { codigo = "902-M-1234", licencias = new[] { 2 } });

        Assert.Equal(HttpStatusCode.OK, bien.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, cuentas.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, tarde.StatusCode);
        using var json = JsonDocument.Parse(await tarde.Content.ReadAsStringAsync());
        Assert.Equal("plazo-cerrado", json.RootElement.GetProperty("motivo").GetString());
        Assert.Equal([2], Assert.Single(falso.Guardados));
    }
}
