using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Competicion;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>Pago con tarjeta de los torneos por equipos (<c>/api/v1/competicion/equipos/pagos</c>).</summary>
public sealed class PagosEquiposApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    /// <summary>Clave inventada (24 bytes en base64), solo para los tests.</summary>
    private const string Clave = "MDEyMzQ1Njc4OWFiY2RlZmdoaWprbG1u";

    private HttpClient Cliente(AccesoClubApiTests.PagosFalsos falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IPagosEquiposRepository>(falso);
        s.AddSingleton<ICopaSinPagarRepository>(new SinPagarFalso());
        s.AddSingleton(new OpcionesPagoInscripcion
        {
            UrlRedsys = "https://sis-t.redsys.es:25443/sis/realizarPago", CodigoComercio = "999008881", Terminal = "001", Clave = Clave,
            UrlNotificacion = "https://api.ejemplo.test/notificacion", UrlWeb = "https://web.ejemplo.test/",
        });
    })).CreateClient();

    [Fact]
    public async Task La_cuota_de_un_equipo_sin_pagar_da_el_formulario_de_Redsys()
    {
        var falso = new AccesoClubApiTests.PagosFalsos();
        var r = await Cliente(falso).PostAsync(new Uri("/api/v1/competicion/equipos/pagos/equipos/10", UriKind.Relative), null);

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var json = JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("equipo", json.GetProperty("tipo").GetString());
        Assert.Equal(60m, json.GetProperty("importe").GetDecimal());
        Assert.Equal("https://sis-t.redsys.es:25443/sis/realizarPago", json.GetProperty("pago").GetProperty("url").GetString());
        Assert.Equal(["e10"], falso.Pedidos);
        Assert.Contains("no-store", r.Headers.CacheControl?.ToString() ?? "", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("equipos/11", HttpStatusCode.Conflict)]
    [InlineData("equipos/99", HttpStatusCode.NotFound)]
    [InlineData("preinscripciones/99", HttpStatusCode.NotFound)]
    [InlineData("preinscripciones/1", HttpStatusCode.Created)]
    public async Task Solo_se_cobra_lo_que_existe_y_no_esta_pagado(string ruta, HttpStatusCode esperado)
    {
        var r = await Cliente(new AccesoClubApiTests.PagosFalsos()).PostAsync(new Uri("/api/v1/competicion/equipos/pagos/" + ruta, UriKind.Relative), null);

        Assert.Equal(esperado, r.StatusCode);
        if (esperado == HttpStatusCode.Conflict)
        {
            Assert.Equal("ya-pagado", JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("motivo").GetString());
        }
    }

    [Fact]
    public async Task La_Copa_lista_los_equipos_y_cobra_los_marcados()
    {
        var falso = new AccesoClubApiTests.PagosFalsos();
        var cliente = Cliente(falso);
        // Sin la clave de la federación no se ven sus equipos ni si están pagados (norma del 22/12/2026).
        var publica = await cliente.GetAsync(new Uri("/api/v1/competicion/equipos/pagos/copa/28854?federacion=1", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, publica.StatusCode);
        Assert.Equal(0, JsonDocument.Parse(await publica.Content.ReadAsStringAsync()).RootElement.GetProperty("equipos").GetArrayLength());
        var mal = await cliente.PostAsJsonAsync(new Uri("/api/v1/competicion/equipos/pagos/copa/28854/federacion", UriKind.Relative), new { idFederacion = 1, clave = "OTRA" });
        Assert.Equal(HttpStatusCode.BadRequest, mal.StatusCode);

        var lista = await cliente.PostAsJsonAsync(new Uri("/api/v1/competicion/equipos/pagos/copa/28854/federacion", UriKind.Relative), new { idFederacion = 1, clave = "FED-MADRID" });
        Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
        var json = JsonDocument.Parse(await lista.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(2, json.GetProperty("equipos").GetArrayLength());
        Assert.True(json.GetProperty("equipos")[1].GetProperty("pagado").GetBoolean());
        Assert.Equal(0, json.GetProperty("eliminados").GetArrayLength());

        var sinClave = await cliente.PostAsJsonAsync(new Uri("/api/v1/competicion/equipos/pagos/copa/28854", UriKind.Relative), new { idFederacion = 1, equipos = new[] { 801 } });
        Assert.Equal(HttpStatusCode.BadRequest, sinClave.StatusCode);
        Assert.Empty(falso.Pedidos);
        var pago = await cliente.PostAsJsonAsync(new Uri("/api/v1/competicion/equipos/pagos/copa/28854", UriKind.Relative), new { idFederacion = 1, equipos = new[] { 801 }, clave = "FED-MADRID" });
        Assert.Equal(HttpStatusCode.Created, pago.StatusCode);
        Assert.Equal(["c801"], falso.Pedidos);

        var vacio = await cliente.PostAsJsonAsync(new Uri("/api/v1/competicion/equipos/pagos/copa/28854", UriKind.Relative), new { idFederacion = 1, equipos = Array.Empty<int>(), clave = "FED-MADRID" });
        Assert.Equal(HttpStatusCode.BadRequest, vacio.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri("/api/v1/competicion/equipos/pagos/copa/1", UriKind.Relative))).StatusCode);
    }

    private sealed class SinPagarFalso : ICopaSinPagarRepository
    {
        public Task<IReadOnlyList<EquipoSinPagarFila>> DelPedidoAsync(int pedido, bool eliminados, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EquipoSinPagarFila>>([]);

        public Task<IReadOnlyList<EquipoSinPagarFila>> EliminadosAsync(int idTorneo, int idFederacion, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EquipoSinPagarFila>>([]);

        public Task<DateTime?> FinInscripcionAsync(int idTorneo, CancellationToken ct) => Task.FromResult<DateTime?>(null);
    }

    private sealed class Extras : IInscripcionesEquiposRepository, IDocumentosPreinscripcion
    {
        public List<string> Documentos { get; } = [];

        public Task<InscripcionEquipoFila?> EquipoAsync(int id, CancellationToken ct) => Task.FromResult<InscripcionEquipoFila?>(
            new(id, 30153, "CTO. EQUIPOS", null, null, "COD-10", "M", "Los de prueba", null, null, 1, "CLUBES", null, false, []));

        public Task<bool> EliminarAsync(int id, DateTime ahora, CancellationToken ct) => Task.FromResult(false);

        public Task<ClubesPreinscritosDatos?> ClubesPreinscritosAsync(int idTorneo, CancellationToken ct) => Task.FromResult<ClubesPreinscritosDatos?>(null);

        public Task GuardarAsync(string nombre, byte[] contenido, CancellationToken ct)
        {
            Documentos.Add(nombre);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task El_equipo_y_la_Copa_se_pagan_por_transferencia_con_su_clave()
    {
        var falso = new AccesoClubApiTests.PagosFalsos();
        var extras = new Extras();
        var cliente = fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<IPagosEquiposRepository>(falso);
            s.AddSingleton<IInscripcionesEquiposRepository>(extras);
            s.AddSingleton<IDocumentosPreinscripcion>(extras);
            s.AddSingleton(new OpcionesPreinscripcion { Cuenta = "ES00 0000 0000 0000 0000 0000" });
        })).CreateClient();
        async Task<HttpStatusCode> Mandar(string ruta, params (string Campo, string Valor)[] campos)
        {
            using var f = new MultipartFormDataContent();
            foreach (var (campo, valor) in campos)
            {
                f.Add(new StringContent(valor), campo);
            }

            f.Add(new ByteArrayContent("%PDF-1.4 prueba"u8.ToArray()), "justificante", "pago.pdf");
            return (await cliente.PostAsync(new Uri("/api/v1/competicion/equipos/pagos/" + ruta, UriKind.Relative), f)).StatusCode;
        }

        var pendiente = JsonDocument.Parse(await cliente.GetStringAsync(new Uri("/api/v1/competicion/equipos/pagos/equipos/10", UriKind.Relative))).RootElement;
        Assert.Equal(("pendiente", "ES00 0000 0000 0000 0000 0000", "Los de prueba"),
            (pendiente.GetProperty("estado").GetString(), pendiente.GetProperty("cuenta").GetString(), pendiente.GetProperty("nombre").GetString()));

        Assert.Equal(HttpStatusCode.BadRequest, await Mandar("equipos/10/transferencia", ("codigo", "MAL")));
        Assert.Equal(HttpStatusCode.NotFound, await Mandar("equipos/99/transferencia", ("codigo", "COD-10")));
        Assert.Equal(HttpStatusCode.Conflict, await Mandar("equipos/11/transferencia", ("codigo", "COD-10")));
        Assert.Equal(HttpStatusCode.BadRequest, await Mandar("copa/28854/transferencia", ("federacion", "1"), ("equipos", "801"), ("clave", "MAL")));
        Assert.Empty(extras.Documentos);

        Assert.Equal(HttpStatusCode.Created, await Mandar("equipos/10/transferencia", ("codigo", "cod-10")));
        Assert.Equal(HttpStatusCode.Created, await Mandar("copa/28854/transferencia", ("federacion", "1"), ("equipos", "801"), ("clave", "FED-MADRID")));
        Assert.Equal(["t10", "t801"], falso.Pedidos);
        Assert.Equal(2, extras.Documentos.Count);
    }

    [Fact]
    public async Task Una_notificacion_sin_firma_del_comercio_se_rechaza()
    {
        var cliente = Cliente(new AccesoClubApiTests.PagosFalsos());
        var r = await cliente.PostAsync(new Uri("/api/v1/competicion/equipos/pagos/notificacion", UriKind.Relative), new FormUrlEncodedContent(
            new Dictionary<string, string> { ["Ds_SignatureVersion"] = "HMAC_SHA256_V1", ["Ds_MerchantParameters"] = "e30=", ["Ds_Signature"] = "mal" }));
        var c = await cliente.PostAsJsonAsync(new Uri("/api/v1/competicion/equipos/pagos/confirmacion", UriKind.Relative),
            new { versionFirma = "HMAC_SHA256_V1", parametros = "e30=", firma = "mal" });

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, c.StatusCode);
    }
}
