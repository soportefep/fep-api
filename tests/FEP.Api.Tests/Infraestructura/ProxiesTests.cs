using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Infraestructura;

/// <summary>
/// Los límites por IP cuentan al visitante, no al servidor de la web: la API cree <c>X-Forwarded-For</c> solo si la
/// petición viene de un proxy conocido (<c>Proxies:Conocidos</c> o el propio equipo).
/// </summary>
public sealed class ProxiesTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Web = "10.0.0.12";
    private static readonly Uri Sesion = new("/api/v1/sesion-gestion", UriKind.Relative);

    /// <summary>TestServer no tiene IP de origen: este filtro le pone la de la cabecera de prueba, antes que nada.</summary>
    private sealed class IpDeOrigen : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> siguiente) => app =>
        {
            app.Use((http, sig) =>
            {
                http.Connection.RemoteIpAddress = IPAddress.Parse(http.Request.Headers["X-Prueba-Origen"].ToString());
                http.Request.Headers.Remove("X-Prueba-Origen");
                return sig(http);
            });
            siguiente(app);
        };
    }

    private WebApplicationFactory<Program> Crear(params string[] conocidos) => fabrica.WithWebHostBuilder(b =>
    {
        b.UseSetting("Limites:BusquedasSensiblesPorMinuto", "2");
        for (var i = 0; i < conocidos.Length; i++)
        {
            b.UseSetting($"Proxies:Conocidos:{i}", conocidos[i]);
        }
        b.ConfigureTestServices(s => s.AddSingleton<IStartupFilter, IpDeOrigen>());
    });

    private static async Task<HttpStatusCode> EntrarAsync(HttpClient http, string origen, string? visitante)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Post, Sesion) { Content = JsonContent.Create(new { usuario = "x", clave = "y" }) };
        peticion.Headers.Add("X-Prueba-Origen", origen);
        if (visitante is not null)
        {
            peticion.Headers.Add("X-Forwarded-For", visitante);
        }
        return (await http.SendAsync(peticion)).StatusCode;
    }

    [Fact]
    public async Task Tras_un_proxy_conocido_cada_visitante_tiene_su_limite()
    {
        var http = Crear(Web).CreateClient();
        Assert.NotEqual(HttpStatusCode.TooManyRequests, await EntrarAsync(http, Web, "203.0.113.1"));
        Assert.NotEqual(HttpStatusCode.TooManyRequests, await EntrarAsync(http, Web, "203.0.113.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await EntrarAsync(http, Web, "203.0.113.1"));
        // Otra persona detrás del mismo servidor de la web no paga los intentos de la primera.
        Assert.NotEqual(HttpStatusCode.TooManyRequests, await EntrarAsync(http, Web, "203.0.113.2"));
    }

    [Fact]
    public async Task El_propio_equipo_siempre_es_de_confianza()
    {
        var http = Crear().CreateClient();
        for (var i = 0; i < 2; i++)
        {
            Assert.NotEqual(HttpStatusCode.TooManyRequests, await EntrarAsync(http, "127.0.0.1", "203.0.113.1"));
        }
        Assert.NotEqual(HttpStatusCode.TooManyRequests, await EntrarAsync(http, "127.0.0.1", "203.0.113.2"));
    }

    [Fact]
    public async Task Desde_otra_IP_la_cabecera_no_sirve_para_saltarse_el_limite()
    {
        var http = Crear(Web).CreateClient();
        Assert.NotEqual(HttpStatusCode.TooManyRequests, await EntrarAsync(http, "198.51.100.7", "203.0.113.1"));
        Assert.NotEqual(HttpStatusCode.TooManyRequests, await EntrarAsync(http, "198.51.100.7", "203.0.113.2"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await EntrarAsync(http, "198.51.100.7", "203.0.113.3"));
    }

    [Fact]
    public async Task Solo_vale_el_ultimo_salto_de_la_cabecera()
    {
        // Un visitante que manda su propia cabecera falsa: la web añade su IP real al final y solo esa cuenta.
        var http = Crear(Web).CreateClient();
        await EntrarAsync(http, Web, "1.1.1.1, 203.0.113.9");
        await EntrarAsync(http, Web, "2.2.2.2, 203.0.113.9");
        Assert.Equal(HttpStatusCode.TooManyRequests, await EntrarAsync(http, Web, "3.3.3.3, 203.0.113.9"));
    }

    [Fact]
    public void Una_IP_de_proxy_mal_escrita_impide_arrancar()
    {
        var ex = Assert.ThrowsAny<Exception>(() => Crear("10.0.0.0/8").CreateClient());
        Assert.Contains("IP de proxy no válida", ex.ToString(), StringComparison.Ordinal);
    }
}
