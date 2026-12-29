using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>
/// Firma de las autorizaciones de la inscripción (antes Camp_Equipos_Firmar_Acceso.asp y Camp_Parejas_AccesoClausulas.asp
/// + Aceptar_Clausulas.asp): con la clave personal de la licencia, aceptando la protección de datos, hasta 24 horas
/// antes del inicio y, en los equipos, con la inscripción cerrada.
/// </summary>
public sealed class AutorizacionesApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Base = "/api/v1/competicion/autorizaciones/";
    private static readonly DateTime Ahora = new(2031, 5, 1, 11, 0, 0);

    private sealed class Falso : ICertificadosRepository, IReloj
    {
        private static JugadorCertificadoFila J(int id, int licencia, string nombre, bool firmado, DateTime inicio, DateTime cierre,
            bool menores = false, int num = 0, bool silla = false) =>
            new(id, licencia, nombre, "PRUEBA", null, "00000001R", firmado, 7201, "Cto. Prueba", 2031, inicio, inicio.AddDays(2), cierre,
                null, null, Silla: silla, Equipo: num == 0 ? "Equipo Prueba" : null, Menores: menores, Num: num);

        public Dictionary<int, JugadorCertificadoFila> Jugadores { get; } = new()
        {
            [102] = J(102, 990202, "TOMAS", false, new DateTime(2031, 5, 8), Ahora.AddDays(-10)),
            [103] = J(103, 990203, "ABIERTA", false, new DateTime(2031, 6, 8), Ahora.AddDays(5)),
            [104] = J(104, 990204, "TARDE", false, new DateTime(2031, 5, 2), Ahora.AddDays(-10)),
            [106] = J(106, 990206, "MENOR", false, new DateTime(2031, 5, 8), Ahora.AddDays(-10), menores: true),
        };

        public Dictionary<int, string> Claves { get; } = new() { [990201] = "ClaveR1", [990202] = "ClaveT2", [990206] = "ClaveM6" };

        public List<string> Firmas { get; } = [];

        public Task<JugadorCertificadoFila?> JugadorAsync(int id, CancellationToken ct) => Task.FromResult(Jugadores.GetValueOrDefault(id));

        // Pareja 301 con la inscripción aún abierta (en parejas se puede firmar igual): Rosa (firmada) y Tomás (sin firmar).
        public Task<IReadOnlyList<JugadorCertificadoFila>> ParejaAsync(int idInscripcion, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<JugadorCertificadoFila>>(idInscripcion == 302 ? [J(302, 990206, "MENOR", false, new DateTime(2031, 5, 8), Ahora.AddDays(-10), menores: true, num: 1)]
                : idInscripcion != 301 ? [] :
            [
                J(301, 990201, "ROSA", Firmas.Contains("P1") || true, new DateTime(2031, 5, 8), Ahora.AddDays(3), num: 1),
                J(301, 990202, "TOMAS", Firmas.Exists(f => f.StartsWith("P2", StringComparison.Ordinal)), new DateTime(2031, 5, 8), Ahora.AddDays(3), num: 2),
            ]);

        public Task<bool> ClaveCorrectaAsync(int licencia, string clave, CancellationToken ct, bool silla = false) =>
            Task.FromResult(Claves.TryGetValue(licencia, out var c) && c == clave);

        public Task FirmarEquipoAsync(int id, bool aceptaImagenes, string? tutor, string? dniTutor, DateTime ahora, CancellationToken ct)
        {
            Firmas.Add($"E{id}:{(aceptaImagenes ? "S" : "N")}:{tutor}:{dniTutor}:{ahora:yyyy-MM-dd HH:mm}");
            Jugadores[id] = Jugadores[id] with { Aceptado = true };
            return Task.CompletedTask;
        }

        public Task FirmarParejaAsync(int idInscripcion, int num, bool aceptaImagenes, string? tutor, string? dniTutor, CancellationToken ct)
        {
            Firmas.Add($"P{num}:{(aceptaImagenes ? "S" : "N")}{(tutor is null ? "" : $":{tutor}:{dniTutor}")}");
            return Task.CompletedTask;
        }

        public DateTimeOffset AhoraUtc => new DateTimeOffset(Ahora, TimeSpan.FromHours(2)).ToUniversalTime();
        public DateTimeOffset AhoraMadrid => new(Ahora, TimeSpan.FromHours(2));
        public DateOnly HoyMadrid => DateOnly.FromDateTime(Ahora);
    }

    private HttpClient Cliente(Falso falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<ICertificadosRepository>(falso);
        s.AddSingleton<IReloj>(falso);
    })).CreateClient();

    private static Task<HttpResponseMessage> Firmar(HttpClient cliente, string ruta, object firma) =>
        cliente.PostAsJsonAsync(new Uri(Base + ruta, UriKind.Relative), firma);

    private static async Task<string?> Motivo(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<JsonElement>()).TryGetProperty("motivo", out var m) ? m.GetString() : null;

    [Fact]
    public async Task Dice_si_el_torneo_es_de_silla_para_pedir_esa_licencia()
    {
        var falso = new Falso();
        falso.Jugadores[102] = falso.Jugadores[102] with { Silla = true };
        var cliente = Cliente(falso);

        Assert.True((await cliente.GetFromJsonAsync<System.Text.Json.JsonElement>(new Uri(Base + "equipos/102", UriKind.Relative))).GetProperty("silla").GetBoolean());
        Assert.False((await cliente.GetFromJsonAsync<System.Text.Json.JsonElement>(new Uri(Base + "equipos/104", UriKind.Relative))).GetProperty("silla").GetBoolean());
    }

    [Fact]
    public async Task Un_jugador_de_un_equipo_firma_con_su_clave_y_queda_la_fecha_y_su_respuesta_a_las_imagenes()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        var info = await (await cliente.GetAsync(new Uri(Base + "equipos/102", UriKind.Relative))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(("equipos", "Equipo Prueba", "abierta", false), (info.GetProperty("tipo").GetString(), info.GetProperty("equipo").GetString(),
            info.GetProperty("estado").GetString(), info.GetProperty("jugadores")[0].GetProperty("firmado").GetBoolean()));
        Assert.DoesNotContain("00000001R", info.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("990202", info.GetRawText(), StringComparison.Ordinal);

        var r = await Firmar(cliente, "equipos/102", new { clave = "ClaveT2", aceptaLopd = true, aceptaImagenes = false });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.True((await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jugadores")[0].GetProperty("firmado").GetBoolean());
        Assert.Equal("E102:N:::2031-05-01 11:00", Assert.Single(falso.Firmas));
    }

    [Fact]
    public async Task Sin_aceptar_la_proteccion_de_datos_responder_a_las_imagenes_o_con_otra_clave_no_firma()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        Assert.Equal(HttpStatusCode.BadRequest, (await Firmar(cliente, "equipos/102", new { clave = "ClaveT2", aceptaLopd = false, aceptaImagenes = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Firmar(cliente, "equipos/102", new { clave = "ClaveT2", aceptaLopd = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Firmar(cliente, "equipos/102", new { clave = "ClaveR1", aceptaLopd = true, aceptaImagenes = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Firmar(cliente, "equipos/999", new { clave = "ClaveT2", aceptaLopd = true, aceptaImagenes = true })).StatusCode);
        Assert.Empty(falso.Firmas);
    }

    [Fact]
    public async Task En_equipos_se_firma_con_la_inscripcion_cerrada_y_hasta_24_horas_antes_del_inicio()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        var firma = new { clave = "x", aceptaLopd = true, aceptaImagenes = true };

        var abierta = await Firmar(cliente, "equipos/103", firma);
        Assert.Equal((HttpStatusCode.Conflict, "inscripcion-abierta"), (abierta.StatusCode, await Motivo(abierta)));
        var tarde = await Firmar(cliente, "equipos/104", firma);
        Assert.Equal((HttpStatusCode.Conflict, "plazo-cerrado"), (tarde.StatusCode, await Motivo(tarde)));
        Assert.Empty(falso.Firmas);
    }

    [Fact]
    public async Task En_un_torneo_de_menores_firma_el_tutor_con_su_nombre_y_su_dni()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        Assert.True((await (await cliente.GetAsync(new Uri(Base + "equipos/106", UriKind.Relative))).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("menores").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await Firmar(cliente, "equipos/106", new { clave = "ClaveM6", aceptaLopd = true, aceptaImagenes = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Firmar(cliente, "equipos/106",
            new { clave = "ClaveM6", aceptaLopd = true, aceptaImagenes = true, tutor = "Ana Tutora", dniTutor = "123" })).StatusCode);

        var bien = await Firmar(cliente, "equipos/106",
            new { clave = "ClaveM6", aceptaLopd = true, aceptaImagenes = true, tutor = "  Ana   Tutora Prueba ", dniTutor = "00000009 x" });
        Assert.Equal(HttpStatusCode.OK, bien.StatusCode);
        Assert.StartsWith("E106:S:Ana Tutora Prueba:00000009X:", Assert.Single(falso.Firmas), StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_parejas_cada_jugador_firma_con_su_licencia_y_su_clave()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        var info = await (await cliente.GetAsync(new Uri(Base + "parejas/301", UriKind.Relative))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(("parejas", "abierta", 2), (info.GetProperty("tipo").GetString(), info.GetProperty("estado").GetString(), info.GetProperty("jugadores").GetArrayLength()));

        // La clave del compañero, o una licencia que no es de la pareja: nada.
        var malaClave = await Firmar(cliente, "parejas/301", new { licencia = 990202, clave = "ClaveR1", aceptaLopd = true, aceptaImagenes = true });
        var malaLicencia = await Firmar(cliente, "parejas/301", new { licencia = 990206, clave = "ClaveM6", aceptaLopd = true, aceptaImagenes = true });
        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden), (malaClave.StatusCode, malaLicencia.StatusCode));
        // El mismo aviso: no dice si falla la licencia o la clave.
        var aviso = (await malaClave.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString();
        Assert.StartsWith("La licencia o la clave no son correctas.", aviso, StringComparison.Ordinal);
        Assert.Equal(aviso, (await malaLicencia.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
        Assert.Empty(falso.Firmas);

        var bien = await Firmar(cliente, "parejas/301", new { licencia = 990202, clave = "ClaveT2", aceptaLopd = true, aceptaImagenes = true });
        Assert.Equal(HttpStatusCode.OK, bien.StatusCode);
        Assert.Equal("P2:S", Assert.Single(falso.Firmas));
        Assert.True((await bien.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jugadores")[1].GetProperty("firmado").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri(Base + "parejas/999", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task En_una_pareja_de_menores_tambien_firma_el_tutor()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        var sin = await Firmar(cliente, "parejas/302", new { licencia = 990206, clave = "ClaveM6", aceptaLopd = true, aceptaImagenes = true });
        Assert.Equal(HttpStatusCode.BadRequest, sin.StatusCode);
        Assert.Contains("tutor legal", (await sin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, (await Firmar(cliente, "parejas/302",
            new { licencia = 990206, clave = "ClaveM6", aceptaLopd = true, aceptaImagenes = true, tutor = "Ana Tutora", dniTutor = "123" })).StatusCode);
        Assert.Empty(falso.Firmas);

        var bien = await Firmar(cliente, "parejas/302",
            new { licencia = 990206, clave = "ClaveM6", aceptaLopd = true, aceptaImagenes = false, tutor = " Ana  Tutora ", dniTutor = "x0000009 t" });
        Assert.Equal(HttpStatusCode.OK, bien.StatusCode);
        Assert.Equal("P1:N:Ana Tutora:X0000009T", Assert.Single(falso.Firmas));
    }

    [Fact]
    public async Task Tras_cinco_claves_equivocadas_la_licencia_se_bloquea()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        for (var i = 0; i < IntentosClave.Maximo; i++)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Firmar(cliente, "equipos/102", new { clave = $"mala{i}", aceptaLopd = true, aceptaImagenes = true })).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Firmar(cliente, "equipos/102", new { clave = "ClaveT2", aceptaLopd = true, aceptaImagenes = true })).StatusCode);
        Assert.Empty(falso.Firmas);
    }
}
