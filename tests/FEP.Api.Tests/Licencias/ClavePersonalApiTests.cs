using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Application.Licencias;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Licencias;

/// <summary>
/// «Solicita tu clave» (antes Licencias_SolicitaClave.asp): la clave va al email de la licencia solo si el DNI y la fecha
/// de nacimiento son los del titular; nunca en la respuesta.
/// </summary>
public sealed class ClavePersonalApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Ruta = "/api/v1/licencias/clave-personal";

    private sealed class Falso : ISolicitudClaveRepository, IEnvioCorreo, IReloj
    {
        public Dictionary<(char, int), FichaClaveFila> Fichas { get; } = new()
        {
            [('J', 990201)] = new(1, "Rosa", "00000001R", "01/01/1985", "rosa.prueba@example.test"),
            [('J', 990205)] = new(5, "Sara", "00000005M", "15/03/1990 0:00:00", "sara.prueba@example.test"),
            [('J', 990206)] = new(6, "Pablo", "00000006Y", "20/06/1992", null),
            [('T', 5001)] = new(7, "Teo", "X1234567L", "1979-12-31", "teo.prueba@example.test"),
        };

        public Dictionary<int, string> Claves { get; } = new() { [1] = "ClaveR1" };

        public List<CorreoSaliente> Enviados { get; } = [];

        public bool Configurado { get; set; } = true;

        public Task<FichaClaveFila?> FichaAsync(char tipo, int licencia, CancellationToken ct) => Task.FromResult(Fichas.GetValueOrDefault((tipo, licencia)));

        public Task<string> ClaveAsync(int idFicha, string nueva, CancellationToken ct) =>
            Task.FromResult(Claves.TryGetValue(idFicha, out var c) ? c : Claves[idFicha] = nueva);

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Enviados.Add(correo);
            return Task.FromResult(true);
        }

        public DateTimeOffset AhoraUtc => new(2031, 5, 1, 9, 0, 0, TimeSpan.Zero);
        public DateTimeOffset AhoraMadrid => AhoraUtc.ToOffset(TimeSpan.FromHours(2));
        public DateOnly HoyMadrid => DateOnly.FromDateTime(AhoraMadrid.DateTime);
    }

    private HttpClient Cliente(Falso falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<ISolicitudClaveRepository>(falso);
        s.AddSingleton<IEnvioCorreo>(falso);
        s.AddSingleton<IReloj>(falso);
    })).CreateClient();

    private static Task<HttpResponseMessage> Pedir(HttpClient cliente, object peticion) =>
        cliente.PostAsJsonAsync(new Uri(Ruta, UriKind.Relative), peticion);

    [Fact]
    public async Task Con_el_dni_y_la_fecha_de_nacimiento_del_titular_manda_su_clave_a_su_email()
    {
        var falso = new Falso();
        var r = await Pedir(Cliente(falso), new { licencia = 990201, dni = " 00000001-r ", fechaNacimiento = "1985-01-01" });
        var json = await r.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.True(r.Headers.CacheControl?.NoStore);
        Assert.Equal("ro***@example.test", json.GetProperty("email").GetString());
        Assert.DoesNotContain("ClaveR1", json.GetRawText(), StringComparison.Ordinal);
        var correo = Assert.Single(falso.Enviados);
        Assert.Equal("rosa.prueba@example.test", correo.Para);
        Assert.Contains("ClaveR1", correo.Texto, StringComparison.Ordinal);
        Assert.Contains("990201", correo.Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_la_ficha_no_tiene_clave_le_crea_una_aleatoria()
    {
        var falso = new Falso();
        var r = await Pedir(Cliente(falso), new { licencia = 990205, tipo = "J", dni = "0000 0005-m", fechaNacimiento = "1990-03-15" });

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var clave = falso.Claves[5];
        Assert.Equal(SolicitudClave.LongitudClave, clave.Length);
        Assert.DoesNotContain("5-", clave, StringComparison.Ordinal);
        Assert.Contains(clave, Assert.Single(falso.Enviados).Texto, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(990201, "J", "00000002W", "1985-01-01")]   // otro DNI
    [InlineData(990201, "J", "00000001R", "1985-01-02")]   // otra fecha
    [InlineData(990201, "T", "00000001R", "1985-01-01")]   // otro tipo de licencia
    [InlineData(123456, "J", "00000001R", "1985-01-01")]   // licencia que no existe
    public async Task Si_los_datos_no_coinciden_no_manda_nada_ni_dice_cual_falla(int licencia, string tipo, string dni, string fecha)
    {
        var falso = new Falso();
        var r = await Pedir(Cliente(falso), new { licencia, tipo, dni, fechaNacimiento = fecha });

        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Contains("no coinciden", await r.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Empty(falso.Enviados);
    }

    [Fact]
    public async Task Tecnicos_y_arbitros_la_piden_con_su_tipo_de_licencia()
    {
        var falso = new Falso();
        var r = await Pedir(Cliente(falso), new { licencia = 5001, tipo = "T", dni = "x1234567l", fechaNacimiento = "1979-12-31" });

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("teo.prueba@example.test", Assert.Single(falso.Enviados).Para);
    }

    [Fact]
    public async Task Sin_email_en_la_ficha_lo_dice_y_no_crea_clave()
    {
        var falso = new Falso();
        var r = await Pedir(Cliente(falso), new { licencia = 990206, dni = "00000006Y", fechaNacimiento = "1992-06-20" });

        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal("sin-email", (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("motivo").GetString());
        Assert.False(falso.Claves.ContainsKey(6));
    }

    [Fact]
    public async Task Tras_cinco_fallos_se_bloquea_y_como_mucho_manda_tres_correos_al_dia()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        for (var i = 0; i < IntentosClave.Maximo; i++)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Pedir(cliente, new { licencia = 990205, dni = "00000005M", fechaNacimiento = $"1990-01-0{i + 1}" })).StatusCode);
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Pedir(cliente, new { licencia = 990205, dni = "00000005M", fechaNacimiento = "1990-03-15" })).StatusCode);

        for (var i = 0; i < LimiteEnviosClave.Maximo; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await Pedir(cliente, new { licencia = 990201, dni = "00000001R", fechaNacimiento = "1985-01-01" })).StatusCode);
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Pedir(cliente, new { licencia = 990201, dni = "00000001R", fechaNacimiento = "1985-01-01" })).StatusCode);
        Assert.Equal(LimiteEnviosClave.Maximo, falso.Enviados.Count);
    }

    [Fact]
    public async Task Sin_correo_configurado_no_crea_la_clave()
    {
        var falso = new Falso { Configurado = false };
        var r = await Pedir(Cliente(falso), new { licencia = 990205, dni = "00000005M", fechaNacimiento = "1990-03-15" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
        Assert.False(falso.Claves.ContainsKey(5));
    }

    [Fact]
    public async Task Faltan_datos_da_400()
    {
        var falso = new Falso();
        Assert.Equal(HttpStatusCode.BadRequest, (await Pedir(Cliente(falso), new { licencia = 990201, dni = "00000001R" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Pedir(Cliente(falso), new { licencia = 990201, tipo = "Z", dni = "00000001R", fechaNacimiento = "1985-01-01" })).StatusCode);
    }
}
