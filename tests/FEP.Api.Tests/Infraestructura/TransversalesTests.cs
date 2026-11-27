using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Api.Controllers;
using FEP.Api.Tests.Soporte;

namespace FEP.Api.Tests.Infraestructura;

/// <summary>CORS, límite de peticiones, caché pública, cabeceras de seguridad y validación de la configuración.</summary>
public sealed class TransversalesTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string WebFep = "https://www.padelfederacion.es";
    private static readonly Uri Publica = new("/" + RutasApi.Publico + "/prueba-superficie", UriKind.Relative);

    private static HttpRequestMessage DesdeOrigen(string origen)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Get, Publica);
        peticion.Headers.Add("Origin", origen);
        return peticion;
    }

    // ── CORS ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Cors_permite_una_web_configurada()
    {
        var cliente = fabrica.Con(("Cors:OrigenesPermitidos:0", WebFep)).CreateClient();

        var respuesta = await cliente.SendAsync(DesdeOrigen(WebFep));

        Assert.Equal(WebFep, respuesta.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    [Fact]
    public async Task Cors_no_autoriza_una_web_no_configurada()
    {
        var cliente = fabrica.Con(("Cors:OrigenesPermitidos:0", WebFep)).CreateClient();

        var respuesta = await cliente.SendAsync(DesdeOrigen("https://web-maliciosa.example"));

        Assert.False(respuesta.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData("http://www.padelfederacion.es")]   // http fuera de localhost
    [InlineData("https://*.padelfederacion.es")]    // comodín
    [InlineData("https://www.padelfederacion.es/")] // barra final
    public void Un_origen_cors_mal_configurado_impide_arrancar(string origen)
    {
        var api = fabrica.Con(("Cors:OrigenesPermitidos:0", origen));

        Assert.ThrowsAny<Exception>(() => api.CreateClient());
    }

    // ── Límite de peticiones ──────────────────────────────────────────────

    [Fact]
    public async Task Al_superar_el_limite_responde_429_con_Retry_After_y_code()
    {
        var cliente = fabrica.Con(("Limites:PeticionesPorMinuto", "3")).CreateClient();

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync(Publica)).StatusCode);
        }

        var respuesta = await cliente.GetAsync(Publica);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.TooManyRequests, respuesta.StatusCode);
        Assert.True(respuesta.Headers.Contains("Retry-After"));
        Assert.Equal("demasiadas-peticiones", cuerpo.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Las_comprobaciones_de_salud_no_tienen_limite()
    {
        var cliente = fabrica.Con(("Limites:PeticionesPorMinuto", "1")).CreateClient();

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync(new Uri("/health/live", UriKind.Relative))).StatusCode);
        }
    }

    [Fact]
    public void Un_limite_no_valido_impide_arrancar()
    {
        var api = fabrica.Con(("Limites:PeticionesPorMinuto", "0"));

        Assert.ThrowsAny<Exception>(() => api.CreateClient());
    }

    // ── Caché pública ─────────────────────────────────────────────────────

    [Fact]
    public async Task La_segunda_peticion_publica_sale_de_la_cache()
    {
        var cliente = fabrica.CreateClient();
        var ruta = new Uri("/" + RutasApi.Publico + "/prueba-cache?prueba=" + Guid.NewGuid(), UriKind.Relative);

        var primera = await cliente.GetFromJsonAsync<JsonElement>(ruta);
        var segunda = await cliente.GetFromJsonAsync<JsonElement>(ruta);

        Assert.Equal(primera.GetProperty("ejecucion").GetInt32(), segunda.GetProperty("ejecucion").GetInt32());
    }

    [Fact]
    public async Task Lo_publico_se_marca_cacheable_cinco_minutos()
    {
        var respuesta = await fabrica.CreateClient().GetAsync(Publica);

        Assert.True(respuesta.Headers.CacheControl?.Public);
        Assert.Equal(TimeSpan.FromSeconds(300), respuesta.Headers.CacheControl?.MaxAge);
    }

    // ── Cabeceras de seguridad ────────────────────────────────────────────

    [Theory]
    [InlineData("X-Content-Type-Options", "nosniff")]
    [InlineData("X-Frame-Options", "DENY")]
    [InlineData("Referrer-Policy", "no-referrer")]
    public async Task Todas_las_respuestas_llevan_cabeceras_de_seguridad(string cabecera, string valor)
    {
        var respuesta = await fabrica.CreateClient().GetAsync(new Uri("/health/live", UriKind.Relative));

        Assert.Equal(valor, respuesta.Headers.GetValues(cabecera).Single());
    }
}
