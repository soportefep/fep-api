using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.MiPortal;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.MiPortal;

/// <summary>
/// Mi Portal: inicio de sesión con licencia y clave, token para /api/v1/me, la ficha sale del token, carné en PDF y
/// cambios con sus reglas (contacto solo si la federación no lo gestiona, clave nueva, club nacional).
/// </summary>
public sealed class MiPortalApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string ClaveFirma = "clave-de-pruebas-de-mi-portal-0123456789";
    private static readonly int Anio = DateTime.UtcNow.Year;

    private sealed class Falsas : IMiPortalRepository
    {
        public List<string> Guardado { get; } = [];
        public string Clave { get; set; } = "Secreta123";
        public bool Gestionada { get; set; }

        public Task<FederadoSesion?> AccesoAsync(char? tipo, int licencia, IReadOnlyList<string> claves, CancellationToken ct) =>
            Task.FromResult(licencia is 900001 or 700001 && claves.Contains(Clave) && tipo is null or 'J' or 'T'
                ? new FederadoSesion(41, "Ana", licencia, licencia == 700001 ? 'T' : 'J', 900001, null, 700001, null)
                : null);

        public Task<FichaPortalFila?> FichaAsync(int idFicha, CancellationToken ct) => Task.FromResult(idFicha == 41
            ? new FichaPortalFila(41, 900001, null, 700001, null, "ANA ", "EJEMPLO", "PRUEBA", "00000000T", new DateTime(1990, 5, 1), "F", "N",
                "CALLE 1", "MADRID", "28001", 28, "MADRID", "MADRID", null, "600000000", "ANA@EJEMPLO.ES", "S")
            : null);

        public Task<IReadOnlyList<LicenciaPortalFila>> LicenciasAsync(FichaPortalFila ficha, int anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<LicenciaPortalFila>>([
                new("J", anio, "S", 1, "Federación Madrileña", Gestionada ? "S" : "N", "ANUAL", "Club Uno", "--", null, null, null, null, null),
                new("T", anio - 1, "S", 1, "Federación Madrileña", "N", null, null, null, null, null, "MON", "N", null),
            ]);

        public Task<IReadOnlyList<SancionFila>> SancionesAsync(int idFicha, CancellationToken ct) => Task.FromResult<IReadOnlyList<SancionFila>>([]);

        public Task<(IReadOnlyList<InscripcionPortalFila> Inscripciones, IReadOnlyList<TorneoPortalFila> EnJuego, IReadOnlyList<TorneoPortalFila> Abiertos,
            IReadOnlyList<HistorialPortalFila> Historial)> CompeticionAsync(int licencia, int? anioNacimiento, string? genero, DateTime ahora, CancellationToken ct) =>
            Task.FromResult<(IReadOnlyList<InscripcionPortalFila>, IReadOnlyList<TorneoPortalFila>, IReadOnlyList<TorneoPortalFila>, IReadOnlyList<HistorialPortalFila>)>((
                [new(10, "Open ", "Club Dos", ahora.AddDays(20), ahora.AddDays(22), ahora.AddDays(10), "ABSOLUTO", "F", 900001, "Ana Ejemplo", "Eva Otra", "AB 12")],
                [],
                [new(11, "Cto. España", null, "MADRID", ahora.AddDays(40), ahora.AddDays(42), ahora.AddDays(30))],
                [new(0, "Cto. España 2025", new DateTime(2025, 6, 1), "ABSOLUTO", 1, 2)]));

        public Task<ProvinciaFila?> ProvinciaAsync(int idProvincia, CancellationToken ct) =>
            Task.FromResult(idProvincia == 8 ? new ProvinciaFila(8, "BARCELONA", 9, "CATALUÑA") : null);

        public Task<string?> ClubActivoAsync(string idClub, CancellationToken ct) => Task.FromResult(idClub == "0280001" ? "Club Nuevo" : null);

        public Task GuardarContactoAsync(int idFicha, ContactoNuevo? contacto, bool recibir, IReadOnlyList<CambioHistorial> cambios, DateTime ahora, CancellationToken ct)
        {
            Guardado.AddRange(cambios.Select(c => $"{c.Campo}:{c.Anterior}>{c.Nuevo}"));
            return Task.CompletedTask;
        }

        public Task<bool> CambiarClaveAsync(int idFicha, IReadOnlyList<string> actuales, string nueva, DateTime ahora, CancellationToken ct)
        {
            if (!actuales.Contains(Clave))
            {
                return Task.FromResult(false);
            }
            Clave = nueva;
            return Task.FromResult(true);
        }

        public Task<bool> CambiarClubNacionalAsync(int idFicha, int anio, string idClub, CambioHistorial cambio, DateTime ahora, CancellationToken ct)
        {
            Guardado.Add($"{cambio.Campo}:{cambio.Anterior}>{cambio.Nuevo}");
            return Task.FromResult(true);
        }
    }

    private sealed class Reloj : FEP.Application.Comun.IReloj
    {
        public DateTimeOffset AhoraUtc => DateTimeOffset.UtcNow;
        public DateTimeOffset AhoraMadrid => DateTimeOffset.UtcNow;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(DateTime.UtcNow);
    }

    private sealed class SinFotos : IFotosFicha
    {
        public Task<byte[]?> FotoAsync(int licencia, CancellationToken ct) => Task.FromResult<byte[]?>(null);
    }

    private WebApplicationFactory<Program> Fabrica(Falsas falsas, string? clave = ClaveFirma) => fabrica.WithWebHostBuilder(b =>
    {
        if (clave is not null)
        {
            b.UseSetting("SesionPortal:Clave", clave);
        }
        b.ConfigureTestServices(s =>
        {
            s.AddSingleton<IMiPortalRepository>(falsas);
            s.AddSingleton<IFotosFicha>(new SinFotos());
            s.AddSingleton(new IntentosSesion(new Reloj()));
        });
    });

    private static async Task<string> TokenAsync(HttpClient http, int licencia = 900001, string clave = "Secreta123")
    {
        var r = await http.PostAsJsonAsync(new Uri("/api/v1/sesion", UriKind.Relative), new { licencia, clave });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
    }

    private static HttpClient ConToken(HttpClient http, string token)
    {
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http;
    }

    [Fact]
    public async Task Sin_clave_de_firma_el_inicio_de_sesion_responde_503_y_me_sigue_cerrado()
    {
        var http = Fabrica(new Falsas(), clave: null).CreateClient();

        var r = await http.PostAsJsonAsync(new Uri("/api/v1/sesion", UriKind.Relative), new { licencia = 900001, clave = "Secreta123" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(new Uri("/api/v1/me/perfil", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Con_licencia_y_clave_correctas_da_un_token_que_abre_su_perfil()
    {
        var http = Fabrica(new Falsas()).CreateClient();
        var token = await TokenAsync(http);

        var p = await ConToken(http, token).GetFromJsonAsync<JsonElement>(new Uri("/api/v1/me/perfil", UriKind.Relative));

        Assert.Equal("ANA", p.GetProperty("nombre").GetString());
        Assert.Equal("ana@ejemplo.es", p.GetProperty("contacto").GetProperty("email").GetString());
        Assert.True(p.GetProperty("contactoEditable").GetBoolean());
        var licencias = p.GetProperty("licencias").EnumerateArray().ToList();
        Assert.Equal(["J", "T"], licencias.Select(l => l.GetProperty("tipo").GetString()));
        Assert.True(licencias[0].GetProperty("carnet").GetBoolean());
        Assert.True(licencias[0].GetProperty("puedeCambiarClubNacional").GetBoolean());
        Assert.Equal(JsonValueKind.Null, licencias[0].GetProperty("clubNacional").ValueKind);
        Assert.False(licencias[1].GetProperty("vigente").GetBoolean());
        Assert.Equal("Técnico (monitor)", licencias[1].GetProperty("tipoNombre").GetString());
    }

    [Fact]
    public async Task Una_clave_incorrecta_responde_401_y_tras_cinco_fallos_la_licencia_queda_bloqueada()
    {
        var http = Fabrica(new Falsas()).CreateClient();
        for (var i = 0; i < 5; i++)
        {
            var mal = await http.PostAsJsonAsync(new Uri("/api/v1/sesion", UriKind.Relative), new { licencia = 900001, clave = "otra" });
            Assert.Equal(HttpStatusCode.Unauthorized, mal.StatusCode);
        }

        var bloqueada = await http.PostAsJsonAsync(new Uri("/api/v1/sesion", UriKind.Relative), new { licencia = 900001, clave = "Secreta123" });

        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueada.StatusCode);
    }

    [Fact]
    public async Task Un_token_falso_o_firmado_con_otra_clave_no_abre_me()
    {
        var otra = Fabrica(new Falsas(), "otra-clave-distinta-de-pruebas-0123456789").CreateClient();
        var tokenAjeno = await TokenAsync(otra);
        var http = Fabrica(new Falsas()).CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await ConToken(http, tokenAjeno).GetAsync(new Uri("/api/v1/me/perfil", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ConToken(Fabrica(new Falsas()).CreateClient(), "x.y.z").GetAsync(new Uri("/api/v1/me/perfil", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task El_token_de_mi_portal_no_da_acceso_a_gestion()
    {
        var http = Fabrica(new Falsas()).CreateClient();
        var token = await TokenAsync(http);

        var r = await ConToken(http, token).GetAsync(new Uri("/api/v1/gestion/prueba-superficie", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task Tambien_entra_con_la_licencia_de_tecnico()
    {
        var http = Fabrica(new Falsas()).CreateClient();

        var r = await http.PostAsJsonAsync(new Uri("/api/v1/sesion", UriKind.Relative), new { licencia = 700001, clave = "Secreta123" });

        Assert.Equal("T", (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("tipo").GetString());
    }

    [Fact]
    public async Task El_carnet_de_una_licencia_vigente_es_un_pdf_y_el_de_una_no_vigente_404()
    {
        var http = Fabrica(new Falsas()).CreateClient();
        ConToken(http, await TokenAsync(http));

        var pdf = await http.GetAsync(new Uri("/api/v1/me/carnet/J", UriKind.Relative));
        var noVigente = await http.GetAsync(new Uri("/api/v1/me/carnet/T", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("%PDF-", System.Text.Encoding.Latin1.GetString(await pdf.Content.ReadAsByteArrayAsync())[..5], StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, noVigente.StatusCode);
    }

    [Fact]
    public async Task La_competicion_trae_la_pareja_y_el_codigo_sin_espacios_y_el_historial_con_cuadro_y_ronda()
    {
        var http = Fabrica(new Falsas()).CreateClient();
        ConToken(http, await TokenAsync(http));

        var c = await http.GetFromJsonAsync<JsonElement>(new Uri("/api/v1/me/competicion", UriKind.Relative));

        var i = c.GetProperty("inscripciones")[0];
        Assert.Equal("Eva Otra", i.GetProperty("pareja").GetString());
        Assert.Equal("AB12", i.GetProperty("codigo").GetString());
        Assert.Equal("Cto. España", c.GetProperty("abiertos")[0].GetProperty("torneo").GetString());
        var h = c.GetProperty("historial")[0];
        Assert.Equal("Primera", h.GetProperty("cuadro").GetString());
        Assert.Equal("Semifinales", h.GetProperty("resultado").GetString());
        Assert.True(h.GetProperty("nacional").GetBoolean());
    }

    [Fact]
    public async Task El_contacto_se_valida_y_se_apuntan_solo_los_cambios()
    {
        var falsas = new Falsas();
        var http = Fabrica(falsas).CreateClient();
        ConToken(http, await TokenAsync(http));
        var bueno = new { domicilio = "calle 2", localidad = "Barcelona", codigoPostal = "08001", idProvincia = 8, telefono = "", movil = "600 000 000", email = "ana@ejemplo.es", recibirComunicaciones = false };

        var bien = await http.PutAsJsonAsync(new Uri("/api/v1/me/contacto", UriKind.Relative), bueno);
        var cpMal = await http.PutAsJsonAsync(new Uri("/api/v1/me/contacto", UriKind.Relative), new { bueno.domicilio, bueno.localidad, codigoPostal = "123", bueno.idProvincia, bueno.movil, bueno.email, bueno.recibirComunicaciones });

        Assert.Equal(HttpStatusCode.NoContent, bien.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, cpMal.StatusCode);
        Assert.Contains("Domicilio:CALLE 1>CALLE 2", falsas.Guardado);
        Assert.Contains("Provincia:MADRID>BARCELONA", falsas.Guardado);
        Assert.Contains("Envio Mailing:SI>NO", falsas.Guardado);
        Assert.DoesNotContain(falsas.Guardado, g => g.StartsWith("Email", StringComparison.Ordinal) || g.StartsWith("Móvil", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Si_la_federacion_gestiona_la_ficha_solo_se_guardan_las_comunicaciones()
    {
        var falsas = new Falsas { Gestionada = true };
        var http = Fabrica(falsas).CreateClient();
        ConToken(http, await TokenAsync(http));

        var r = await http.PutAsJsonAsync(new Uri("/api/v1/me/contacto", UriKind.Relative), new { domicilio = "x", codigoPostal = "1", recibirComunicaciones = false });

        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        Assert.Equal(["Envio Mailing:SI>NO"], falsas.Guardado);
    }

    [Fact]
    public async Task La_clave_nueva_cumple_las_reglas_y_exige_la_actual()
    {
        var falsas = new Falsas();
        var http = Fabrica(falsas).CreateClient();
        ConToken(http, await TokenAsync(http));

        var corta = await http.PutAsJsonAsync(new Uri("/api/v1/me/clave", UriKind.Relative), new { actual = "Secreta123", nueva = "abc" });
        var malActual = await http.PutAsJsonAsync(new Uri("/api/v1/me/clave", UriKind.Relative), new { actual = "nope", nueva = "Nueva1234" });
        var bien = await http.PutAsJsonAsync(new Uri("/api/v1/me/clave", UriKind.Relative), new { actual = "Secreta123", nueva = "Nueva1234" });

        Assert.Equal(HttpStatusCode.BadRequest, corta.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, malActual.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, bien.StatusCode);
        Assert.Equal("Nueva1234", falsas.Clave);
    }

    [Fact]
    public async Task El_club_nacional_solo_admite_clubes_de_alta()
    {
        var falsas = new Falsas();
        var http = Fabrica(falsas).CreateClient();
        ConToken(http, await TokenAsync(http));

        var malo = await http.PutAsJsonAsync(new Uri("/api/v1/me/club-nacional", UriKind.Relative), new { idClub = "9999999" });
        var bueno = await http.PutAsJsonAsync(new Uri("/api/v1/me/club-nacional", UriKind.Relative), new { idClub = "0280001" });

        Assert.Equal(HttpStatusCode.BadRequest, malo.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, bueno.StatusCode);
        Assert.Equal(["Club Nacional:>Club Nuevo"], falsas.Guardado);
    }
}
