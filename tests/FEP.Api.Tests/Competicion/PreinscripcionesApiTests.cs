using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>Preinscripción de un club (<c>/api/v1/competicion/torneos/{id}/preinscripcion</c>), formulario multipart.</summary>
public sealed class PreinscripcionesApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private sealed class Falso : IPreinscripcionesRepository, IDocumentosPreinscripcion, IEnvioCorreo
    {
        public Dictionary<string, byte[]> Documentos { get; } = [];
        public DateTime Fin { get; init; } = DateTime.Now.AddDays(10);
        public bool Falla { get; init; }

        public Task<TorneoPreinscripcionFila?> TorneoAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult(idTorneo == 30153
                ? new TorneoPreinscripcionFila(30153, "CTO. EQUIPOS", "S", "S", "CLUBES", Fin, ["1111111"])
                : null);

        public Task<IReadOnlyList<CategoriaPreinscripcionFila>> CategoriasAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CategoriaPreinscripcionFila>>([new("M", "CAT40", 185m, 3)]);

        public Task<IReadOnlyList<ClubFila>> ClubesAsync(int idTorneo, bool todos, bool soloRenovados, int anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubFila>>([new("0012345", "Club Prueba")]);


        public Task<bool> CodigoUsadoAsync(int idTorneo, string codigo, CancellationToken ct) => Task.FromResult(false);

        public async Task<int> GuardarAsync(NuevaPreinscripcion p, Func<int, Task<ArchivosPreinscripcion>> guardarArchivos, CancellationToken ct)
        {
            await guardarArchivos(77);
            return Falla ? throw new InvalidOperationException("base de datos caída") : 77;
        }

        public Task<PreinscripcionPendienteFila?> PendienteAsync(int idAcceso, CancellationToken ct) =>
            Task.FromResult(idAcceso == 77 ? new PreinscripcionPendienteFila(77, 30153, "CTO. EQUIPOS", "Club Prueba", "12345678Z", "ana@ejemplo.test", 370m, null, "P", 0) : null);

        public async Task<bool> PorTransferenciaAsync(int idAcceso, Func<Task<string>> guardarJustificante, CancellationToken ct)
        {
            await guardarJustificante();
            return true;
        }

        public Task GuardarAsync(string nombre, byte[] contenido, CancellationToken ct)
        {
            Documentos[nombre] = contenido;
            return Task.CompletedTask;
        }

        public bool Configurado => false;

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct) => Task.FromResult(false);
    }

    private WebApplicationFactory<Program> Api(Falso f) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IPreinscripcionesRepository>(f);
        s.AddSingleton<IDocumentosPreinscripcion>(f);
        s.AddSingleton<IEnvioCorreo>(f);
    }));

    private static void Adjuntar(MultipartFormDataContent form, string campo, byte[] contenido)
    {
        var fichero = new ByteArrayContent(contenido);
        fichero.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(fichero, campo, campo + ".pdf");
    }

    private static MultipartFormDataContent Formulario(string datos, byte[]? pdf)
    {
        var form = new MultipartFormDataContent { { new StringContent(datos, Encoding.UTF8), "datos" } };
        if (pdf is not null)
        {
            var fichero = new ByteArrayContent(pdf);
            fichero.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(fichero, "autorizacion", "autorizacion.pdf");
        }
        return form;
    }

    private const string Datos = """
        {"idClub":"0012345","nombre":"Ana","apellidos":"Prueba","dni":"12345678Z","telefono":"600000000","email":"ana@ejemplo.test",
         "equipos":{"M-CAT40":2},"aceptaPrivacidad":true}
        """;

    [Fact]
    public async Task El_formulario_da_clubes_y_categorias()
    {
        var json = JsonDocument.Parse(await Api(new Falso()).CreateClient().GetStringAsync(
            new Uri("/api/v1/competicion/torneos/30153/preinscripcion", UriKind.Relative))).RootElement;

        Assert.True(json.GetProperty("abierta").GetBoolean());
        Assert.Equal("Club Prueba", json.GetProperty("clubes")[0].GetProperty("nombre").GetString());
        Assert.Equal("M-CAT40", json.GetProperty("categorias")[0].GetProperty("clave").GetString());
    }

    [Theory]
    [InlineData(-2, HttpStatusCode.Created)]
    [InlineData(0, HttpStatusCode.Conflict)]
    public async Task Tras_el_cierre_solo_entra_el_envio_que_empezo_antes(int minutos, HttpStatusCode esperado)
    {
        var madrid = HoraMadrid.ConDesfase(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Europe/Madrid").AddMinutes(-1));
        var datos = Datos.Replace("\"aceptaPrivacidad\":true", $"\"aceptaPrivacidad\":true,\"iniciada\":\"{madrid.AddMinutes(minutos).ToUniversalTime():O}\"", StringComparison.Ordinal);
        using var form = Formulario(datos, Encoding.ASCII.GetBytes("%PDF-1.4 prueba"));

        var r = await Api(new Falso { Fin = madrid.DateTime }).CreateClient()
            .PostAsync(new Uri("/api/v1/competicion/torneos/30153/preinscripcion", UriKind.Relative), form);

        Assert.Equal(esperado, r.StatusCode);
    }

    [Fact]
    public async Task Si_falla_al_guardar_da_503_con_un_texto_claro_y_sin_detalles()
    {
        using var form = Formulario(Datos, Encoding.ASCII.GetBytes("%PDF-1.4 prueba"));

        var r = await Api(new Falso { Falla = true }).CreateClient().PostAsync(new Uri("/api/v1/competicion/torneos/30153/preinscripcion", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
        var texto = await r.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(texto).RootElement;
        Assert.StartsWith("No hemos podido guardar la preinscripción por un fallo nuestro", json.GetProperty("detail").GetString(), StringComparison.Ordinal);
        Assert.Equal("fallo", json.GetProperty("motivo").GetString());
        Assert.DoesNotContain("base de datos", texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Preinscribe_con_el_pdf()
    {
        var f = new Falso();
        using var form = Formulario(Datos, Encoding.ASCII.GetBytes("%PDF-1.4 prueba"));

        var r = await Api(f).CreateClient().PostAsync(new Uri("/api/v1/competicion/torneos/30153/preinscripcion", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var json = JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(77, json.GetProperty("id").GetInt32());
        Assert.Equal(370m, json.GetProperty("importe").GetDecimal());
        Assert.False(json.GetProperty("emailEnviado").GetBoolean());
        Assert.True(f.Documentos.ContainsKey("77-autorizacion.pdf"));
    }

    [Fact]
    public async Task Preinscribe_por_transferencia_con_los_dos_ficheros()
    {
        var f = new Falso();
        using var form = Formulario(Datos.Replace("\"aceptaPrivacidad\"", "\"formaPago\":\"T\",\"aceptaPrivacidad\"", StringComparison.Ordinal), Encoding.ASCII.GetBytes("%PDF-1.4 prueba"));
        Adjuntar(form, "justificante", Encoding.ASCII.GetBytes("%PDF-1.4 pago"));

        var r = await Api(f).CreateClient().PostAsync(new Uri("/api/v1/competicion/torneos/30153/preinscripcion", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.Equal("T", JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("formaPago").GetString());
        Assert.Equal(["77-autorizacion.pdf", "77-pago.pdf"], f.Documentos.Keys.Order());
    }

    [Fact]
    public async Task Una_pendiente_se_consulta_sin_datos_del_responsable_y_se_termina_por_transferencia()
    {
        var f = new Falso();
        var http = Api(f).CreateClient();
        var ruta = new Uri("/api/v1/competicion/equipos/pagos/preinscripciones/77", UriKind.Relative);

        var texto = await http.GetStringAsync(ruta);
        Assert.Equal("pendiente", JsonDocument.Parse(texto).RootElement.GetProperty("estado").GetString());
        Assert.DoesNotContain("12345678Z", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("ana@", texto, StringComparison.Ordinal);

        using var malo = new MultipartFormDataContent { { new StringContent("00000000T"), "dni" } };
        Adjuntar(malo, "justificante", Encoding.ASCII.GetBytes("%PDF-1.4 pago"));
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsync(new Uri(ruta + "/transferencia", UriKind.Relative), malo)).StatusCode);
        Assert.Empty(f.Documentos);

        using var bueno = new MultipartFormDataContent { { new StringContent("12345678z"), "dni" } };
        Adjuntar(bueno, "justificante", Encoding.ASCII.GetBytes("%PDF-1.4 pago"));
        Assert.Equal(HttpStatusCode.Created, (await http.PostAsync(new Uri(ruta + "/transferencia", UriKind.Relative), bueno)).StatusCode);
        Assert.True(f.Documentos.ContainsKey("77-pago.pdf"));

        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(new Uri("/api/v1/competicion/equipos/pagos/preinscripciones/78", UriKind.Relative))).StatusCode);
    }

    [Theory]
    [InlineData("{no es json", true, HttpStatusCode.BadRequest)]
    [InlineData(Datos, false, HttpStatusCode.BadRequest)]
    public async Task Sin_datos_o_sin_pdf_da_400(string datos, bool conPdf, HttpStatusCode esperado)
    {
        using var form = Formulario(datos, conPdf ? Encoding.ASCII.GetBytes("%PDF-1.4") : null);

        var r = await Api(new Falso()).CreateClient().PostAsync(new Uri("/api/v1/competicion/torneos/30153/preinscripcion", UriKind.Relative), form);

        Assert.Equal(esperado, r.StatusCode);
    }

    [Fact]
    public async Task Un_torneo_que_no_existe_da_404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await Api(new Falso()).CreateClient().GetAsync(
            new Uri("/api/v1/competicion/torneos/999/preinscripcion", UriKind.Relative))).StatusCode);
}
