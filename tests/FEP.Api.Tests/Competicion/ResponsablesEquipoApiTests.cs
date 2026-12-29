using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>
/// Firma de las autorizaciones y certificado del capitán/a (con el código del equipo), de los coach (con la clave de su
/// licencia de técnico) y de los jueces-árbitros (con la de juez-árbitro). Antes Camp_Equipos_Firmar_Capitan/Coach/
/// Arbitros_Acceso.asp y los PDF de gestion/, que daban el certificado con el DNI a cualquiera.
/// </summary>
public sealed class ResponsablesEquipoApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Base = "/api/v1/competicion/responsables/";
    private static readonly DateTime Ahora = new(2031, 6, 1, 11, 0, 0);

    private sealed class Falso : IResponsablesEquipoRepository, IReloj
    {
        private static ResponsableFila R(RolResponsable rol, int id, int hueco, int? licencia, string nombre, bool firmado,
            DateTime? cierre = null, DateTime? inicio = null, bool sorteado = true, string? codigo = null) =>
            new(rol, id, hueco, licencia, nombre, "00000007F", firmado, 7221, "Cto. Prueba", 2031, inicio ?? new DateTime(2031, 6, 12),
                new DateTime(2031, 6, 14), cierre ?? Ahora.AddDays(-10), "Club Prueba", "Madrid", sorteado, "Equipo Prueba", codigo);

        public Dictionary<(RolResponsable, int, int), ResponsableFila> Filas { get; } = new()
        {
            [(RolResponsable.Capitan, 11, 0)] = R(RolResponsable.Capitan, 11, 0, 990201, "Rosa Capitana", false, codigo: "CodCap1"),
            [(RolResponsable.Capitan, 12, 0)] = R(RolResponsable.Capitan, 12, 0, null, "Abierta", false, cierre: Ahora.AddDays(3), codigo: "Cod12"),
            [(RolResponsable.Capitan, 13, 0)] = R(RolResponsable.Capitan, 13, 0, null, "Tarde", false, inicio: new DateTime(2031, 6, 2), codigo: "Cod13"),
            [(RolResponsable.Coach, 11, 1)] = R(RolResponsable.Coach, 11, 1, 990301, "Carmen Coach", false),
            [(RolResponsable.Coach, 11, 3)] = R(RolResponsable.Coach, 11, 3, 990302, "Luis Firmado", true, sorteado: false),
            [(RolResponsable.Arbitro, 5, 0)] = R(RolResponsable.Arbitro, 5, 0, 990311, "Ana Arbitro", true),
            // Coach de parejas: la inscripción sigue abierta y aun así puede firmar, como los jugadores/as de parejas.
            [(RolResponsable.CoachPareja, 2001, 1)] = R(RolResponsable.CoachPareja, 2001, 0, 990301, "Carmen Coach", false, cierre: Ahora.AddDays(3)),
            [(RolResponsable.CoachPareja, 2001, 2)] = R(RolResponsable.CoachPareja, 2001, 2, 990303, "Segundo Coach", false, cierre: Ahora.AddDays(3)),
            [(RolResponsable.CoachPareja, 2002, 1)] = R(RolResponsable.CoachPareja, 2002, 0, 990301, "Carmen Coach", false, inicio: new DateTime(2031, 6, 2)),
            [(RolResponsable.CoachPareja, 2003, 1)] = R(RolResponsable.CoachPareja, 2003, 1, 990301, "Carmen Coach", true),
            [(RolResponsable.CoachPareja, 2003, 2)] = R(RolResponsable.CoachPareja, 2003, 2, 990303, "Segundo Coach", true),
            [(RolResponsable.CoachPareja, 2004, 1)] = R(RolResponsable.CoachPareja, 2004, 1, 990301, "Carmen Coach", true, sorteado: false),
        };

        public List<string> Firmas { get; } = [];

        public Task<ResponsableFila?> CapitanAsync(int idEquipo, CancellationToken ct) => Buscar(RolResponsable.Capitan, idEquipo, 0);

        public Task<ResponsableFila?> CoachAsync(int idEquipo, int hueco, CancellationToken ct) => Buscar(RolResponsable.Coach, idEquipo, hueco);

        public Task<ResponsableFila?> ArbitroAsync(int idJuez, CancellationToken ct) => Buscar(RolResponsable.Arbitro, idJuez, 0);

        public Task<ResponsableFila?> CoachParejaAsync(int idInsc, int puesto, CancellationToken ct) => Buscar(RolResponsable.CoachPareja, idInsc, puesto);

        private Task<ResponsableFila?> Buscar(RolResponsable rol, int id, int hueco) => Task.FromResult(Filas.GetValueOrDefault((rol, id, hueco)));

        public Task<bool> ClaveCorrectaAsync(RolResponsable rol, int licencia, string clave, CancellationToken ct) =>
            Task.FromResult((rol, licencia, clave) is (RolResponsable.Coach, 990301, "ClaveC1") or (RolResponsable.Coach, 990302, "ClaveC2") or (RolResponsable.CoachPareja, 990301, "ClaveC1") or (RolResponsable.CoachPareja, 990303, "ClaveC3")
                or (RolResponsable.Arbitro, 990311, "ClaveA1"));

        public Task FirmarCapitanAsync(int idEquipo, bool aceptaImagenes, DateTime ahora, CancellationToken ct) =>
            Anotar($"capitan:{idEquipo}:{(aceptaImagenes ? "S" : "N")}:{ahora:yyyy-MM-dd HH:mm}");

        public Task FirmarCoachAsync(int idTorneo, int licencia, bool aceptaImagenes, DateTime ahora, CancellationToken ct) =>
            Anotar($"coach:{idTorneo}:{licencia}:{(aceptaImagenes ? "S" : "N")}");

        public Task FirmarCoachParejaAsync(int idTorneo, int licencia, bool aceptaImagenes, CancellationToken ct) =>
            Anotar($"coach-pareja:{idTorneo}:{licencia}:{(aceptaImagenes ? "S" : "N")}");

        public Task FirmarArbitroAsync(int idTorneo, int licencia, bool aceptaImagenes, DateTime ahora, CancellationToken ct) =>
            Anotar($"arbitro:{idTorneo}:{licencia}:{(aceptaImagenes ? "S" : "N")}");

        private Task Anotar(string firma)
        {
            Firmas.Add(firma);
            return Task.CompletedTask;
        }

        public DateTimeOffset AhoraUtc => new DateTimeOffset(Ahora, TimeSpan.FromHours(2)).ToUniversalTime();
        public DateTimeOffset AhoraMadrid => new(Ahora, TimeSpan.FromHours(2));
        public DateOnly HoyMadrid => DateOnly.FromDateTime(Ahora);
    }

    private HttpClient Cliente(Falso falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IResponsablesEquipoRepository>(falso);
        s.AddSingleton<IReloj>(falso);
    })).CreateClient();

    private static Task<HttpResponseMessage> Post(HttpClient cliente, string ruta, object cuerpo) =>
        cliente.PostAsJsonAsync(new Uri(Base + ruta, UriKind.Relative), cuerpo);

    private static async Task<JsonElement> Get(HttpClient cliente, string ruta) =>
        await (await cliente.GetAsync(new Uri(Base + ruta, UriKind.Relative))).Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<string?> Motivo(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<JsonElement>()).TryGetProperty("motivo", out var m) ? m.GetString() : null;

    [Fact]
    public async Task El_capitan_firma_con_el_codigo_del_equipo_y_sin_codigo_no_se_ven_datos_personales()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        var info = await Get(cliente, "capitan/11");
        Assert.Equal(("capitan", "Rosa Capitana", "Equipo Prueba", "abierta", false),
            (info.GetProperty("rol").GetString(), info.GetProperty("nombre").GetString(), info.GetProperty("equipo").GetString(),
             info.GetProperty("estado").GetString(), info.GetProperty("firmado").GetBoolean()));
        Assert.DoesNotContain("00000007F", info.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("CodCap1", info.GetRawText(), StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.Forbidden, (await Post(cliente, "capitan/11/firma", new { clave = "otro", aceptaLopd = true, aceptaImagenes = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(cliente, "capitan/11/firma", new { clave = "CodCap1", aceptaLopd = false, aceptaImagenes = true })).StatusCode);
        var r = await Post(cliente, "capitan/11/firma", new { clave = " CodCap1 ", aceptaLopd = true, aceptaImagenes = false });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.True((await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("firmado").GetBoolean());
        Assert.Equal("capitan:11:N:2031-06-01 11:00", Assert.Single(falso.Firmas));
    }

    [Fact]
    public async Task Se_firma_con_la_inscripcion_cerrada_y_hasta_24_horas_antes_del_inicio()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        var abierta = await Post(cliente, "capitan/12/firma", new { clave = "Cod12", aceptaLopd = true, aceptaImagenes = true });
        Assert.Equal((HttpStatusCode.Conflict, "inscripcion-abierta"), (abierta.StatusCode, await Motivo(abierta)));
        var tarde = await Post(cliente, "capitan/13/firma", new { clave = "Cod13", aceptaLopd = true, aceptaImagenes = true });
        Assert.Equal((HttpStatusCode.Conflict, "plazo-cerrado"), (tarde.StatusCode, await Motivo(tarde)));
        Assert.Equal("plazo-cerrado", (await Get(cliente, "capitan/13")).GetProperty("estado").GetString());
        Assert.Empty(falso.Firmas);
    }

    [Fact]
    public async Task El_coach_firma_con_la_clave_de_su_licencia_de_tecnico_en_todo_el_torneo()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        Assert.Equal(1, (await Get(cliente, "coach/11/1")).GetProperty("hueco").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri(Base + "coach/11/2", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri(Base + "coach/11/6", UriKind.Relative))).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await Post(cliente, "coach/11/1/firma", new { clave = "ClaveC2", aceptaLopd = true, aceptaImagenes = true })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(cliente, "coach/11/1/firma", new { clave = "ClaveC1", aceptaLopd = true, aceptaImagenes = true })).StatusCode);
        Assert.Equal("coach:7221:990301:S", Assert.Single(falso.Firmas));
    }

    [Fact]
    public async Task El_coach_de_parejas_firma_con_su_clave_sin_esperar_al_cierre()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        var info = await Get(cliente, "coach-pareja/2001");
        Assert.Equal(("coach-pareja", "abierta", false), (info.GetProperty("rol").GetString(), info.GetProperty("estado").GetString(), info.GetProperty("firmado").GetBoolean()));
        Assert.Equal(JsonValueKind.Null, info.GetProperty("hueco").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri(Base + "coach-pareja/2999", UriKind.Relative))).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await Post(cliente, "coach-pareja/2001/firma", new { clave = "ClaveC2", aceptaLopd = true, aceptaImagenes = true })).StatusCode);
        var tarde = await Post(cliente, "coach-pareja/2002/firma", new { clave = "ClaveC1", aceptaLopd = true, aceptaImagenes = true });
        Assert.Equal((HttpStatusCode.Conflict, "plazo-cerrado"), (tarde.StatusCode, await Motivo(tarde)));
        Assert.Equal(HttpStatusCode.OK, (await Post(cliente, "coach-pareja/2001/firma", new { clave = "ClaveC1", aceptaLopd = true, aceptaImagenes = false })).StatusCode);
        Assert.Equal("coach-pareja:7221:990301:N", Assert.Single(falso.Firmas));
        // El certificado, cuando cierre la inscripción.
        var pronto = await Post(cliente, "coach-pareja/2001/certificado", new { clave = "ClaveC1" });
        Assert.Equal((HttpStatusCode.Conflict, "inscripcion-abierta"), (pronto.StatusCode, await Motivo(pronto)));
    }

    [Fact]
    public async Task El_coach_de_parejas_tiene_certificado_firmado_y_sorteado_y_con_su_clave()
    {
        var cliente = Cliente(new Falso());

        Assert.Equal(HttpStatusCode.Forbidden, (await Post(cliente, "coach-pareja/2003/certificado", new { clave = "ClaveC3" })).StatusCode);
        var bien = await Post(cliente, "coach-pareja/2003/certificado", new { clave = "ClaveC1" });
        var json = await bien.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, bien.StatusCode);
        Assert.Equal(("coach-pareja", "Carmen Coach", "00000007F", 990301), (json.GetProperty("rol").GetString(), json.GetProperty("nombre").GetString(),
            json.GetProperty("dni").GetString(), json.GetProperty("licencia").GetInt32()));

        // El segundo coach, el suyo; con la inscripción cerrada y sin firmar o sin sorteo, no.
        var segundo = await Post(cliente, "coach-pareja/2003/2/certificado", new { clave = "ClaveC3" });
        Assert.Equal("Segundo Coach", (await segundo.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("nombre").GetString());
        var tarde = await Post(cliente, "coach-pareja/2002/certificado", new { clave = "ClaveC1" });
        Assert.Equal((HttpStatusCode.Conflict, "plazo-firma-cerrado"), (tarde.StatusCode, await Motivo(tarde)));
        var sinSorteo = await Post(cliente, "coach-pareja/2004/certificado", new { clave = "ClaveC1" });
        Assert.Equal((HttpStatusCode.Conflict, "sin-sorteo"), (sinSorteo.StatusCode, await Motivo(sinSorteo)));
        Assert.Equal(HttpStatusCode.NotFound, (await Post(cliente, "coach-pareja/2999/certificado", new { clave = "ClaveC1" })).StatusCode);
    }

    [Fact]
    public async Task El_segundo_coach_de_una_pareja_firma_con_su_puesto_y_su_clave()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        Assert.Equal("Segundo Coach", (await Get(cliente, "coach-pareja/2001/2")).GetProperty("nombre").GetString());
        Assert.Equal("Carmen Coach", (await Get(cliente, "coach-pareja/2001/1")).GetProperty("nombre").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri(Base + "coach-pareja/2002/2", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri(Base + "coach-pareja/2001/3", UriKind.Relative))).StatusCode);

        // La clave del primero no vale para el segundo.
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(cliente, "coach-pareja/2001/2/firma", new { clave = "ClaveC1", aceptaLopd = true, aceptaImagenes = true })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(cliente, "coach-pareja/2001/2/firma", new { clave = "ClaveC3", aceptaLopd = true, aceptaImagenes = true })).StatusCode);
        Assert.Equal("coach-pareja:7221:990303:S", Assert.Single(falso.Firmas));
    }

    [Fact]
    public async Task El_arbitro_firma_con_la_clave_de_su_licencia_de_juez_arbitro()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        Assert.Equal(HttpStatusCode.Forbidden, (await Post(cliente, "arbitros/5/firma", new { clave = "ClaveC1", aceptaLopd = true, aceptaImagenes = true })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(cliente, "arbitros/5/firma", new { clave = "ClaveA1", aceptaLopd = true, aceptaImagenes = false })).StatusCode);
        Assert.Equal("arbitro:7221:990311:N", Assert.Single(falso.Firmas));
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri(Base + "arbitros/6", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task En_un_torneo_cancelado_no_hay_certificado()
    {
        var falso = new Falso();
        var clave = (RolResponsable.Arbitro, 5, 0);
        falso.Filas[clave] = falso.Filas[clave] with { Torneo = "Cto. Prueba (cancelado)" };
        var r = await Post(Cliente(falso), "arbitros/5/certificado", new { clave = "ClaveA1" });
        Assert.Equal((HttpStatusCode.Conflict, "cancelado"), (r.StatusCode, await Motivo(r)));
    }

    [Fact]
    public async Task El_certificado_sale_firmado_tras_el_sorteo_y_con_la_clave_y_lleva_dni_y_licencia()
    {
        var cliente = Cliente(new Falso());

        var sinFirmar = await Post(cliente, "coach/11/1/certificado", new { clave = "ClaveC1" });
        Assert.Equal((HttpStatusCode.Conflict, "sin-firmar"), (sinFirmar.StatusCode, await Motivo(sinFirmar)));
        var sinSorteo = await Post(cliente, "coach/11/3/certificado", new { clave = "ClaveC2" });
        Assert.Equal((HttpStatusCode.Conflict, "sin-sorteo"), (sinSorteo.StatusCode, await Motivo(sinSorteo)));
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(cliente, "arbitros/5/certificado", new { clave = "mal" })).StatusCode);

        var r = await Post(cliente, "arbitros/5/certificado", new { clave = "ClaveA1" });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var c = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(("arbitro", "Ana Arbitro", "00000007F", 990311, "Club Prueba (Madrid)"),
            (c.GetProperty("rol").GetString(), c.GetProperty("nombre").GetString(), c.GetProperty("dni").GetString(),
             c.GetProperty("licencia").GetInt32(), c.GetProperty("lugar").GetString()));
    }

    [Fact]
    public async Task Demasiados_codigos_equivocados_bloquean_el_equipo()
    {
        var cliente = Cliente(new Falso());
        for (var i = 0; i < IntentosClave.Maximo; i++)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(cliente, "capitan/11/firma", new { clave = "mal" + i, aceptaLopd = true, aceptaImagenes = true })).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests,
            (await Post(cliente, "capitan/11/firma", new { clave = "CodCap1", aceptaLopd = true, aceptaImagenes = true })).StatusCode);
    }
}
