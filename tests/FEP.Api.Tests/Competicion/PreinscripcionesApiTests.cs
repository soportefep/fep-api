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

        public Task<TorneoPreinscripcionFila?> TorneoAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult(idTorneo == 30153
                ? new TorneoPreinscripcionFila(30153, "CTO. EQUIPOS", "S", "S", "CLUBES", DateTime.Now.AddDays(10), ["1111111"])
                : null);

        public Task<IReadOnlyList<CategoriaPreinscripcionFila>> CategoriasAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CategoriaPreinscripcionFila>>([new("M", "CAT40", 185m, 3)]);

        public Task<IReadOnlyList<ClubFila>> ClubesAsync(int idTorneo, bool todos, bool soloRenovados, int anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubFila>>([new("0012345", "Club Prueba")]);

        public Task<bool> YaPreinscritoAsync(int idTorneo, string idClub, CancellationToken ct) => Task.FromResult(false);

        public Task<bool> CodigoUsadoAsync(int idTorneo, string codigo, CancellationToken ct) => Task.FromResult(false);

        public async Task<int?> GuardarAsync(NuevaPreinscripcion p, Func<int, Task<string>> guardarAutorizacion, CancellationToken ct)
        {
            await guardarAutorizacion(77);
            return 77;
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
