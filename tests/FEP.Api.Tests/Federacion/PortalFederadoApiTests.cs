using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Comun;
using FEP.Application.Federacion;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Federacion;

/// <summary>
/// «Portal de atención al federado/a» (antes Portal-del-Federado): la consulta llega a la FEP por correo, con el email de
/// quien escribe como dirección de respuesta, solo si están los datos y se acepta la privacidad.
/// </summary>
public sealed class PortalFederadoApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Ruta = "/api/v1/federacion/portal-federado/consultas";

    private sealed class Falso : IEnvioCorreo, IReloj
    {
        public List<CorreoSaliente> Enviados { get; } = [];

        public bool Configurado { get; set; } = true;

        public bool Falla { get; set; }

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            if (Falla)
            {
                return Task.FromResult(false);
            }

            Enviados.Add(correo);
            return Task.FromResult(true);
        }

        public DateTimeOffset AhoraUtc => new(2031, 5, 1, 9, 0, 0, TimeSpan.Zero);
        public DateTimeOffset AhoraMadrid => AhoraUtc.ToOffset(TimeSpan.FromHours(2));
        public DateOnly HoyMadrid => DateOnly.FromDateTime(AhoraMadrid.DateTime);
    }

    private HttpClient Cliente(Falso falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IEnvioCorreo>(falso);
        s.AddSingleton<IReloj>(falso);
        s.AddSingleton(new OpcionesPortalFederado { EmailDestino = "atencion.prueba@example.test" });
    })).CreateClient();

    private static object Consulta(
        string? nombre = "Rosa Prueba", string? email = "rosa.prueba@example.test", string? telefono = "600 000 000",
        string? asunto = "Licencia de mi hija", string? consulta = "¿Cómo cambio de club?\r\nGracias.", bool acepta = true) =>
        new { nombre, email, telefono, asunto, consulta, aceptaPrivacidad = acepta };

    private static Task<HttpResponseMessage> Enviar(HttpClient cliente, object consulta) =>
        cliente.PostAsJsonAsync(new Uri(Ruta, UriKind.Relative), consulta);

    [Fact]
    public async Task La_consulta_llega_a_la_FEP_por_correo_y_se_responde_a_quien_la_manda()
    {
        var falso = new Falso();
        var r = await Enviar(Cliente(falso), Consulta());

        Assert.Equal(HttpStatusCode.Accepted, r.StatusCode);
        Assert.True(r.Headers.CacheControl?.NoStore);
        var correo = Assert.Single(falso.Enviados);
        Assert.Equal("atencion.prueba@example.test", correo.Para);
        Assert.Equal("rosa.prueba@example.test", correo.ResponderA);
        Assert.Equal("Portal del federado/a: Licencia de mi hija", correo.Asunto);
        Assert.Contains("Rosa Prueba", correo.Texto, StringComparison.Ordinal);
        Assert.Contains("600 000 000", correo.Texto, StringComparison.Ordinal);
        Assert.Contains("¿Cómo cambio de club?\nGracias.", correo.Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_contacto_del_circuito_de_menores_va_a_competicion()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        object Con(string destino) => new { nombre = "Rosa Prueba", email = "rosa.prueba@example.test", asunto = "Cuadros", consulta = "¿Cuándo salen?", aceptaPrivacidad = true, destino };

        Assert.Equal(HttpStatusCode.Accepted, (await Enviar(cliente, Con("menores"))).StatusCode);
        var correo = Assert.Single(falso.Enviados);
        Assert.Equal(("competicion@padelfederacion.es", "Circuito de menores: Cuadros"), (correo.Para, correo.Asunto));
        Assert.Contains("el contacto del circuito de menores", correo.Texto, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.BadRequest, (await Enviar(cliente, Con("otro"))).StatusCode);
        Assert.Single(falso.Enviados);
    }

    [Fact]
    public async Task El_telefono_es_opcional()
    {
        var falso = new Falso();
        var r = await Enviar(Cliente(falso), Consulta(telefono: " "));

        Assert.Equal(HttpStatusCode.Accepted, r.StatusCode);
        Assert.Contains("Teléfono: (no lo ha dado)", Assert.Single(falso.Enviados).Texto, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("nombre")]
    [InlineData("email")]
    [InlineData("asunto")]
    [InlineData("consulta")]
    [InlineData("aceptaPrivacidad")]
    [InlineData("telefono")]
    public async Task Sin_un_dato_obligatorio_o_con_uno_mal_no_se_envia_y_dice_cual(string campo)
    {
        var falso = new Falso();
        var consulta = campo switch
        {
            "nombre" => Consulta(nombre: ""),
            "email" => Consulta(email: "rosa.prueba"),
            "asunto" => Consulta(asunto: null),
            "consulta" => Consulta(consulta: new string('a', ConsultaFederado.MaximoConsulta + 1)),
            "telefono" => Consulta(telefono: "llámame"),
            _ => Consulta(acepta: false),
        };
        var r = await Enviar(Cliente(falso), consulta);
        var json = await r.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True(json.GetProperty("errors").TryGetProperty(campo, out _), json.GetRawText());
        Assert.Empty(falso.Enviados);
    }

    [Fact]
    public async Task Los_saltos_de_linea_no_pasan_al_asunto_del_correo()
    {
        var falso = new Falso();
        var r = await Enviar(Cliente(falso), Consulta(asunto: "Hola\r\nBcc: otro@example.test"));

        Assert.Equal(HttpStatusCode.Accepted, r.StatusCode);
        Assert.Equal("Portal del federado/a: Hola Bcc: otro@example.test", Assert.Single(falso.Enviados).Asunto);
    }

    [Fact]
    public async Task Hay_un_maximo_de_consultas_por_email_al_dia()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        for (var i = 0; i < LimiteConsultasFederado.PorEmail; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await Enviar(cliente, Consulta())).StatusCode);
        }

        var r = await Enviar(cliente, Consulta(email: "ROSA.prueba@example.test"));

        Assert.Equal(HttpStatusCode.TooManyRequests, r.StatusCode);
        Assert.Equal(LimiteConsultasFederado.PorEmail, falso.Enviados.Count);
        Assert.Equal(HttpStatusCode.Accepted, (await Enviar(cliente, Consulta(email: "otra.prueba@example.test"))).StatusCode);
    }

    [Fact]
    public async Task Sin_correo_configurado_o_si_falla_el_envio_responde_503()
    {
        var sinCorreo = new Falso { Configurado = false };
        var falla = new Falso { Falla = true };

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Enviar(Cliente(sinCorreo), Consulta())).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Enviar(Cliente(falla), Consulta())).StatusCode);
    }
}
