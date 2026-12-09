using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>
/// Eliminar la inscripción de una pareja (antes Camp_Parejas_ModInscripcion.asp + Camp_Parejas_ModInscripcionOK.asp):
/// hasta el cierre de la inscripción y solo con el código de inscripción de esa pareja.
/// </summary>
public sealed class InscripcionesParejasApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Base = "/api/v1/competicion/inscripciones/parejas/";
    private static readonly DateTime Ahora = new(2031, 5, 1, 11, 0, 0);

    private sealed class Falso : IInscripcionesParejasRepository, IReloj
    {
        public Dictionary<int, InscripcionParejaFila> Parejas { get; } = new()
        {
            [401] = new(401, 7301, "Open Prueba", new DateTime(2031, 5, 20), Ahora.AddDays(3), "ABC-1234", ["ROSA PRUEBA", "TOMAS PRUEBA"]),
            [402] = new(402, 7301, "Open Prueba", new DateTime(2031, 5, 20), Ahora.AddDays(3), "XYZ-9876", ["ANA PRUEBA", "LUIS PRUEBA"]),
            [403] = new(403, 7302, "Cerrado Prueba", new DateTime(2031, 5, 8), Ahora.AddMinutes(-1), "CER-0001", ["SARA PRUEBA", "PABLO PRUEBA"]),
            [404] = new(404, 7301, "Open Prueba", new DateTime(2031, 5, 20), Ahora.AddDays(3), null, ["SIN CODIGO", ""]),
        };

        public List<string> Eliminadas { get; } = [];

        public CacheQueApunta Cache { get; } = new();

        public Task<InscripcionParejaFila?> ParejaAsync(int id, CancellationToken ct) => Task.FromResult(Parejas.GetValueOrDefault(id));

        public Task<bool> EliminarAsync(int id, DateTime ahora, CancellationToken ct)
        {
            Eliminadas.Add($"{id}:{ahora:yyyy-MM-dd HH:mm}");
            return Task.FromResult(Parejas.Remove(id));
        }

        public DateTimeOffset AhoraUtc => new DateTimeOffset(Ahora, TimeSpan.FromHours(2)).ToUniversalTime();
        public DateTimeOffset AhoraMadrid => new(Ahora, TimeSpan.FromHours(2));
        public DateOnly HoyMadrid => DateOnly.FromDateTime(Ahora);
    }

    /// <summary>Caché de salida que no guarda nada y apunta qué etiquetas se borran.</summary>
    private sealed class CacheQueApunta : IOutputCacheStore
    {
        public List<string> Etiquetas { get; } = [];

        public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken)
        {
            Etiquetas.Add(tag);
            return ValueTask.CompletedTask;
        }

        public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => ValueTask.FromResult<byte[]?>(null);

        public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken) =>
            ValueTask.CompletedTask;
    }

    private HttpClient Cliente(Falso falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IInscripcionesParejasRepository>(falso);
        s.AddSingleton<IReloj>(falso);
        s.AddSingleton(new IntentosCodigoInscripcion(falso));
        s.AddSingleton<IOutputCacheStore>(falso.Cache);
    })).CreateClient();

    private static Task<HttpResponseMessage> Eliminar(HttpClient cliente, int id, string? codigo) =>
        cliente.PostAsJsonAsync(new Uri($"{Base}{id}/eliminar", UriKind.Relative), new { codigo });

    [Fact]
    public async Task Ensena_la_pareja_y_si_se_puede_eliminar_sin_el_codigo()
    {
        var cliente = Cliente(new Falso());

        var r = await cliente.GetAsync(new Uri(Base + "401", UriKind.Relative));
        var json = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.True(json.GetProperty("abierta").GetBoolean());
        Assert.Equal(7301, json.GetProperty("idTorneo").GetInt32());
        Assert.Equal(2, json.GetProperty("jugadores").GetArrayLength());
        Assert.DoesNotContain("ABC-1234", json.GetRawText(), StringComparison.Ordinal);

        var cerrada = await (await cliente.GetAsync(new Uri(Base + "403", UriKind.Relative))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(cerrada.GetProperty("abierta").GetBoolean());
        Assert.Equal(1, (await (await cliente.GetAsync(new Uri(Base + "404", UriKind.Relative))).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jugadores").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri(Base + "999", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Con_el_codigo_de_la_pareja_se_elimina()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        Assert.Empty(falso.Cache.Etiquetas);
        var r = await Eliminar(cliente, 401, "  abc-1234 ");
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        Assert.Equal("401:2031-05-01 11:00", Assert.Single(falso.Eliminadas));
        Assert.Equal("inscritos", Assert.Single(falso.Cache.Etiquetas));   // la lista de inscritos deja de estar en caché
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri(Base + "401", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Eliminar(cliente, 401, "ABC-1234")).StatusCode);
    }

    [Fact]
    public async Task El_codigo_de_otra_pareja_no_sirve()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        // En el ASP, el código de cualquier inscripción abría cualquier otra.
        var r = await Eliminar(cliente, 402, "ABC-1234");
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Contains("no es el de la inscripción de esta pareja", await r.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Empty(falso.Eliminadas);
    }

    [Fact]
    public async Task Sin_codigo_o_sin_codigo_guardado_no_se_elimina()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        Assert.Equal(HttpStatusCode.BadRequest, (await Eliminar(cliente, 401, null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Eliminar(cliente, 401, "   ")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Eliminar(cliente, 404, "cualquiera")).StatusCode);
        Assert.Empty(falso.Eliminadas);
    }

    [Fact]
    public async Task Con_la_inscripcion_cerrada_no_se_elimina()
    {
        var falso = new Falso();
        var r = await Eliminar(Cliente(falso), 403, "CER-0001");

        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal("inscripcion-cerrada", (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("motivo").GetString());
        Assert.Empty(falso.Eliminadas);
    }

    [Fact]
    public async Task Tras_cinco_codigos_equivocados_la_pareja_se_bloquea()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        for (var i = 0; i < IntentosClave.Maximo; i++)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Eliminar(cliente, 402, $"MALO-{i}")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Eliminar(cliente, 402, "XYZ-9876")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Eliminar(cliente, 401, "ABC-1234")).StatusCode);   // las demás parejas, no
        Assert.Equal("401:2031-05-01 11:00", Assert.Single(falso.Eliminadas));
    }
}
