using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>
/// Certificado de participación de los torneos por equipos y por parejas: solo con la clave personal de la licencia, cuando ha cerrado
/// la inscripción y el jugador ha firmado las autorizaciones, y con un máximo de claves equivocadas por licencia.
/// </summary>
public sealed class CertificadosApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Base = "/api/v1/competicion/certificados/equipos/";
    private static readonly DateTime Ahora = new(2031, 5, 1, 11, 0, 0);

    private sealed class Falso : ICertificadosRepository, IReloj
    {
        public Dictionary<int, JugadorCertificadoFila> Jugadores { get; } = new()
        {
            [101] = new(101, 990201, "ROSA", "FIRMADA", "PRUEBA", " 00000001R ", true, 7201, "Cto. Equipos Prueba ", 2031,
                new DateTime(2031, 5, 8), new DateTime(2031, 5, 10), Ahora.AddDays(-10), "Club Ejemplo", "Madrid"),
            [102] = new(102, 990202, "TOMAS", "SINFIRMA", null, "00000002W", false, 7201, "Cto. Equipos Prueba", 2031,
                new DateTime(2031, 5, 8), new DateTime(2031, 5, 10), Ahora.AddDays(-10), null, null),
            [103] = new(103, 990203, "ABIERTA", "PRUEBA", null, "00000003A", true, 7202, "Torneo Abierto", 2031,
                new DateTime(2031, 6, 8), new DateTime(2031, 6, 10), Ahora.AddDays(5), null, null),
            // Sin firmar y el torneo empieza mañana: ya no puede firmar (hasta 24 h antes de las 00:00 del día que empieza).
            [104] = new(104, 990204, "TARDE", "SINFIRMA", null, "00000004G", false, 7203, "Torneo de mañana", 2031,
                new DateTime(2031, 5, 2), new DateTime(2031, 5, 3), Ahora.AddDays(-10), null, null),
            // Firmado y con la inscripción cerrada, pero la FEP aún no ha hecho el sorteo.
            [105] = new(105, 990205, "SIN", "SORTEO", null, "00000005M", true, 7204, "Torneo sin sortear", 2031,
                new DateTime(2031, 5, 20), new DateTime(2031, 5, 22), Ahora.AddDays(-1), null, null, Sorteado: false),
        };

        public Dictionary<int, string> Claves { get; } = new() { [990201] = "ClaveR1", [990202] = "ClaveT2", [990203] = "ClaveA3", [990205] = "ClaveS5" };

        public Task<JugadorCertificadoFila?> JugadorAsync(int id, CancellationToken ct) => Task.FromResult(Jugadores.GetValueOrDefault(id));

        // Pareja 301: Rosa (cláusulas firmadas) y Tomás (sin firmar), en el mismo torneo que los equipos.
        public Task<IReadOnlyList<JugadorCertificadoFila>> ParejaAsync(int idInscripcion, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<JugadorCertificadoFila>>(idInscripcion != 301 ? [] :
                [Jugadores[101] with { Id = 301 }, Jugadores[102] with { Id = 301 }]);

        public Task<bool> ClaveCorrectaAsync(int licencia, string clave, CancellationToken ct, bool silla = false) =>
            Task.FromResult(Claves.TryGetValue(licencia, out var c) && c == clave);

        public Task FirmarEquipoAsync(int id, bool aceptaImagenes, string? tutor, string? dniTutor, DateTime ahora, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task FirmarParejaAsync(int idInscripcion, int num, bool aceptaImagenes, string? tutor, string? dniTutor, CancellationToken ct) => throw new NotSupportedException();

        public DateTimeOffset AhoraUtc => new DateTimeOffset(Ahora, TimeSpan.FromHours(2)).ToUniversalTime();
        public DateTimeOffset AhoraMadrid => new(Ahora, TimeSpan.FromHours(2));
        public DateOnly HoyMadrid => DateOnly.FromDateTime(Ahora);
    }

    private HttpClient Cliente(Falso falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<ICertificadosRepository>(falso);
        s.AddSingleton<IReloj>(falso);
    })).CreateClient();

    private static Task<HttpResponseMessage> Pedir(HttpClient cliente, int id, string? clave) =>
        cliente.PostAsJsonAsync(new Uri(Base + id, UriKind.Relative), new { clave });

    [Fact]
    public async Task Con_la_clave_de_su_licencia_da_los_datos_del_certificado_sin_cache()
    {
        var respuesta = await Pedir(Cliente(new Falso()), 101, " ClaveR1 ");
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.True(respuesta.Headers.CacheControl?.NoStore);
        Assert.Equal(("ROSA FIRMADA PRUEBA", "00000001R", 990201, "Cto. Equipos Prueba", 2031, "Club Ejemplo (Madrid)"),
            (json.GetProperty("jugador").GetString(), json.GetProperty("dni").GetString(), json.GetProperty("licencia").GetInt32(),
             json.GetProperty("torneo").GetString(), json.GetProperty("temporada").GetInt32(), json.GetProperty("lugar").GetString()));
        Assert.Equal(("2031-05-08", "2031-05-10"), (json.GetProperty("fechaInicio").GetString(), json.GetProperty("fechaFin").GetString()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("claver1")]   // distingue mayúsculas
    [InlineData("ClaveT2")]   // la de otro jugador
    public async Task Sin_la_clave_buena_no_da_nada(string? clave)
    {
        var respuesta = await Pedir(Cliente(new Falso()), 101, clave);
        var texto = await respuesta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.DoesNotContain("00000001R", texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_firmar_las_autorizaciones_o_con_la_inscripcion_abierta_no_esta_disponible()
    {
        var cliente = Cliente(new Falso());

        var sinFirmar = await Pedir(cliente, 102, "ClaveT2");
        Assert.Equal(HttpStatusCode.Conflict, sinFirmar.StatusCode);
        Assert.Equal("sin-firmar", (await sinFirmar.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("motivo").GetString());

        var abierta = await Pedir(cliente, 103, "ClaveA3");
        Assert.Equal(HttpStatusCode.Conflict, abierta.StatusCode);
        Assert.Equal("inscripcion-abierta", (await abierta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("motivo").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await Pedir(cliente, 999, "ClaveR1")).StatusCode);
    }

    private static Task<HttpResponseMessage> PedirPareja(HttpClient cliente, int id, int? licencia, string? clave) =>
        cliente.PostAsJsonAsync(new Uri("/api/v1/competicion/certificados/parejas/" + id, UriKind.Relative), new { licencia, clave });

    [Fact]
    public async Task En_parejas_cada_jugador_lo_pide_con_su_licencia_y_su_clave()
    {
        var cliente = Cliente(new Falso());

        var bien = await PedirPareja(cliente, 301, 990201, "ClaveR1");
        var json = await bien.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, bien.StatusCode);
        Assert.True(bien.Headers.CacheControl?.NoStore);
        Assert.Equal((301, "ROSA FIRMADA PRUEBA", 990201), (json.GetProperty("id").GetInt32(), json.GetProperty("jugador").GetString(), json.GetProperty("licencia").GetInt32()));

        // La clave de su compañero, una licencia que no es de la pareja o ninguna: nada.
        var malaClave = await PedirPareja(cliente, 301, 990201, "ClaveT2");
        Assert.Equal(HttpStatusCode.Forbidden, malaClave.StatusCode);
        var otra = await PedirPareja(cliente, 301, 990203, "ClaveA3");
        Assert.Equal(HttpStatusCode.Forbidden, otra.StatusCode);
        Assert.DoesNotContain("00000001R", await otra.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        // El mismo aviso: no dice si falla la licencia o la clave.
        Assert.Equal((await malaClave.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString(),
            (await otra.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await PedirPareja(cliente, 301, null, "ClaveR1")).StatusCode);

        // El compañero no ha firmado las cláusulas: a firmar.
        var sinFirmar = await PedirPareja(cliente, 301, 990202, "ClaveT2");
        Assert.Equal(HttpStatusCode.Conflict, sinFirmar.StatusCode);
        Assert.Equal("sin-firmar", (await sinFirmar.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("motivo").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await PedirPareja(cliente, 999, 990201, "ClaveR1")).StatusCode);
    }

    [Fact]
    public async Task Sin_firmar_y_fuera_del_plazo_de_firma_no_le_manda_a_firmar()
    {
        var respuesta = await Pedir(Cliente(new Falso()), 104, "x");
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Equal("plazo-firma-cerrado", json.GetProperty("motivo").GetString());
        Assert.Contains("24 horas antes del inicio", json.GetProperty("detail").GetString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("TYC 1 (cancelado)")]
    [InlineData("📢CANCELADO ❌ Torneo de prueba")]
    public async Task En_un_torneo_cancelado_no_hay_certificado_aunque_se_sorteara(string torneo)
    {
        var falso = new Falso();
        falso.Jugadores[101] = falso.Jugadores[101] with { Torneo = torneo };
        var cliente = Cliente(falso);
        var respuesta = await Pedir(cliente, 101, "ClaveR1");
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal((HttpStatusCode.Conflict, "cancelado"), (respuesta.StatusCode, json.GetProperty("motivo").GetString()));
        Assert.Contains("se ha cancelado", json.GetProperty("detail").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain("00000001R", json.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Hasta_que_la_FEP_hace_el_sorteo_no_esta_disponible()
    {
        var respuesta = await Pedir(Cliente(new Falso()), 105, "ClaveS5");
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Equal("sin-sorteo", json.GetProperty("motivo").GetString());
        Assert.Contains("sorteo del torneo", json.GetProperty("detail").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain("00000005M", json.GetRawText(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("2031-05-06T23:59:59", true)]    // el torneo empieza el 8: se firma hasta el 6 a las 23:59
    [InlineData("2031-05-07T00:00:00", false)]
    [InlineData("2031-05-07T12:00:00", false)]
    public void El_plazo_de_firma_acaba_24_horas_antes_del_dia_de_inicio(string ahora, bool abierta) =>
        Assert.Equal(abierta, CertificadoParticipacion.FirmaAbierta(new DateTime(2031, 5, 8),
            DateTime.Parse(ahora, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public async Task Tras_cinco_claves_equivocadas_la_licencia_se_bloquea_aunque_luego_acierte()
    {
        var cliente = Cliente(new Falso());
        for (var i = 0; i < IntentosClave.Maximo; i++)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Pedir(cliente, 101, $"mala{i}")).StatusCode);
        }

        var bloqueada = await Pedir(cliente, 101, "ClaveR1");
        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueada.StatusCode);
        Assert.DoesNotContain("00000001R", await bloqueada.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Por_GET_o_con_la_clave_en_la_direccion_no_responde()
    {
        var cliente = Cliente(new Falso());
        var get = await cliente.GetAsync(new Uri(Base + "101?clave=ClaveR1", UriKind.Relative));
        Assert.Equal(HttpStatusCode.MethodNotAllowed, get.StatusCode);
    }
}
