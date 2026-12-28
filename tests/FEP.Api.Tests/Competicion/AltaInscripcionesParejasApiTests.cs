using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>
/// Inscripción de una pareja con pago por Redsys (antes Camp_Parejas.asp, Camp_Parejas_intro.asp y Camp_Parejas_TPV*.asp):
/// formulario, alta pendiente de pago y confirmación del pago solo con la firma del comercio.
/// </summary>
public sealed class AltaInscripcionesParejasApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Base = "/api/v1/competicion/inscripciones/parejas/";
    private static readonly DateTime Ahora = new(2031, 5, 1, 11, 0, 0);

    /// <summary>Clave inventada (24 bytes en base64), solo para los tests.</summary>
    private const string Clave = "MDEyMzQ1Njc4OWFiY2RlZmdoaWprbG1u";

    private sealed class Falso : IAltaInscripcionesRepository, IEnvioCorreo, IReloj
    {
        public bool Pagada { get; private set; }
        public List<CorreoSaliente> Correos { get; } = [];
        public CacheQueApunta Cache { get; } = new();

        public Task<TorneoAltaFila?> TorneoAsync(int idTorneo, CancellationToken ct) => Task.FromResult(idTorneo == 7400
            ? new TorneoAltaFila(7400, "Open Prueba", "S", 0, 2031, "PAREJAS", "ABSOLUTO", null, "N", Ahora.AddDays(5), "N", "N", 0, null, null)
            : idTorneo == 7402
            ? new TorneoAltaFila(7402, "Silla Prueba", "S", 0, 2031, "PAREJAS", "ABSOLUTO", "SILLA", "N", Ahora.AddDays(5), "N", "N", 0, null, null)
            : idTorneo == 7401
            ? new TorneoAltaFila(7401, "Premium Prueba", "S", 0, 2031, "PAREJAS", "MENORES", null, "N", Ahora.AddDays(5), "N", "N", 0, null, null)
            : null);

        public Task<IReadOnlyList<DesgloseAltaFila>> DesglosesAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DesgloseAltaFila>>(idTorneo == 7402 ? [new("X", "ABSOLUTO", 25m, 0, 0, 0, 0, 0, 0, "S", "S", "S", 0)] : [new("M", "ABSOLUTO", 25m, 0, 0, 0, 0, 0, 0, "S", "S", "S", 0), new("M", "ALEVIN", 19m, 0, 0, 0, 0, 0, 0, "S", "S", "S", 0, "S")]);

        public Task<JugadorAltaFila?> JugadorAsync(int licencia, int anio, CancellationToken ct, bool silla = false) => Task.FromResult(!silla ? null
            : new JugadorAltaFila(licencia, "Persona", "Inventada", null, new DateTime(1985, 6, 15), "00000001R", "M", 13, 28, "S", null, null, null, "S", "N", "N"));
        public Task<NombreTecnicoFila?> NombreTecnicoAsync(int licencia, int anio, CancellationToken ct) =>
            Task.FromResult(licencia == 777 ? new NombreTecnicoFila("Tina Prueba", true) : null);
        public Task<bool> TecnicoAsync(int licencia, int anio, CancellationToken ct) => Task.FromResult(false);
        public Task<bool> YaInscritoAsync(int idTorneo, int licencia, string genero, CancellationToken ct) => Task.FromResult(false);
        public Task<bool> YaInscritoMenoresAsync(int idTorneo, int licencia, string? categoria, CancellationToken ct) => Task.FromResult(false);
        public Task<bool> SancionadoAsync(int licencia, bool menores, CancellationToken ct, bool silla = false) => Task.FromResult(false);
        public Task AnotarMenoresAsync(int id, DateTime ahora, CancellationToken ct) => Task.CompletedTask;
        public Task<decimal> PuntosAsync(int licencia, int idFederacion, int tipoRanking, CancellationToken ct) => Task.FromResult(0m);

        public Task<InscripcionGuardada> GuardarAsync(NuevaInscripcionPareja p, CancellationToken ct) =>
            throw new InvalidOperationException("No debería guardarse nada en estos tests.");

        public Task<InscripcionGuardada?> GuardarSinPagoAsync(NuevaInscripcionPareja p, CancellationToken ct, string? genero = null, string? categoria = null) =>
            Task.FromResult<InscripcionGuardada?>(new(902, 78, "7402-902-1234"));

        public Task<IReadOnlyList<InscripcionPendienteFila>> PendientesAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<InscripcionPendienteFila>>([new(61, "M", "ALEVIN", "TYC", false, [2001, 2002], ["Hugo Menor", "Ivan Menor"])]);

        public Task<InscripcionGuardada?> PrepararPagoAsync(int id, decimal cuota, int sufijo, CancellationToken ct) =>
            Task.FromResult<InscripcionGuardada?>(new(id, 77, "7401-61-1234"));

        public Task<InscripcionPagoFila?> PorPedidoAsync(int pedido, CancellationToken ct) => Task.FromResult(pedido == 77
            ? new InscripcionPagoFila(901, 7400, "Open Prueba", "7400-901-1234", "M", "ABSOLUTO", ["Rosa Prueba", "Tomas Prueba"], ["rosa@ejemplo.test"], 25m, Pagada)
            : null);

        public Task<bool> MarcarPagadaAsync(int id, string respuesta, CancellationToken ct)
        {
            var antes = Pagada;
            Pagada = true;
            return Task.FromResult(!antes);
        }

        public Task AnotarRechazoAsync(int id, string respuesta, CancellationToken ct) => Task.CompletedTask;

        public bool Configurado => true;

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Add(correo);
            return Task.FromResult(true);
        }

        public DateTimeOffset AhoraUtc => new DateTimeOffset(Ahora, TimeSpan.FromHours(2)).ToUniversalTime();
        public DateTimeOffset AhoraMadrid => new(Ahora, TimeSpan.FromHours(2));
        public DateOnly HoyMadrid => DateOnly.FromDateTime(Ahora);
    }

    /// <summary>Caché de salida que no guarda nada y apunta qué etiquetas se borran.</summary>
    private sealed class CacheQueApunta : IOutputCacheStore
    {
        public List<string> Etiquetas { get; } = [];

        public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken)
        {
            Etiquetas.Add(tag);
            return ValueTask.CompletedTask;
        }

        public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => ValueTask.FromResult<byte[]?>(null);

        public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken) =>
            ValueTask.CompletedTask;
    }

    /// <summary>Copa por parejas: sin federaciones con clave, el torneo es de los normales.</summary>
    private sealed class CopaFalsa(params FederacionConClaveFila[] federaciones) : ICopaParejasRepository
    {
        public Task<IReadOnlyList<FederacionConClaveFila>> FederacionesAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<FederacionConClaveFila>>(federaciones);

        public Task<PendienteCopaFila?> PorCodigoAsync(int idTorneo, string codigo, CancellationToken ct) => Task.FromResult(codigo == "7400-901-1234"
            ? new PendienteCopaFila(901, "M", "ABSOLUTO", [1001, 1002], ["Rosa Prueba", "Tomas Prueba"], false, false) : null);

        public Task<IReadOnlyList<InscripcionPendienteFila>> PendientesAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<InscripcionPendienteFila>>(
                [new(901, "M", "ABSOLUTO", null, false, [1001, 1002], ["Rosa Prueba", "Tomas Prueba"], "Federación Prueba")]);

        public Task<InscripcionGuardada?> PrepararPagoAsync(int id, CancellationToken ct) =>
            Task.FromResult<InscripcionGuardada?>(new(id, 77, "7400-901-1234"));
    }

    [Fact]
    public async Task En_la_Copa_la_lista_de_parejas_sin_pagar_no_lleva_el_codigo_ni_las_licencias()
    {
        var cliente = Cliente(new Falso(), copa: new CopaFalsa(new FederacionConClaveFila(13, "Federación Prueba", "SECRETA1")));
        var lista = await cliente.GetStringAsync(new Uri($"{Base}torneos/7400/pendientes", UriKind.Relative));
        var p = Assert.Single(JsonDocument.Parse(lista).RootElement.EnumerateArray());
        Assert.Equal("Federación Prueba", p.GetProperty("federacion").GetString());
        Assert.DoesNotContain("1234", lista, StringComparison.Ordinal);
        Assert.DoesNotContain("1001", lista, StringComparison.Ordinal);

        using var pago = await cliente.PostAsync(new Uri($"{Base}torneos/7400/pendientes/901/pago", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.Created, pago.StatusCode);
    }

    [Fact]
    public async Task En_silla_queda_inscrita_sin_pago_y_se_refresca_la_lista()
    {
        var falso = new Falso();
        var jugador = new { licencia = 101113, dni = "00000001R", fechaNacimiento = "1985-06-15", clasificacionFuncional = 2, email = "pareja@ejemplo.test" };
        using var r = await Cliente(falso).PostAsJsonAsync(new Uri($"{Base}torneos/7402", UriKind.Relative),
            new { jugador1 = jugador, jugador2 = jugador with { licencia = 101114 }, aceptaPrivacidad = true });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var dto = JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;
        Assert.DoesNotContain("7402-902-1234", dto.GetRawText(), StringComparison.Ordinal);   // sin código: se elimina llamando
        Assert.True(!dto.TryGetProperty("pago", out var pago) || pago.ValueKind == JsonValueKind.Null);
        Assert.NotEmpty(falso.Cache.Etiquetas);
    }

    [Fact]
    public async Task En_la_Copa_se_paga_con_el_codigo_y_la_clave_no_sale_nunca()
    {
        var copa = new CopaFalsa(new FederacionConClaveFila(13, "Federación Prueba", "SECRETA1"));
        var cliente = Cliente(new Falso(), copa: copa);
        var formulario = await cliente.GetStringAsync(new Uri($"{Base}torneos/7400/formulario", UriKind.Relative));
        Assert.Equal(13, JsonDocument.Parse(formulario).RootElement.GetProperty("federaciones")[0].GetProperty("id").GetInt32());
        Assert.DoesNotContain("SECRETA1", formulario, StringComparison.Ordinal);

        using var bien = await cliente.PostAsJsonAsync(new Uri($"{Base}torneos/7400/pago", UriKind.Relative), new { codigo = "7400-901-1234" });
        Assert.Equal(HttpStatusCode.Created, bien.StatusCode);
        Assert.Equal(50m, JsonDocument.Parse(await bien.Content.ReadAsStringAsync()).RootElement.GetProperty("importe").GetDecimal());

        using var mal = await cliente.PostAsJsonAsync(new Uri($"{Base}torneos/7400/pago", UriKind.Relative), new { codigo = "7400-901-9999" });
        Assert.Equal(HttpStatusCode.NotFound, mal.StatusCode);
    }

    private HttpClient Cliente(Falso falso, bool conPago = true, CopaFalsa? copa = null) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IAltaInscripcionesRepository>(falso);
        s.AddSingleton<IEnvioCorreo>(falso);
        s.AddSingleton<ICopaParejasRepository>(copa ?? new CopaFalsa());
        s.AddSingleton<IReloj>(falso);
        s.AddSingleton<IOutputCacheStore>(falso.Cache);
        s.AddSingleton(conPago
            ? new OpcionesPagoInscripcion
            {
                UrlRedsys = "https://sis-t.redsys.es:25443/sis/realizarPago", CodigoComercio = "999008881", Terminal = "001", Clave = Clave,
                UrlNotificacion = "https://api.ejemplo.test/notificacion", UrlWeb = "https://web.ejemplo.test/",
            }
            : new OpcionesPagoInscripcion());
    })).CreateClient();

    private static Dictionary<string, string> Respuesta(string clave = Clave)
    {
        var parametros = FirmaRedsys.Parametros(new Dictionary<string, string>
        {
            ["Ds_Order"] = "0077", ["Ds_Response"] = "0000", ["Ds_Amount"] = "5000", ["Ds_MerchantCode"] = "999008881",
        });
        return new()
        {
            ["Ds_SignatureVersion"] = FirmaRedsys.Version,
            ["Ds_MerchantParameters"] = parametros,
            ["Ds_Signature"] = FirmaRedsys.Firmar(clave, "0077", parametros).Replace('+', '-').Replace('/', '_'),
        };
    }

    [Fact]
    public async Task El_nombre_de_una_licencia_solo_con_la_inscripcion_abierta()
    {
        var cliente = Cliente(new Falso());
        using var r = await cliente.GetAsync(new Uri($"{Base}torneos/7400/licencias/777?tecnico=true", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("Tina Prueba", JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("nombre").GetString());

        using var no = await cliente.GetAsync(new Uri($"{Base}torneos/1/licencias/777?tecnico=true", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, no.StatusCode);
    }

    [Fact]
    public async Task El_formulario_dice_si_esta_abierta_y_sin_pasarela_no()
    {
        var falso = new Falso();
        using var r = await Cliente(falso).GetAsync(new Uri($"{Base}torneos/7400/formulario", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var json = JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("abierta").GetBoolean());
        Assert.Equal(25m, json.GetProperty("cuotas")[0].GetProperty("cuota").GetDecimal());

        using var sinPago = await Cliente(falso, conPago: false).GetAsync(new Uri($"{Base}torneos/7400/formulario", UriKind.Relative));
        Assert.Equal("sin-pago", JsonDocument.Parse(await sinPago.Content.ReadAsStringAsync()).RootElement.GetProperty("motivo").GetString());

        using var noExiste = await Cliente(falso).GetAsync(new Uri($"{Base}torneos/1/formulario", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, noExiste.StatusCode);
    }

    [Fact]
    public async Task Inscribirse_sin_pasarela_es_409_con_motivo_y_con_datos_mal_400()
    {
        var falso = new Falso();
        var pareja = new
        {
            jugador1 = new { licencia = 1001, dni = "12345678Z", fechaNacimiento = "1990-05-03", email = "rosa@ejemplo.test" },
            jugador2 = new { licencia = 1002, dni = "X1234567L", fechaNacimiento = "1992-01-09", email = "bea@ejemplo.test" },
            aceptaPrivacidad = true,
        };
        using var sinPago = await Cliente(falso, conPago: false).PostAsJsonAsync(new Uri($"{Base}torneos/7400", UriKind.Relative), pareja);
        Assert.Equal(HttpStatusCode.Conflict, sinPago.StatusCode);
        Assert.Equal("sin-pago", JsonDocument.Parse(await sinPago.Content.ReadAsStringAsync()).RootElement.GetProperty("motivo").GetString());

        // Las licencias no existen en el falso: no se guarda nada y se dice por qué.
        using var mal = await Cliente(falso).PostAsJsonAsync(new Uri($"{Base}torneos/7400", UriKind.Relative), pareja);
        Assert.Equal(HttpStatusCode.BadRequest, mal.StatusCode);
        Assert.Contains("licencia", await mal.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Las_parejas_pendientes_de_un_premium_de_menores_se_ven_y_se_pagan()
    {
        var cliente = Cliente(new Falso());
        var lista = await cliente.GetFromJsonAsync<JsonElement>(new Uri($"{Base}torneos/7401/pendientes", UriKind.Relative));
        Assert.Equal((61, 38m), (lista[0].GetProperty("idInscripcion").GetInt32(), lista[0].GetProperty("importe").GetDecimal()));
        Assert.Equal(0, (await cliente.GetFromJsonAsync<JsonElement>(new Uri($"{Base}torneos/7400/pendientes", UriKind.Relative))).GetArrayLength());
        using var noExiste = await cliente.GetAsync(new Uri($"{Base}torneos/1/pendientes", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, noExiste.StatusCode);

        using var pago = await cliente.PostAsync(new Uri($"{Base}torneos/7401/pendientes/61/pago", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.Created, pago.StatusCode);
        Assert.Contains("redsys", (await pago.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("pago").GetProperty("url").GetString(), StringComparison.Ordinal);
        using var otra = await cliente.PostAsync(new Uri($"{Base}torneos/7401/pendientes/99/pago", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.NotFound, otra.StatusCode);
        using var sinPago = await Cliente(new Falso(), conPago: false).PostAsync(new Uri($"{Base}torneos/7401/pendientes/61/pago", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.Conflict, sinPago.StatusCode);
    }

    [Fact]
    public async Task La_notificacion_de_Redsys_solo_vale_con_la_firma_del_comercio()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        using var falsa = await cliente.PostAsync(new Uri($"{Base}pago/notificacion", UriKind.Relative),
            new FormUrlEncodedContent(Respuesta("YWJjZGVmZ2hpamtsbW5vcHFyc3R1dnd4")));
        Assert.Equal(HttpStatusCode.BadRequest, falsa.StatusCode);
        Assert.False(falso.Pagada);
        Assert.Empty(falso.Cache.Etiquetas);

        using var buena = await cliente.PostAsync(new Uri($"{Base}pago/notificacion", UriKind.Relative), new FormUrlEncodedContent(Respuesta()));
        Assert.Equal(HttpStatusCode.OK, buena.StatusCode);
        Assert.True(falso.Pagada);
        Assert.Single(falso.Correos);
        Assert.NotEmpty(falso.Cache.Etiquetas);

        // La vuelta del navegador con la misma respuesta: pagada, con su código, y sin repetir el email.
        var vuelta = Respuesta();
        using var confirmacion = await cliente.PostAsJsonAsync(new Uri($"{Base}pago/confirmacion", UriKind.Relative), new
        {
            versionFirma = vuelta["Ds_SignatureVersion"], parametros = vuelta["Ds_MerchantParameters"], firma = vuelta["Ds_Signature"],
        });
        Assert.Equal(HttpStatusCode.OK, confirmacion.StatusCode);
        var json = JsonDocument.Parse(await confirmacion.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("pagada").GetBoolean());
        Assert.Equal("7400-901-1234", json.GetProperty("codigo").GetString());
        Assert.Single(falso.Correos);
    }
}
