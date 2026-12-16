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
/// Eliminar un equipo inscrito (antes Camp_Equipos_ModificarEquipo.asp + Camp_Equipos_Equipo_Intro.asp, accion=eliminar):
/// hasta el cierre de la inscripción y solo con el código de ese equipo. Y la lista pública de clubes preinscritos
/// (antes Camp_Equipos_Clubes.asp), sin los datos del responsable.
/// </summary>
public sealed class InscripcionesEquiposApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Base = "/api/v1/competicion/inscripciones/equipos/";
    private static readonly DateTime Ahora = new(2031, 5, 1, 11, 0, 0);

    private static InscripcionEquipoFila Equipo(int id, DateTime? fin, string? codigo, int? num = null, bool copa = false, string clase = "CLUBES") =>
        new(id, 7401, "Cto. Equipos Prueba", new DateTime(2031, 6, 8), fin, codigo, "M", null, "Club de Pádel Ejemplo",
            "Federación de Pádel de Madrid", num, clase, "CAPITAN PRUEBA", copa, ["ROSA PRUEBA", "LUIS PRUEBA", " "]);

    private sealed class Falso : IInscripcionesEquiposRepository, IReloj
    {
        public Dictionary<int, InscripcionEquipoFila> Equipos { get; } = new()
        {
            [501] = Equipo(501, Ahora.AddDays(3), "501-M-1234", num: 2),
            [502] = Equipo(502, Ahora.AddDays(3), "502-M-9876"),
            [503] = Equipo(503, Ahora.AddMinutes(-1), "503-M-0001"),
            [504] = Equipo(504, Ahora.AddDays(3), null),
            [505] = Equipo(505, Ahora.AddDays(3), "505-M-5555", copa: true),
            [506] = Equipo(506, null, "506-M-6666"),
            [507] = Equipo(507, Ahora.AddDays(3), "507-M-7777", clase: "AUTONOMICA"),
        };

        public List<string> Eliminados { get; } = [];

        public CacheQueApunta Cache { get; } = new();

        public ClubesPreinscritosDatos? Clubes { get; set; } = new(7401, "Cto. Equipos Prueba", "S", "absoluto", "CLUBES",
        [
            new("Club Zeta", "Madrid", new DateTime(2031, 3, 5), 1, 0, null, "N"),
            new("Club Alfa", "Madrid", new DateTime(2031, 3, 2), 2, 1, 0, "s"),
            new("Club Norte", "Asturias", null, -1, null, 3, null),
            new("  ", "Madrid", null, 1, 1, 1, "S"),
        ]);

        public Task<InscripcionEquipoFila?> EquipoAsync(int id, CancellationToken ct) => Task.FromResult(Equipos.GetValueOrDefault(id));

        public Task<bool> EliminarAsync(int id, DateTime ahora, CancellationToken ct)
        {
            Eliminados.Add($"{id}:{ahora:yyyy-MM-dd HH:mm}");
            return Task.FromResult(Equipos.Remove(id));
        }

        public Task<ClubesPreinscritosDatos?> ClubesPreinscritosAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult(idTorneo == 7401 ? Clubes : null);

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
        s.AddSingleton<IInscripcionesEquiposRepository>(falso);
        s.AddSingleton<IReloj>(falso);
        s.AddSingleton(new IntentosCodigoEquipo(falso));
        s.AddSingleton<IOutputCacheStore>(falso.Cache);
    })).CreateClient();

    private static Task<HttpResponseMessage> Eliminar(HttpClient cliente, int id, string? codigo) =>
        cliente.PostAsJsonAsync(new Uri($"{Base}{id}/eliminar", UriKind.Relative), new { codigo });

    private static async Task<JsonElement> Json(HttpClient cliente, string url) =>
        await (await cliente.GetAsync(new Uri(url, UriKind.Relative))).Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task Ensena_el_equipo_y_si_se_puede_eliminar_sin_el_codigo_ni_el_contacto()
    {
        var cliente = Cliente(new Falso());

        var r = await cliente.GetAsync(new Uri(Base + "501", UriKind.Relative));
        var json = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.True(json.GetProperty("abierta").GetBoolean());
        Assert.True(json.GetProperty("sePuedeEliminar").GetBoolean());
        Assert.Equal("Club de Pádel Ejemplo - Equipo 2", json.GetProperty("nombre").GetString());
        Assert.Equal("Masculino", json.GetProperty("genero").GetString());
        Assert.Equal("CAPITAN PRUEBA", json.GetProperty("capitan").GetString());
        Assert.Equal(0, json.GetProperty("jugadores").GetArrayLength());   // con la inscripción abierta, solo con el código
        Assert.True(json.GetProperty("jugadoresOcultos").GetBoolean());
        var cerrado = await Json(cliente, Base + "503");
        Assert.Equal(2, cerrado.GetProperty("jugadores").GetArrayLength());
        Assert.False(cerrado.GetProperty("jugadoresOcultos").GetBoolean());
        Assert.DoesNotContain("501-M-1234", json.GetRawText(), StringComparison.Ordinal);

        Assert.Equal("Club de Pádel Ejemplo", (await Json(cliente, Base + "502")).GetProperty("nombre").GetString());
        Assert.Equal("Federación de Pádel de Madrid", (await Json(cliente, Base + "507")).GetProperty("nombre").GetString());
        Assert.False((await Json(cliente, Base + "503")).GetProperty("abierta").GetBoolean());
        Assert.False((await Json(cliente, Base + "506")).GetProperty("abierta").GetBoolean());   // sin fecha de cierre: cerrada
        Assert.False((await Json(cliente, Base + "505")).GetProperty("sePuedeEliminar").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri(Base + "999", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Con_el_codigo_del_equipo_se_elimina_y_se_borra_la_cache_de_inscritos()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        var r = await Eliminar(cliente, 501, "  501-m-1234 ");
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        Assert.Equal("501:2031-05-01 11:00", Assert.Single(falso.Eliminados));
        Assert.Equal("inscritos", Assert.Single(falso.Cache.Etiquetas));
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri(Base + "501", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Eliminar(cliente, 501, "501-M-1234")).StatusCode);
    }

    [Fact]
    public async Task El_codigo_de_otro_equipo_no_sirve()
    {
        var falso = new Falso();
        var r = await Eliminar(Cliente(falso), 502, "501-M-1234");

        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Contains("no es el de este equipo", await r.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Empty(falso.Eliminados);
    }

    [Fact]
    public async Task Sin_codigo_o_sin_codigo_guardado_no_se_elimina()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        Assert.Equal(HttpStatusCode.BadRequest, (await Eliminar(cliente, 501, null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Eliminar(cliente, 501, "   ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Eliminar(cliente, 501, new string('A', 51))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Eliminar(cliente, 504, "cualquiera")).StatusCode);
        Assert.Empty(falso.Eliminados);
    }

    [Fact]
    public async Task Cerrada_la_inscripcion_o_en_la_copa_no_se_elimina()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        var cerrada = await Eliminar(cliente, 503, "503-M-0001");
        Assert.Equal(HttpStatusCode.Conflict, cerrada.StatusCode);
        Assert.Equal("inscripcion-cerrada", (await cerrada.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("motivo").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await Eliminar(cliente, 506, "506-M-6666")).StatusCode);

        var copa = await Eliminar(cliente, 505, "505-M-5555");
        Assert.Equal(HttpStatusCode.Conflict, copa.StatusCode);
        Assert.Equal("copa", (await copa.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("motivo").GetString());
        Assert.Empty(falso.Eliminados);
        Assert.Empty(falso.Cache.Etiquetas);
    }

    [Fact]
    public async Task Tras_cinco_codigos_equivocados_el_equipo_se_bloquea()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        for (var i = 0; i < IntentosClave.Maximo; i++)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Eliminar(cliente, 502, $"MALO-{i}")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Eliminar(cliente, 502, "502-M-9876")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Eliminar(cliente, 501, "501-M-1234")).StatusCode);   // los demás equipos, no
        Assert.Equal("501:2031-05-01 11:00", Assert.Single(falso.Eliminados));
    }

    [Fact]
    public async Task Los_clubes_preinscritos_salen_por_comunidad_y_nombre_sin_datos_del_responsable()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        var json = await Json(cliente, "/api/v1/competicion/torneos/7401/clubes-preinscritos");
        Assert.Equal("ABSOLUTO", json.GetProperty("modalidad").GetString());
        Assert.False(json.GetProperty("porFederacion").GetBoolean());
        var clubes = json.GetProperty("clubes").EnumerateArray().ToList();
        Assert.Equal(["Club Norte", "Club Alfa", "Club Zeta"], clubes.Select(c => c.GetProperty("nombre").GetString()));
        Assert.Equal((2, 1, 0, true, "2031-03-02"), (clubes[1].GetProperty("equiposMasculinos").GetInt32(), clubes[1].GetProperty("equiposFemeninos").GetInt32(),
            clubes[1].GetProperty("equiposMixtos").GetInt32(), clubes[1].GetProperty("codigoEnviado").GetBoolean(), clubes[1].GetProperty("fecha").GetString()));
        Assert.Equal((0, 3, false), (clubes[0].GetProperty("equiposMasculinos").GetInt32(), clubes[0].GetProperty("equiposMixtos").GetInt32(), clubes[0].GetProperty("codigoEnviado").GetBoolean()));
        Assert.Equal(8, clubes[0].EnumerateObject().Count());   // nombre, comunidad, fecha, tres números, el envío y el pago: nada más
        Assert.All(clubes, c => Assert.Equal(JsonValueKind.Null, c.GetProperty("idPago").ValueKind));

        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri("/api/v1/competicion/torneos/9999/clubes-preinscritos", UriKind.Relative))).StatusCode);
        falso.Clubes = falso.Clubes! with { Visible = "N" };
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri("/api/v1/competicion/torneos/7401/clubes-preinscritos", UriKind.Relative))).StatusCode);
    }

    [Theory]
    [InlineData(null, "P", null, 0, "N", 1, true)]        // sin pagar: se ofrece seguir
    [InlineData("0190", "P", null, 0, "N", 1, true)]      // pago rechazado
    [InlineData("0000", "P", null, 0, "N", 1, false)]     // pagada
    [InlineData(null, "T", null, 0, "N", 1, false)]       // mandó el justificante de la transferencia
    [InlineData(null, "P", "03/04/2031 9:15:00", 0, "N", 1, false)]   // la FEP ya le ha dado la clave
    [InlineData(null, "P", null, 5, "N", 1, false)]       // la cobra su federación
    [InlineData(null, "P", null, 0, "S", 1, false)]       // empresas: pagan por otro lado
    [InlineData(null, "P", null, 0, "N", -1, false)]      // inscripción cerrada
    public async Task Solo_a_quien_le_falta_pagar_se_le_da_el_numero_para_seguir_con_el_pago(
        string? respuesta, string fp, string? mandado, int federacion, string empresas, int dias, bool seguir)
    {
        var falso = new Falso();
        falso.Clubes = falso.Clubes! with
        {
            IdFederacion = federacion, Empresas = empresas, FinInscripcion = Ahora.AddDays(dias),
            Clubes = [new("Club Uno", "Madrid", null, 1, 0, 0, mandado, null, 77, 120m, respuesta, fp)],
        };
        var cliente = fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<IInscripcionesEquiposRepository>(falso);
            s.AddSingleton<IReloj>(falso);
            s.AddSingleton<IOutputCacheStore>(falso.Cache);
            s.AddSingleton(new OpcionesPagoInscripcion
            {
                UrlRedsys = "https://sis-t.redsys.es:25443/sis/realizarPago", CodigoComercio = "999008881", Terminal = "1",
                Clave = "sq7HjrUOBfKmC576ILgskD5srU870gJ7", UrlNotificacion = "https://api/x", UrlWeb = "https://web/",
            });
        })).CreateClient();

        var club = (await Json(cliente, "/api/v1/competicion/torneos/7401/clubes-preinscritos")).GetProperty("clubes")[0];

        Assert.Equal(seguir ? 77 : null, club.GetProperty("idPago").Deserialize<int?>());
    }

    [Theory]
    [InlineData("03/04/2031 9:15:00", true)]   // la gestión escribe la fecha del envío
    [InlineData("S", true)]
    [InlineData("N", false)]
    [InlineData("  ", false)]
    [InlineData(null, false)]
    public async Task El_codigo_esta_enviado_si_la_gestion_ha_puesto_la_fecha(string? mandadoMail, bool enviado)
    {
        var falso = new Falso();
        falso.Clubes = falso.Clubes! with { Clubes = [new("Club Uno", "Madrid", null, 1, 0, 0, mandadoMail)] };

        var json = await Json(Cliente(falso), "/api/v1/competicion/torneos/7401/clubes-preinscritos");

        Assert.Equal(enviado, json.GetProperty("clubes")[0].GetProperty("codigoEnviado").GetBoolean());
    }

    [Fact]
    public async Task En_un_torneo_por_federaciones_salen_las_que_la_gestion_da_de_alta_sin_nombre()
    {
        var falso = new Falso();
        falso.Clubes = falso.Clubes! with
        {
            ClaseEquipos = "AUTONOMICA",
            Clubes = [new(null, "Federación Prueba", null, 1, 1, 0, "03/04/2031 9:15:00", "Federación Prueba"), new(null, null, null, 1, 0, 0, null)],
        };

        var json = await Json(Cliente(falso), "/api/v1/competicion/torneos/7401/clubes-preinscritos");

        Assert.True(json.GetProperty("porFederacion").GetBoolean());
        var unica = Assert.Single(json.GetProperty("clubes").EnumerateArray());   // sin nombre ni federación no se puede enseñar
        Assert.Equal("Federación Prueba", unica.GetProperty("nombre").GetString());
    }
}
