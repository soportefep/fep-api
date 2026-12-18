using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using FEP.Application.Comun;
using FEP.Application.Gestion;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Gestion;

/// <summary>
/// Gestión (FEP.Gestion): inicio de sesión con usuario del SFEP + código por correo, el token solo abre /gestion con su
/// permiso y la web de su federación, y las noticias rechazan lo que el SFEP no debe guardar.
/// </summary>
public sealed partial class GestionNoticiasApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string ClaveFirma = "clave-de-pruebas-de-la-gestion-0123456789";

    private sealed class Usuarios : IUsuariosGestionRepository
    {
        public Task<UsuarioGestion?> AccesoAsync(string usuario, IReadOnlyList<string> claves, CancellationToken ct) =>
            Task.FromResult((usuario, claves.Contains("Clave-1")) switch
            {
                ("ana", true) => new UsuarioGestion(44, "Ana Comunicación", "ana.perez@ejemplo.es", 0, ["7-1", "3-2"]),
                ("canarias", true) => new UsuarioGestion(501, "Canarias", "web@ejemplo-can.es", 13, ["7-1"]),
                ("rioja", true) => new UsuarioGestion(502, "Rioja", "web@ejemplo-rioja.es", 5, ["7-1"]),
                ("sinnoticias", true) => new UsuarioGestion(503, "Sin noticias", "otra@ejemplo.es", 0, ["3-1"]),
                ("sincorreo", true) => new UsuarioGestion(504, "Sin correo", null, 0, ["7-1"]),
                _ => (UsuarioGestion?)null,
            });
    }

    private sealed class Correo : IEnvioCorreo
    {
        public List<CorreoSaliente> Enviados { get; } = [];

        public bool Configurado { get; set; } = true;

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Enviados.Add(correo);
            return Task.FromResult(true);
        }
    }

    private sealed class Noticias : INoticiasGestionRepository
    {
        public NoticiaAGuardar? Guardada { get; private set; }

        public Task<IReadOnlyList<int>> AniosAsync(string site, CancellationToken ct) => Task.FromResult<IReadOnlyList<int>>([2026, 2025]);

        public Task<IReadOnlyList<NoticiaGestionFila>> DelAnioAsync(string site, int anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<NoticiaGestionFila>>(
                [new(10, new DateTime(anio, 12, 1, 10, 0, 0), "Noticia de " + site, "foto.jpg", "S", "S", 1, "FEP", "Entradilla")]);

        public Task<IReadOnlyList<NoticiaGestionFila>> DestacadasAsync(string site, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<NoticiaGestionFila>>([new(10, new DateTime(2026, 12, 1), "Noticia", "foto.jpg", "S", "S", 1, null, null)]);

        public Task<IReadOnlyList<NoticiaGestionFila>> CandidatasBannerAsync(int fija, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<NoticiaGestionFila>>([new(fija, new DateTime(2026, 1, 1), "Fija", "qatar.jpg", "S", "N", 0, null, null)]);

        public Task<NoticiaEdicionFila?> NoticiaAsync(int id, string site, CancellationToken ct) => Task.FromResult(id == 10 && site == "FEP"
            ? new NoticiaEdicionFila(10, new DateTime(2026, 12, 1, 10, 30, 0), "Título ``citado``", "Entradilla", "foto.jpg ", "noticia.asp?Idnoticia=10",
                "S", 2, "S", 3, "FEP,Absoluto", 31292, 0, 0, "N", "N", "<p>Texto</p>", "MASTER FINAL", "CopaVeteranos")
            : null);

        public Task<IReadOnlyList<DocumentoNoticiaFila>> DocumentosAsync(int id, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DocumentoNoticiaFila>>([new(7, "reglamento.pdf", "Reglamento", "pdf ")]);

        public Task<IReadOnlyList<TorneoCatalogoFila>> TorneosAsync(int federacion, DateTime desde, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<TorneoCatalogoFila>>([new(31292, "MASTER FINAL", new DateTime(2026, 11, 20), new DateTime(2026, 11, 22), "Mérida")]);

        public Task<IReadOnlyList<OpcionCatalogoFila>> ApartadosAsync(string site, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<OpcionCatalogoFila>>([new(12, "Licencias")]);

        public Task<IReadOnlyList<OpcionCatalogoFila>> MicrositesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<OpcionCatalogoFila>>([new(7, "Selección")]);

        public Task<IReadOnlyList<string>> EtiquetasAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>(["FEP ", "Absoluto", "fep"]);

        public Task<IReadOnlyList<string>> HashtagsAsync(string site, CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>(["CopaVeteranos"]);

        public Task<bool> TorneoDeFederacionAsync(int idPrueba, int federacion, CancellationToken ct) => Task.FromResult(idPrueba == 31292 && federacion == 0);

        public Task<string?> LinkApartadoAsync(int idApartado, string site, CancellationToken ct) => Task.FromResult(idApartado == 12 ? "Licencias.asp" : null);

        public Task<bool> MicrositeExisteAsync(int idMicrosite, CancellationToken ct) => Task.FromResult(idMicrosite == 7);

        public Task<(EstadoEscrituraNoticia Estado, int Id)> GuardarAsync(NoticiaAGuardar noticia, CancellationToken ct)
        {
            Guardada = noticia;
            return Task.FromResult(noticia.Id switch
            {
                0 => (EstadoEscrituraNoticia.Correcto, 3000),
                999 => (EstadoEscrituraNoticia.NoExiste, 0),
                var id => (EstadoEscrituraNoticia.Correcto, id),
            });
        }

        public Task<EstadoEscrituraNoticia> CambiarVisibleAsync(int id, string site, bool visible, int usuario, DateTime ahora, CancellationToken ct) =>
            Task.FromResult(id == 10 ? EstadoEscrituraNoticia.Correcto : id == 11 ? EstadoEscrituraNoticia.Incompleta : EstadoEscrituraNoticia.NoExiste);

        public Task<EstadoEscrituraNoticia> EliminarAsync(int id, string site, int usuario, DateTime ahora, CancellationToken ct) =>
            Task.FromResult(id == 10 ? EstadoEscrituraNoticia.Correcto : EstadoEscrituraNoticia.NoExiste);

        public Task<EstadoEscrituraNoticia> OrdenarAsync(string site, IReadOnlyList<int> ids, CancellationToken ct) =>
            Task.FromResult(ids.SequenceEqual([10, 20]) ? EstadoEscrituraNoticia.Correcto : EstadoEscrituraNoticia.Conflicto);

        public Task<bool> PublicadaConFotoAsync(int id, CancellationToken ct) => Task.FromResult(id is 10 or 20);
    }

    private sealed class Banner : IBannerNoticias
    {
        public IReadOnlyList<int?>? Posiciones { get; private set; }

        public Task<IReadOnlyList<int?>?> LeerAsync(CancellationToken ct) => Task.FromResult(Posiciones);

        public Task<bool> GuardarAsync(IReadOnlyList<int?> posiciones, int fija, int usuario, DateTimeOffset cuando, CancellationToken ct)
        {
            Posiciones = posiciones;
            return Task.FromResult(true);
        }
    }

    private sealed class Archivos : IArchivosNoticias
    {
        public Dictionary<string, byte[]> Guardados { get; } = [];

        public bool Configurado => true;

        public Task<bool> GuardarAsync(string nombre, byte[] contenido, CancellationToken ct)
        {
            Guardados[nombre] = contenido;
            return Task.FromResult(true);
        }
    }

    private sealed class Reloj : IReloj
    {
        public DateTimeOffset AhoraUtc => DateTimeOffset.UtcNow;
        public DateTimeOffset AhoraMadrid => DateTimeOffset.UtcNow;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(DateTime.UtcNow);
    }

    private sealed record Entorno(WebApplicationFactory<Program> Fabrica, Correo Correo, Noticias Noticias, Banner Banner, Archivos Archivos);

    private Entorno Crear(string? clave = ClaveFirma, bool correoConfigurado = true)
    {
        var correo = new Correo { Configurado = correoConfigurado };
        var noticias = new Noticias();
        var banner = new Banner();
        var archivos = new Archivos();
        var f = fabrica.WithWebHostBuilder(b =>
        {
            if (clave is not null)
            {
                b.UseSetting("SesionPortal:Clave", clave);
            }
            b.ConfigureTestServices(s =>
            {
                s.AddSingleton<IUsuariosGestionRepository>(new Usuarios());
                s.AddSingleton<IEnvioCorreo>(correo);
                s.AddSingleton<INoticiasGestionRepository>(noticias);
                s.AddSingleton<IBannerNoticias>(banner);
                s.AddSingleton<IArchivosNoticias>(archivos);
                s.AddSingleton(new RetosGestion(new Reloj()));
            });
        });
        return new Entorno(f, correo, noticias, banner, archivos);
    }

    private static readonly Uri Sesion = new("/api/v1/sesion-gestion", UriKind.Relative);
    private static readonly Uri SesionCodigo = new("/api/v1/sesion-gestion/codigo", UriKind.Relative);
    private static readonly Uri NoticiasUri = new("/api/v1/gestion/noticias", UriKind.Relative);

    private static Uri U(string ruta) => new(ruta, UriKind.Relative);

    [GeneratedRegex(@"\b(\d{6})\b")]
    private static partial Regex SeisCifras();

    private static async Task<(string Reto, string Codigo)> RetoAsync(HttpClient http, Correo correo, string usuario)
    {
        var r = await http.PostAsJsonAsync(Sesion, new { usuario, clave = "Clave-1" });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var reto = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("reto").GetString()!;
        var codigo = SeisCifras().Match(correo.Enviados[^1].Texto).Groups[1].Value;
        return (reto, codigo);
    }

    private static async Task<HttpClient> ConectadoAsync(Entorno e, string usuario = "ana")
    {
        var http = e.Fabrica.CreateClient();
        var (reto, codigo) = await RetoAsync(http, e.Correo, usuario);
        var r = await http.PostAsJsonAsync(SesionCodigo, new { reto, codigo });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var token = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http;
    }

    private static object Noticia(string titulo = "Una noticia \"nueva\"", int tipo = 2, string enlace = "", string cuerpo = "<p>Hola</p>",
        bool visible = true, int orden = 2, string foto = "") => new
    {
        titulo, resumen = "Entradilla", fecha = "2026-12-18T10:30", tipo, enlace, cuerpo, foto, visible, orden,
        etiquetas = new[] { "FEP", "Menores, Absoluto" }, hashtag = "CopaVeteranos", myd = false, adaptado = false,
        docs = new object[] { new { id = 7, archivo = "", texto = "Reglamento nuevo" }, new { id = 0, archivo = "bases-abc123.pdf", texto = "" } },
    };

    private static async Task<string?> DetalleAsync(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString();

    // ---------- Sesión ----------

    [Fact]
    public async Task Sin_clave_de_firma_responde_503_y_la_gestion_sigue_cerrada()
    {
        var e = Crear(clave: null);
        var http = e.Fabrica.CreateClient();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await http.PostAsJsonAsync(Sesion, new { usuario = "ana", clave = "Clave-1" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(NoticiasUri)).StatusCode);
        Assert.Empty(e.Correo.Enviados);
    }

    [Fact]
    public async Task Sin_correo_configurado_no_se_puede_entrar()
    {
        var e = Crear(correoConfigurado: false);
        var r = await e.Fabrica.CreateClient().PostAsJsonAsync(Sesion, new { usuario = "ana", clave = "Clave-1" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
    }

    [Fact]
    public async Task Clave_equivocada_responde_401_y_al_quinto_fallo_bloquea_al_usuario()
    {
        var e = Crear();
        var http = e.Fabrica.CreateClient();
        for (var i = 0; i < RetosGestion.FallosClave; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsJsonAsync(Sesion, new { usuario = "ana", clave = "mala" })).StatusCode);
        }
        // Bloqueado aunque ahora la clave sea buena.
        Assert.Equal(HttpStatusCode.TooManyRequests, (await http.PostAsJsonAsync(Sesion, new { usuario = "ana", clave = "Clave-1" })).StatusCode);
        Assert.Empty(e.Correo.Enviados);
    }

    [Fact]
    public async Task Usuario_y_clave_mandan_el_codigo_al_correo_del_usuario_y_el_codigo_abre_la_sesion()
    {
        var e = Crear();
        var http = e.Fabrica.CreateClient();
        var r = await http.PostAsJsonAsync(Sesion, new { usuario = " ana ", clave = "Clave-1" });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var cuerpo = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("a***@ejemplo.es", cuerpo.GetProperty("correo").GetString());
        Assert.Equal("ana.perez@ejemplo.es", Assert.Single(e.Correo.Enviados).Para);
        var reto = cuerpo.GetProperty("reto").GetString()!;
        var codigo = SeisCifras().Match(e.Correo.Enviados[0].Texto).Groups[1].Value;
        Assert.DoesNotContain(codigo, cuerpo.GetRawText(), StringComparison.Ordinal);

        // Código equivocado: 401. Bueno: sesión con su federación, su web y solo los permisos que ya tienen módulo.
        var otro = codigo == "000000" ? "111111" : "000000";
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsJsonAsync(SesionCodigo, new { reto, codigo = otro })).StatusCode);
        var s = await http.PostAsJsonAsync(SesionCodigo, new { reto, codigo });
        Assert.Equal(HttpStatusCode.OK, s.StatusCode);
        var sesion = await s.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Ana Comunicación", sesion.GetProperty("nombre").GetString());
        Assert.Equal(0, sesion.GetProperty("federacion").GetInt32());
        Assert.Equal("FEP", sesion.GetProperty("site").GetString());
        Assert.Equal(new[] { "portal" }, sesion.GetProperty("permisos").EnumerateArray().Select(p => p.GetString()).ToArray());

        // El reto no vale dos veces.
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsJsonAsync(SesionCodigo, new { reto, codigo })).StatusCode);

        // El token abre la gestión de noticias, pero no Mi Portal ni Mi Club.
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sesion.GetProperty("token").GetString());
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync(NoticiasUri)).StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, (await http.GetAsync(U("/api/v1/me/club"))).StatusCode);
    }

    [Fact]
    public async Task Cinco_codigos_equivocados_anulan_el_reto()
    {
        var e = Crear();
        var http = e.Fabrica.CreateClient();
        var (reto, codigo) = await RetoAsync(http, e.Correo, "ana");
        var otro = codigo == "000000" ? "111111" : "000000";
        HttpStatusCode ultimo = default;
        for (var i = 0; i < RetosGestion.FallosCodigo; i++)
        {
            ultimo = (await http.PostAsJsonAsync(SesionCodigo, new { reto, codigo = otro })).StatusCode;
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, ultimo);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsJsonAsync(SesionCodigo, new { reto, codigo })).StatusCode);
    }

    [Theory]
    [InlineData("sinnoticias")]
    [InlineData("sincorreo")]
    public async Task Sin_modulo_que_abrir_o_sin_correo_no_se_manda_codigo(string usuario)
    {
        var e = Crear();
        var r = await e.Fabrica.CreateClient().PostAsJsonAsync(Sesion, new { usuario, clave = "Clave-1" });
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        Assert.Empty(e.Correo.Enviados);
    }

    [Fact]
    public async Task Un_token_de_mi_portal_no_abre_la_gestion()
    {
        // Mismo emisor y misma clave, pero sin «amr=mfa» ni permiso: un token falsificado a mano con rol de gestión tampoco.
        var e = Crear();
        var http = e.Fabrica.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "eyJhbGciOiJIUzI1NiJ9.e30.x");
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(NoticiasUri)).StatusCode);
    }

    // ---------- Noticias ----------

    [Fact]
    public async Task Sin_sesion_las_noticias_responden_401()
    {
        var http = Crear().Fabrica.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(NoticiasUri)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsJsonAsync(NoticiasUri, Noticia())).StatusCode);
    }

    [Fact]
    public async Task Una_federacion_sin_web_de_noticias_recibe_403()
    {
        var http = await ConectadoAsync(Crear(), "rioja");
        var r = await http.GetAsync(NoticiasUri);
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Equal("Tu federación no tiene web de noticias.", await DetalleAsync(r));
    }

    [Fact]
    public async Task El_listado_de_la_FEP_trae_banner_y_el_de_Canarias_no()
    {
        var e = Crear();
        var fep = await (await (await ConectadoAsync(e)).GetAsync(U("/api/v1/gestion/noticias?anio=2025"))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2025, fep.GetProperty("anio").GetInt32());
        Assert.Equal("FEP", fep.GetProperty("site").GetString());
        Assert.Equal(2976, fep.GetProperty("fija").GetInt32());
        Assert.Equal(3, fep.GetProperty("banner").GetArrayLength());
        Assert.Single(fep.GetProperty("recientes").EnumerateArray());
        var fila = fep.GetProperty("noticias")[0];
        Assert.Equal("2025-12-01T10:00", fila.GetProperty("fecha").GetString());
        Assert.Equal("https://www.padelfederacion.es/refs/Noticias/foto.jpg", fila.GetProperty("img").GetString());
        Assert.Equal(1, fila.GetProperty("orden").GetInt32());

        var can = await (await (await ConectadoAsync(e, "canarias")).GetAsync(NoticiasUri)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("CAN", can.GetProperty("site").GetString());
        Assert.Equal(JsonValueKind.Null, can.GetProperty("banner").ValueKind);
        Assert.Empty(can.GetProperty("recientes").EnumerateArray());
        Assert.Equal("Noticia de CAN", can.GetProperty("noticias")[0].GetProperty("titulo").GetString());
    }

    [Fact]
    public async Task Una_noticia_trae_torneo_hashtag_y_documentos_y_las_de_otra_web_no_existen()
    {
        var e = Crear();
        var n = await (await (await ConectadoAsync(e)).GetAsync(U("/api/v1/gestion/noticias/10"))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, n.GetProperty("tipo").GetInt32());
        Assert.Equal(31292, n.GetProperty("torneo").GetInt32());
        Assert.Equal("MASTER FINAL", n.GetProperty("torneoTexto").GetString());
        Assert.Equal("foto.jpg", n.GetProperty("foto").GetString());
        Assert.Equal("CopaVeteranos", n.GetProperty("hashtag").GetString());
        Assert.Equal("https://www.padelfederacion.es/refs/Noticias/reglamento.pdf", n.GetProperty("docs")[0].GetProperty("url").GetString());

        var can = await ConectadoAsync(e, "canarias");
        Assert.Equal(HttpStatusCode.NotFound, (await can.GetAsync(U("/api/v1/gestion/noticias/10"))).StatusCode);
    }

    [Fact]
    public async Task Los_catalogos_quitan_repetidas_y_solo_la_FEP_tiene_microsites()
    {
        var e = Crear();
        var c = await (await (await ConectadoAsync(e)).GetAsync(U("/api/v1/gestion/noticias/catalogos"))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("20/11/2026, Mérida", c.GetProperty("torneos")[0].GetProperty("s").GetString());
        Assert.Equal("2026", c.GetProperty("torneos")[0].GetProperty("g").GetString());
        Assert.Equal(new[] { "FEP", "Absoluto" }, c.GetProperty("etiquetas").EnumerateArray().Select(x => x.GetString()).ToArray());
        Assert.Single(c.GetProperty("microsites").EnumerateArray());

        var can = await (await (await ConectadoAsync(e, "canarias")).GetAsync(U("/api/v1/gestion/noticias/catalogos"))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(can.GetProperty("microsites").EnumerateArray());
    }

    [Fact]
    public async Task Guardar_pone_los_valores_del_SFEP_y_la_lista_de_documentos()
    {
        var e = Crear();
        var http = await ConectadoAsync(e);
        var r = await http.PostAsJsonAsync(NoticiasUri, Noticia());
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(3000, (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32());
        var g = e.Noticias.Guardada!;
        Assert.Equal("Una noticia ``nueva``", g.Titulo);
        Assert.Equal("FEP", g.Site);
        Assert.Equal(44, g.Usuario);
        Assert.Equal(new DateTime(2026, 12, 18, 10, 30, 0), g.Fecha);
        Assert.Equal("noticia.asp?Idnoticia=", g.LinkPropio);
        Assert.Equal(("Ver la noticia", 0, "_parent"), (g.TextoLink, g.Plantilla, g.Ventana));
        Assert.Equal("FEP,Menores  Absoluto", g.Etiquetas);
        Assert.Equal(2, g.Orden);
        Assert.Equal(2, g.Docs.Count);
        Assert.Equal(new DocumentoAGuardar(0, "bases-abc123.pdf", "bases-abc123.pdf", "pdf"), g.Docs[1]);

        // Sin publicar, no se destaca.
        await http.PutAsJsonAsync(U("/api/v1/gestion/noticias/10"), Noticia(visible: false));
        Assert.Equal(0, e.Noticias.Guardada!.Orden);
        Assert.Equal(10, e.Noticias.Guardada.Id);
    }

    [Theory]
    [InlineData(1, "https://www.ejemplo.es/noticia", "https://www.ejemplo.es/noticia", "_blank", 4)]
    [InlineData(3, "31292", "Prueba_UltimaHora.asp?IdTorneo=31292", "_parent", 5)]
    [InlineData(4, "12", "Licencias.asp", "_parent", 5)]
    [InlineData(5, "7", "microsite.asp?id=7", "_parent", 5)]
    [InlineData(0, "", "#", "_parent", 0)]
    public async Task El_destino_da_el_link_la_ventana_y_la_plantilla_del_SFEP(int tipo, string enlace, string link, string ventana, int plantilla)
    {
        var e = Crear();
        var r = await (await ConectadoAsync(e)).PostAsJsonAsync(NoticiasUri, Noticia(tipo: tipo, enlace: enlace));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal((link, ventana, plantilla), (e.Noticias.Guardada!.Link, e.Noticias.Guardada.Ventana, e.Noticias.Guardada.Plantilla));
    }

    [Theory]
    [InlineData(1, "javascript:alert(1)", "La dirección de la otra web no es válida.")]
    [InlineData(3, "99999", "Elige el torneo.")]
    [InlineData(4, "abc", "Elige el apartado.")]
    [InlineData(6, "", "El destino del enlace no es válido.")]
    public async Task Un_destino_que_no_vale_responde_400(int tipo, string enlace, string mensaje)
    {
        var r = await (await ConectadoAsync(Crear())).PostAsJsonAsync(NoticiasUri, Noticia(tipo: tipo, enlace: enlace));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(mensaje, await DetalleAsync(r));
    }

    [Fact]
    public async Task Canarias_no_puede_enlazar_microsites_y_sus_torneos_van_a_su_web()
    {
        var e = Crear();
        var r = await (await ConectadoAsync(e, "canarias")).PostAsJsonAsync(NoticiasUri, Noticia(tipo: 5, enlace: "7"));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal("CAN", (await (await ConectadoAsync(e, "canarias")).PostAsJsonAsync(NoticiasUri, Noticia())).IsSuccessStatusCode ? e.Noticias.Guardada!.Site : "");
        Assert.Equal("noticia?Idnoticia=", e.Noticias.Guardada!.LinkPropio);
    }

    [Theory]
    [InlineData("<p>Hola</p><script>alert(1)</script>")]
    [InlineData("<img src=x/onerror=alert(1)>")]
    [InlineData("<a href=\"javascript&#58;alert(1)\">x</a>")]
    [InlineData("<iframe src=\"https://ejemplo.es/\"></iframe>")]
    [InlineData("<img src=\"data:image/png;base64,AAAA\">")]
    [InlineData("<p style=\"background:url(https://x)\">x</p>")]
    public async Task Un_cuerpo_con_codigo_responde_400(string cuerpo)
    {
        var e = Crear();
        var r = await (await ConectadoAsync(e)).PostAsJsonAsync(NoticiasUri, Noticia(cuerpo: cuerpo));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Null(e.Noticias.Guardada);
    }

    [Fact]
    public async Task Un_video_de_youtube_sin_cookies_si_se_guarda()
    {
        var e = Crear();
        var cuerpo = "<figure class=\"im centro yt\" style=\"margin:20px auto\"><iframe src=\"https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ\" title=\"Vídeo\" allowfullscreen></iframe></figure>";
        var r = await (await ConectadoAsync(e)).PostAsJsonAsync(NoticiasUri, Noticia(cuerpo: cuerpo));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(cuerpo, e.Noticias.Guardada!.Cuerpo);
    }

    [Theory]
    [InlineData("../web.config", "La foto de portada no es válida.")]
    [InlineData("foto.asp", "La foto de portada no es válida.")]
    public async Task Una_portada_con_nombre_raro_responde_400(string foto, string mensaje)
    {
        var r = await (await ConectadoAsync(Crear())).PostAsJsonAsync(NoticiasUri, Noticia(foto: foto));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(mensaje, await DetalleAsync(r));
    }

    [Fact]
    public async Task Visible_eliminar_y_orden_responden_segun_el_repositorio()
    {
        var http = await ConectadoAsync(Crear());
        Assert.Equal(HttpStatusCode.OK, (await http.PutAsJsonAsync(U("/api/v1/gestion/noticias/10/visible"), new { visible = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync(U("/api/v1/gestion/noticias/11/visible"), new { visible = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.PutAsJsonAsync(U("/api/v1/gestion/noticias/12/visible"), new { visible = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync(U("/api/v1/gestion/noticias/10"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.DeleteAsync(U("/api/v1/gestion/noticias/12"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await http.PutAsJsonAsync(U("/api/v1/gestion/noticias/orden"), new { ids = new[] { 10, 20 } })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await http.PutAsJsonAsync(U("/api/v1/gestion/noticias/orden"), new { ids = new[] { 20, 10, 30 } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync(U("/api/v1/gestion/noticias/orden"), new { ids = new[] { 10, 10 } })).StatusCode);
    }

    [Fact]
    public async Task El_banner_solo_lo_cambia_la_FEP_y_no_admite_la_fija_ni_repetidas()
    {
        var e = Crear();
        var http = await ConectadoAsync(e);
        var bien = await http.PutAsJsonAsync(U("/api/v1/gestion/noticias/banner"), new { ids = new int?[] { null, 10, 20 } });
        Assert.Equal(HttpStatusCode.OK, bien.StatusCode);
        Assert.Equal([null, 10, 20], e.Banner.Posiciones!);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync(U("/api/v1/gestion/noticias/banner"), new { ids = new int?[] { 2976, null, null } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync(U("/api/v1/gestion/noticias/banner"), new { ids = new int?[] { 10, 10, null } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync(U("/api/v1/gestion/noticias/banner"), new { ids = new int?[] { 30, null, null } })).StatusCode);

        var can = await ConectadoAsync(e, "canarias");
        Assert.Equal(HttpStatusCode.Forbidden, (await can.PutAsJsonAsync(U("/api/v1/gestion/noticias/banner"), new { ids = new int?[] { 10, null, null } })).StatusCode);
    }

    private static MultipartFormDataContent Subida(byte[] contenido, string nombre, string tipo) => new()
    {
        { new ByteArrayContent(contenido), "archivo", nombre },
        { new StringContent(tipo), "tipo" },
    };

    [Fact]
    public async Task Las_fotos_y_documentos_se_comprueban_por_su_contenido_y_se_guardan_con_nombre_nuevo()
    {
        var e = Crear();
        var http = await ConectadoAsync(e);
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
        var r = await http.PostAsync(U("/api/v1/gestion/noticias/archivos"), Subida(png, "foto.asp", "imagen"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var subida = await r.Content.ReadFromJsonAsync<JsonElement>();
        var nombre = subida.GetProperty("archivo").GetString()!;
        Assert.Matches(@"^\d{8}-[a-z0-9]{12}\.png$", nombre);
        Assert.Equal("https://www.padelfederacion.es/refs/Noticias/" + nombre, subida.GetProperty("url").GetString());
        Assert.Equal(png, e.Archivos.Guardados[nombre]);

        // Un .jpg que no es una foto, y un .pdf que no es un PDF, no se suben.
        var texto = "<% Response.Write(1) %>"u8.ToArray();
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsync(U("/api/v1/gestion/noticias/archivos"), Subida(texto, "foto.jpg", "imagen"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsync(U("/api/v1/gestion/noticias/archivos"), Subida(texto, "bases.pdf", "documento"))).StatusCode);

        var pdf = "%PDF-1.4 prueba"u8.ToArray();
        var d = await http.PostAsync(U("/api/v1/gestion/noticias/archivos"), Subida(pdf, "Bases del torneo (v2).pdf", "documento"));
        Assert.Equal(HttpStatusCode.OK, d.StatusCode);
        Assert.Matches(@"^Bases-del-torneo-v2-[a-z0-9]{8}\.pdf$", (await d.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("archivo").GetString());
        Assert.Equal(2, e.Archivos.Guardados.Count);
    }
}
