using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.MiClub;
using FEP.Application.MiPortal;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.MiClub;

/// <summary>
/// Mi Club: código del club y clave, token solo para /api/v1/me/club (nunca abre Mi Portal, ni Mi Portal abre Mi Club), el
/// club sale del token, cambios de datos con historial y clave, y torneos con equipos, capitán, jugadores y clave.
/// </summary>
public sealed class MiClubApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string ClaveFirma = "clave-de-pruebas-de-mi-club-0123456789ab";

    private sealed class Falsas : IMiClubRepository
    {
        public List<string> Guardado { get; } = [];
        public Dictionary<string, object?> Columnas { get; } = [];
        public string Clave { get; set; } = "1328_472";
        public List<IReadOnlyList<string>> CodigosPedidos { get; } = [];

        public Task<ClubSesion?> AccesoAsync(IReadOnlyList<string> codigos, IReadOnlyList<string> claves, CancellationToken ct)
        {
            CodigosPedidos.Add(codigos);
            return Task.FromResult(codigos.Contains("0129026") && claves.Contains(Clave) ? new ClubSesion("0129026", "CLUB PADEL EJEMPLO") : null);
        }

        /// <summary>La BD tiene las columnas del responsable (docs/sql/responsable-club.sql).</summary>
        public bool ConResponsable { get; set; } = true;

        public Task<ClubFila?> ClubAsync(string idClub, int anio, CancellationToken ct) => Task.FromResult(idClub == "0129026"
            ? new ClubFila("0129026", "CLUB PADEL EJEMPLO", "MADRID", "MADRID", "N", "S", "S", "Calle 1", "MADRID", "28001", "910000000", null, null,
                "INFO@EJEMPLO.ES", "www.ejemplo.es", "Ana", "Luis", "G00000000", "123", 2, 0, 1, 0, 0, "S", "N", "S", "S", "S", "40.4", "-3.7",
                ConResponsable ? new ResponsableFila("Ana", "Pérez López", "12345678z", "600000000", "ANA@EJEMPLO.ES") : null)
            : null);

        public DateTime? Desde { get; private set; }

        public Task<IReadOnlyList<PruebaAbiertaFila>> PruebasAbiertasAsync(string idClub, int anio, DateTime desde, CancellationToken ct)
        {
            Desde = desde;
            var hoy = DateTime.UtcNow.Date;
            return Task.FromResult<IReadOnlyList<PruebaAbiertaFila>>(
            [
                // Preinscripción abierta (S) e inscripción también.
                new(8001, "Liga Clubes 2027", "Club Sede", "MADRID", hoy.AddDays(40), hoy.AddDays(42), "S", hoy.AddDays(5), hoy.AddDays(20), true),
                // Sin preinscripción aparte: el plazo es el de inscripción.
                new(8002, "Cto. Equipos Menores", null, null, hoy.AddDays(30), hoy.AddDays(31), "N", null, hoy.AddDays(10), true),
                // Preinscripción ya cerrada, inscripción abierta: solo se crean equipos.
                new(8003, "Cto. Equipos Veteranos", null, null, hoy.AddDays(20), hoy.AddDays(21), "S", hoy.AddDays(-2), hoy.AddDays(3), true),
                // El club no puede participar.
                new(8004, "Torneo de otros clubes", null, null, hoy.AddDays(20), hoy.AddDays(21), "S", hoy.AddDays(5), hoy.AddDays(9), false),
                // Todo cerrado.
                new(8005, "Torneo cerrado", null, null, hoy.AddDays(2), hoy.AddDays(3), "S", hoy.AddDays(-9), hoy.AddDays(-1), true),
            ]);
        }

        public Task<IReadOnlyList<PreinscripcionClubFila>> PreinscripcionesAsync(string idClub, IReadOnlyList<int> idsPrueba, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PreinscripcionClubFila>>([.. new PreinscripcionClubFila[]
            {
                new(91, 8003, "CLUB-01022027-111", "01/02/2027 10:00:00", "0000", "P", 120m, 2, 1, 0, 1),
                new(92, 8001, "CLUB-01022027-222", null, null, "P", 60m, 1, 0, 0, 0),
                new(93, 8001, "CLUB-01022027-333", "", null, "T", 60m, 0, 1, 0, 0),
                new(94, 8004, "CLUB-01022027-444", "01/02/2027", null, null, 0m, 1, 0, 0, 0),
            }.Where(p => idsPrueba.Contains(p.IdPrueba))]);

        public Task<IReadOnlyList<EquipoClubFila>> EquiposAsync(string idClub, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EquipoClubFila>>(idClub != "0129026" ? [] :
            [
                new(501, 7001, "Cto. España Equipos Veteranos", "Club Sede", "MÁLAGA", new DateTime(2027, 3, 1), new DateTime(2027, 3, 3), new DateTime(2027, 2, 1),
                    "EJEMPLO A", 1, "+45", "M", "501-M-1234", "S", "Juan Capitán", 900001, "600000000", "JUAN@EJEMPLO.ES", "Ana", [700001, 700002]),
                new(502, 7001, "Cto. España Equipos Veteranos", "Club Sede", "MÁLAGA", new DateTime(2027, 3, 1), new DateTime(2027, 3, 3), new DateTime(2027, 2, 1),
                    "EJEMPLO B", 1, "+45", "F", "502-F-5678", null, null, null, null, null, null, []),
                new(400, 6001, "Liga 2025", null, null, new DateTime(2025, 5, 1), new DateTime(2025, 5, 3), null,
                    "EJEMPLO", null, null, "X", "400-X-1111", "S", "Eva", null, null, null, null, []),
            ]);

        public Task<IReadOnlyList<JugadorEquipoFila>> JugadoresAsync(IReadOnlyList<int> idsEquipo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<JugadorEquipoFila>>([new(501, 900001, "Juan Capitán Uno", "+45", "M"), new(501, 900002, "Pedro Dos", "+45", "M")]);

        public Task<IReadOnlyDictionary<int, string>> TecnicosAsync(IReadOnlyList<int> licencias, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<int, string>>(new Dictionary<int, string> { [700001] = "Marta Entrenadora" });

        public Task GuardarDatosAsync(string idClub, DatosClubNuevos datos, IReadOnlyList<CambioHistorial> cambios, DateTime ahora, CancellationToken ct)
        {
            foreach (var (k, v) in datos.Columnas)
            {
                Columnas[k] = v;
            }
            Guardado.AddRange(cambios.Select(c => $"{c.Campo}:{c.Anterior}>{c.Nuevo}"));
            return Task.CompletedTask;
        }

        public Task<bool> CambiarClaveAsync(string idClub, IReadOnlyList<string> actuales, string nueva, DateTime ahora, CancellationToken ct)
        {
            if (!actuales.Contains(Clave))
            {
                return Task.FromResult(false);
            }
            Clave = nueva;
            return Task.FromResult(true);
        }
    }

    private sealed class PortalVacio : IMiPortalRepository
    {
        public Task<FederadoSesion?> AccesoAsync(char? tipo, int licencia, IReadOnlyList<string> claves, CancellationToken ct) =>
            Task.FromResult<FederadoSesion?>(licencia == 900001 && claves.Contains("Secreta123") ? new FederadoSesion(129026, "Ana", 900001, 'J', 900001, null, null, null) : null);
        public Task<FichaPortalFila?> FichaAsync(int idFicha, CancellationToken ct) => Task.FromResult<FichaPortalFila?>(null);
        public Task<IReadOnlyList<LicenciaPortalFila>> LicenciasAsync(FichaPortalFila ficha, int anio, CancellationToken ct) => Task.FromResult<IReadOnlyList<LicenciaPortalFila>>([]);
        public Task<IReadOnlyList<SancionFila>> SancionesAsync(int idFicha, CancellationToken ct) => Task.FromResult<IReadOnlyList<SancionFila>>([]);
        public Task<(IReadOnlyList<InscripcionPortalFila> Inscripciones, IReadOnlyList<TorneoPortalFila> EnJuego, IReadOnlyList<TorneoPortalFila> Abiertos,
            IReadOnlyList<HistorialPortalFila> Historial)> CompeticionAsync(int licencia, int? anioNacimiento, string? genero, DateTime ahora, CancellationToken ct) =>
            Task.FromResult<(IReadOnlyList<InscripcionPortalFila>, IReadOnlyList<TorneoPortalFila>, IReadOnlyList<TorneoPortalFila>, IReadOnlyList<HistorialPortalFila>)>(([], [], [], []));
        public Task<ProvinciaFila?> ProvinciaAsync(int idProvincia, CancellationToken ct) => Task.FromResult<ProvinciaFila?>(null);
        public Task<string?> ClubActivoAsync(string idClub, CancellationToken ct) => Task.FromResult<string?>(null);
        public Task GuardarContactoAsync(int idFicha, ContactoNuevo? contacto, bool recibir, IReadOnlyList<CambioHistorial> cambios, DateTime ahora, CancellationToken ct) => Task.CompletedTask;
        public Task<bool> CambiarClaveAsync(int idFicha, IReadOnlyList<string> actuales, string nueva, DateTime ahora, CancellationToken ct) => Task.FromResult(false);
        public Task<bool> CambiarClubNacionalAsync(int idFicha, int anio, string idClub, CambioHistorial cambio, DateTime ahora, CancellationToken ct) => Task.FromResult(false);
    }

    private sealed class Reloj : FEP.Application.Comun.IReloj
    {
        public DateTimeOffset AhoraUtc => DateTimeOffset.UtcNow;
        public DateTimeOffset AhoraMadrid => DateTimeOffset.UtcNow;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(DateTime.UtcNow);
    }

    private WebApplicationFactory<Program> Fabrica(Falsas falsas, string? clave = ClaveFirma) => fabrica.WithWebHostBuilder(b =>
    {
        if (clave is not null)
        {
            b.UseSetting("SesionPortal:Clave", clave);
        }
        b.ConfigureTestServices(s =>
        {
            s.AddSingleton<IMiClubRepository>(falsas);
            s.AddSingleton<IMiPortalRepository>(new PortalVacio());
            s.AddSingleton(new IntentosSesionClub(new Reloj()));
            s.AddSingleton(new IntentosSesion(new Reloj()));
        });
    });

    private static async Task<string> TokenAsync(HttpClient http, string club = "129026", string clave = "1328_472")
    {
        var r = await http.PostAsJsonAsync(new Uri("/api/v1/sesion-club", UriKind.Relative), new { club, clave });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
    }

    private static HttpClient ConToken(HttpClient http, string token)
    {
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http;
    }

    private static object Datos(string? nombre = "Club Padel Ejemplo", string? email = "info@ejemplo.es", string? cp = "28002", string? telefono = "910000000",
        string? latitud = "40.4", int? pistas = 3) => new
    {
        nombre, direccion = "Calle 1", localidad = "MADRID", codigoPostal = cp, telefono, telefono2 = (string?)null, fax = (string?)null, email,
        web = "www.ejemplo.es", contacto = "Ana", presidente = "Luis", cif = "G00000000", numRegistro = "123",
        pistasCubiertasCristal = pistas, pistasCubiertasMuro = 0, pistasDescubiertasCristal = 1, pistasDescubiertasMuro = 0, pistasIndividuales = 0,
        reservaWeb = true, reservaSms = false, reservaTelefono = true, clases = true, organizaPartidos = true, latitud, longitud = "-3.7",
    };

    [Fact]
    public async Task Sin_clave_de_firma_responde_503_y_me_club_sigue_cerrado()
    {
        var http = Fabrica(new Falsas(), clave: null).CreateClient();

        var r = await http.PostAsJsonAsync(new Uri("/api/v1/sesion-club", UriKind.Relative), new { club = "129026", clave = "1328_472" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(new Uri("/api/v1/me/club", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task El_codigo_vale_sin_los_ceros_y_el_token_abre_la_ficha_del_club()
    {
        var falsas = new Falsas();
        var http = Fabrica(falsas).CreateClient();
        var token = await TokenAsync(http);

        var c = await ConToken(http, token).GetFromJsonAsync<JsonElement>(new Uri("/api/v1/me/club", UriKind.Relative));

        Assert.Contains("0129026", falsas.CodigosPedidos.Single());
        Assert.Equal("0129026", c.GetProperty("idClub").GetString());
        Assert.Equal("CLUB PADEL EJEMPLO", c.GetProperty("nombre").GetString());
        Assert.True(c.GetProperty("renovadoEsteAnio").GetBoolean());
        Assert.Equal("info@ejemplo.es", c.GetProperty("datos").GetProperty("email").GetString());
        Assert.Equal(2, c.GetProperty("datos").GetProperty("pistasCubiertasCristal").GetInt32());
        Assert.True(c.GetProperty("datos").GetProperty("reservaWeb").GetBoolean());
    }

    [Fact]
    public async Task Una_clave_mal_responde_401_y_tras_cinco_fallos_el_club_queda_bloqueado()
    {
        var http = Fabrica(new Falsas()).CreateClient();
        for (var i = 0; i < 5; i++)
        {
            var mal = await http.PostAsJsonAsync(new Uri("/api/v1/sesion-club", UriKind.Relative), new { club = "129026", clave = "otra" });
            Assert.Equal(HttpStatusCode.Unauthorized, mal.StatusCode);
        }

        var bloqueado = await http.PostAsJsonAsync(new Uri("/api/v1/sesion-club", UriKind.Relative), new { club = "129026", clave = "1328_472" });

        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueado.StatusCode);
    }

    [Theory]
    [InlineData("", "1328_472")]
    [InlineData("12A", "1328_472")]
    [InlineData("123456789", "1328_472")]
    [InlineData("129026", "")]
    public async Task Datos_mal_formados_responden_400(string club, string clave)
    {
        var r = await Fabrica(new Falsas()).CreateClient().PostAsJsonAsync(new Uri("/api/v1/sesion-club", UriKind.Relative), new { club, clave });

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task El_token_del_club_no_abre_mi_portal_ni_el_de_mi_portal_abre_mi_club()
    {
        var http = Fabrica(new Falsas()).CreateClient();
        var deClub = await TokenAsync(http);
        var r = await http.PostAsJsonAsync(new Uri("/api/v1/sesion", UriKind.Relative), new { licencia = 900001, clave = "Secreta123" });
        var dePersona = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

        var club = Fabrica(new Falsas()).CreateClient();
        var persona = Fabrica(new Falsas()).CreateClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await ConToken(club, deClub).GetAsync(new Uri("/api/v1/me/perfil", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await club.GetAsync(new Uri("/api/v1/me/competicion", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ConToken(persona, dePersona).GetAsync(new Uri("/api/v1/me/club", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await persona.GetAsync(new Uri("/api/v1/me/club/torneos", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Los_torneos_traen_sus_equipos_con_capitan_entrenadores_jugadores_y_clave()
    {
        var http = Fabrica(new Falsas()).CreateClient();
        ConToken(http, await TokenAsync(http));

        var torneos = (await http.GetFromJsonAsync<JsonElement>(new Uri("/api/v1/me/club/torneos", UriKind.Relative))).EnumerateArray().ToList();

        Assert.Equal([7001, 6001], torneos.Select(t => t.GetProperty("idPrueba").GetInt32()));
        var equipos = torneos[0].GetProperty("equipos").EnumerateArray().ToList();
        Assert.Equal(["F", "M"], equipos.Select(e => e.GetProperty("genero").GetString()));
        var a = equipos[1];
        Assert.Equal("501-M-1234", a.GetProperty("clave").GetString());
        Assert.Equal("juan@ejemplo.es", a.GetProperty("capitan").GetProperty("email").GetString());
        Assert.Equal(900001, a.GetProperty("capitan").GetProperty("licencia").GetInt32());
        Assert.Equal(["Marta Entrenadora", null], a.GetProperty("entrenadores").EnumerateArray().Select(e => e.GetProperty("nombre").GetString()));
        Assert.Equal(2, a.GetProperty("jugadores").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, equipos[0].GetProperty("capitan").ValueKind);
    }

    [Fact]
    public async Task Cambiar_datos_guarda_solo_lo_que_cambia_y_lo_apunta_en_el_historial()
    {
        var falsas = new Falsas();
        var http = Fabrica(falsas).CreateClient();
        ConToken(http, await TokenAsync(http));

        var r = await http.PutAsJsonAsync(new Uri("/api/v1/me/club/datos", UriKind.Relative), Datos());

        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        Assert.Equal(["Nombre Club:CLUB PADEL EJEMPLO>Club Padel Ejemplo", "Código Postal:28001>28002", "Pistas Cubiertas Cristal:2>3"], falsas.Guardado);
        Assert.Equal(["CP", "Club", "PistasCubCristal"], falsas.Columnas.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(3, falsas.Columnas["PistasCubCristal"]);
    }

    [Theory]
    [InlineData("nombre", null, "info@ejemplo.es", "28002", "910000000", "40.4", 3)]
    [InlineData("email", "Club", "no-es-email", "28002", "910000000", "40.4", 3)]
    [InlineData("codigoPostal", "Club Uno", "info@ejemplo.es", "280", "910000000", "40.4", 3)]
    [InlineData("telefono", "Club Uno", "info@ejemplo.es", "28002", "", "40.4", 3)]
    [InlineData("latitud", "Club Uno", "info@ejemplo.es", "28002", "910000000", "200", 3)]
    [InlineData("pistasCubiertasCristal", "Club Uno", "info@ejemplo.es", "28002", "910000000", "40.4", -1)]
    public async Task Los_datos_no_validos_responden_400_con_el_campo(string campo, string? nombre, string email, string cp, string telefono, string latitud, int pistas)
    {
        var falsas = new Falsas();
        var http = Fabrica(falsas).CreateClient();
        ConToken(http, await TokenAsync(http));

        var r = await http.PutAsJsonAsync(new Uri("/api/v1/me/club/datos", UriKind.Relative), Datos(nombre, email, cp, telefono, latitud, pistas));
        var p = await r.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True(p.GetProperty("errors").TryGetProperty(campo, out _));
        Assert.Empty(falsas.Guardado);
    }

    [Fact]
    public async Task La_clave_se_cambia_con_la_actual_y_la_nueva_ya_vale_para_entrar()
    {
        var falsas = new Falsas();
        var http = Fabrica(falsas).CreateClient();
        ConToken(http, await TokenAsync(http));

        var mal = await http.PutAsJsonAsync(new Uri("/api/v1/me/club/clave", UriKind.Relative), new { actual = "otra", nueva = "Nueva1234" });
        var corta = await http.PutAsJsonAsync(new Uri("/api/v1/me/club/clave", UriKind.Relative), new { actual = "1328_472", nueva = "corta" });
        var bien = await http.PutAsJsonAsync(new Uri("/api/v1/me/club/clave", UriKind.Relative), new { actual = "1328_472", nueva = "Nueva1234" });

        Assert.Equal(HttpStatusCode.Forbidden, mal.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, corta.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, bien.StatusCode);
        Assert.Equal("Nueva1234", falsas.Clave);
        await TokenAsync(Fabrica(falsas).CreateClient(), clave: "Nueva1234");
    }

    [Fact]
    public async Task La_ficha_trae_el_responsable_y_si_la_bd_aun_no_lo_tiene_lo_dice()
    {
        var http = Fabrica(new Falsas()).CreateClient();
        var ficha = await (await ConToken(http, await TokenAsync(http)).GetAsync(new Uri("/api/v1/me/club", UriKind.Relative))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(ficha.GetProperty("responsableDisponible").GetBoolean());
        var r = ficha.GetProperty("responsable");
        Assert.Equal("Pérez López", r.GetProperty("apellidos").GetString());
        Assert.Equal("12345678Z", r.GetProperty("dni").GetString());
        Assert.Equal("ana@ejemplo.es", r.GetProperty("email").GetString());

        var sin = Fabrica(new Falsas { ConResponsable = false }).CreateClient();
        var fichaSin = await (await ConToken(sin, await TokenAsync(sin)).GetAsync(new Uri("/api/v1/me/club", UriKind.Relative))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(fichaSin.GetProperty("responsableDisponible").GetBoolean());
        Assert.Equal(JsonValueKind.Null, fichaSin.GetProperty("responsable").ValueKind);
    }

    [Fact]
    public async Task Cambiar_el_responsable_comprueba_el_dni_y_apunta_cada_cambio_en_el_historial()
    {
        var falsas = new Falsas();
        var http = Fabrica(falsas).CreateClient();
        ConToken(http, await TokenAsync(http));
        object Resp(string dni) => new { nombre = "Ana", apellidos = "Pérez  López", dni, telefono = "611 111 111", email = "Ana@Ejemplo.es" };

        var mal = await http.PutAsJsonAsync(new Uri("/api/v1/me/club/responsable", UriKind.Relative), Resp("12345678A"));
        var nie = await http.PutAsJsonAsync(new Uri("/api/v1/me/club/responsable", UriKind.Relative), Resp("x-1234567-l"));

        Assert.Equal(HttpStatusCode.BadRequest, mal.StatusCode);
        Assert.Contains("dni", await mal.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NoContent, nie.StatusCode);
        Assert.Equal("X1234567L", falsas.Columnas["RespDni"]);
        Assert.Equal("611 111 111", falsas.Columnas["RespTelefono"]);
        Assert.False(falsas.Columnas.ContainsKey("RespNombre"));   // no ha cambiado
        Assert.False(falsas.Columnas.ContainsKey("RespEmail"));    // igual, solo en minúsculas
        Assert.Contains("Responsable equipos: DNI:12345678Z>X1234567L", falsas.Guardado);
    }

    [Fact]
    public async Task Sin_las_columnas_en_la_bd_el_responsable_no_se_guarda()
    {
        var falsas = new Falsas { ConResponsable = false };
        var http = Fabrica(falsas).CreateClient();
        ConToken(http, await TokenAsync(http));

        var r = await http.PutAsJsonAsync(new Uri("/api/v1/me/club/responsable", UriKind.Relative),
            new { nombre = "Ana", apellidos = "Pérez", dni = "12345678Z", telefono = "611111111", email = "ana@ejemplo.es" });

        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Empty(falsas.Columnas);
    }

    [Fact]
    public async Task Las_pruebas_abiertas_traen_los_plazos_y_el_codigo_solo_de_las_preinscripciones_validadas()
    {
        var http = Fabrica(new Falsas()).CreateClient();
        ConToken(http, await TokenAsync(http));

        var pruebas = await (await http.GetAsync(new Uri("/api/v1/me/club/pruebas", UriKind.Relative))).Content.ReadFromJsonAsync<JsonElement>();

        var ids = pruebas.EnumerateArray().Select(p => p.GetProperty("idPrueba").GetInt32()).ToList();
        Assert.Equal([8003, 8002, 8001], ids);   // por fecha de inicio; ni la de otros clubes ni la cerrada
        var p8001 = pruebas.EnumerateArray().Single(p => p.GetProperty("idPrueba").GetInt32() == 8001);
        Assert.True(p8001.GetProperty("sePuedePreinscribir").GetBoolean());
        Assert.True(p8001.GetProperty("sePuedenCrearEquipos").GetBoolean());
        var pre8001 = p8001.GetProperty("preinscripciones").EnumerateArray().ToList();
        Assert.Equal(["pendiente-pago", "en-revision"], pre8001.Select(x => x.GetProperty("estado").GetString()));
        Assert.All(pre8001, x => Assert.Equal(JsonValueKind.Null, x.GetProperty("codigo").ValueKind));

        var p8002 = pruebas.EnumerateArray().Single(p => p.GetProperty("idPrueba").GetInt32() == 8002);
        Assert.True(p8002.GetProperty("sePuedePreinscribir").GetBoolean());   // sin preinscripción aparte: hasta el cierre de la inscripción

        var p8003 = pruebas.EnumerateArray().Single(p => p.GetProperty("idPrueba").GetInt32() == 8003);
        Assert.False(p8003.GetProperty("sePuedePreinscribir").GetBoolean());
        Assert.True(p8003.GetProperty("sePuedenCrearEquipos").GetBoolean());
        var validada = Assert.Single(p8003.GetProperty("preinscripciones").EnumerateArray());
        Assert.Equal("validada", validada.GetProperty("estado").GetString());
        Assert.Equal("CLUB-01022027-111", validada.GetProperty("codigo").GetString());
        Assert.Equal(2, validada.GetProperty("equiposMasculinos").GetInt32());
        Assert.Equal(1, validada.GetProperty("equiposCreados").GetInt32());
    }

    [Theory]
    [InlineData("12345678Z", true)]
    [InlineData("12345678A", false)]
    [InlineData("X1234567L", true)]
    [InlineData("Y1234567X", true)]
    [InlineData("Z1234567R", true)]
    [InlineData("1234567Z", false)]
    [InlineData("ABCDEFGHZ", false)]
    public void Dni_y_nie_con_su_letra(string documento, bool valido) =>
        Assert.Equal(valido, FEP.Application.MiClub.MiClub.DniONie(documento));
}
