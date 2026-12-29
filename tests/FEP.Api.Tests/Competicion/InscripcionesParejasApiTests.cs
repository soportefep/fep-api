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
/// Eliminar la inscripción de una pareja (antes Camp_Parejas_ModInscripcion.asp + Camp_Parejas_ModInscripcionOK.asp):
/// hasta el cierre de la inscripción y solo con el código de inscripción de esa pareja.
/// </summary>
public sealed class InscripcionesParejasApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Base = "/api/v1/competicion/inscripciones/parejas/";
    private static readonly DateTime Ahora = new(2031, 5, 1, 11, 0, 0);

    private sealed class Falso : IInscripcionesParejasRepository, IReloj, IEnvioCorreo
    {
        public List<CorreoSaliente> Correos { get; } = [];

        /// <summary>El servidor de correo no acepta nada.</summary>
        public bool CorreoFalla { get; set; }

        public bool Configurado => true;

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Add(correo);
            return Task.FromResult(!CorreoFalla);
        }

        public Dictionary<int, InscripcionParejaFila> Parejas { get; } = new()
        {
            [401] = new(401, 7301, "Open Prueba", new DateTime(2031, 5, 20), Ahora.AddDays(3), "ABC-1234", ["ROSA PRUEBA", "TOMAS PRUEBA"]),
            [402] = new(402, 7301, "Open Prueba", new DateTime(2031, 5, 20), Ahora.AddDays(3), "XYZ-9876", ["ANA PRUEBA", "LUIS PRUEBA"]),
            [403] = new(403, 7302, "Cerrado Prueba", new DateTime(2031, 5, 8), Ahora.AddMinutes(-1), "CER-0001", ["SARA PRUEBA", "PABLO PRUEBA"]),
            [404] = new(404, 7301, "Open Prueba", new DateTime(2031, 5, 20), Ahora.AddDays(3), null, ["SIN CODIGO", ""]),
            [405] = new(405, 7303, "Menores Prueba", new DateTime(2031, 5, 20), Ahora.AddDays(3), "MEN-0005", ["EVA PRUEBA", "LEO PRUEBA"], "MENORES ",
                [new(700, "COACH ANTERIOR")]),
            [406] = new(406, 7303, "Menores Cerrado", new DateTime(2031, 5, 8), Ahora.AddMinutes(-1), "MEN-0006", ["EVA PRUEBA", "LEO PRUEBA"], "MENORES"),
            [407] = new(407, 7304, "Gratuito Prueba", new DateTime(2031, 5, 20), Ahora.AddDays(3), "GRA-0007", ["EVA PRUEBA", "LEO PRUEBA"], "MENORES",
                SinCodigo: true),
        };

        public List<string> Eliminadas { get; } = [];

        public CacheQueApunta Cache { get; } = new();

        public Task<InscripcionParejaFila?> ParejaAsync(int id, CancellationToken ct) => Task.FromResult(Parejas.GetValueOrDefault(id));

        public Task<bool> EliminarAsync(int id, DateTime ahora, CancellationToken ct)
        {
            Eliminadas.Add($"{id}:{ahora:yyyy-MM-dd HH:mm}");
            return Task.FromResult(Parejas.Remove(id));
        }

        public List<string> Coach { get; } = [];

        /// <summary>Solo 701 y 702 tienen la licencia de técnico renovada en 2031.</summary>
        public Task<bool> TecnicoAsync(int licencia, int anio, CancellationToken ct) => Task.FromResult(anio == 2031 && licencia is 701 or 702);

        public Task<bool> CambiarCoachAsync(int id, int coach, int coach2, DateTime ahora, CancellationToken ct)
        {
            Coach.Add($"{id}:{coach}:{coach2}:{ahora:yyyy-MM-dd HH:mm}");
            return Task.FromResult(Parejas.ContainsKey(id));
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

    private HttpClient Cliente(Falso falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IInscripcionesParejasRepository>(falso);
        s.AddSingleton<IReloj>(falso);
        s.AddSingleton(new IntentosCodigoInscripcion(falso));
        s.AddSingleton<IOutputCacheStore>(falso.Cache);
        s.AddSingleton<IEnvioCorreo>(falso);
        s.AddSingleton(new OpcionesPreinscripcion { EmailCompeticion = "competicion@ejemplo.test" });
    })).CreateClient();

    private static Task<HttpResponseMessage> Eliminar(HttpClient cliente, int id, string? codigo) =>
        cliente.PostAsJsonAsync(new Uri($"{Base}{id}/eliminar", UriKind.Relative), new { codigo });

    [Fact]
    public async Task Ensena_la_pareja_y_si_se_puede_eliminar_sin_el_codigo()
    {
        var cliente = Cliente(new Falso());

        var r = await cliente.GetAsync(new Uri(Base + "401", UriKind.Relative));
        var json = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.True(json.GetProperty("abierta").GetBoolean());
        Assert.Equal(7301, json.GetProperty("idTorneo").GetInt32());
        Assert.Equal(2, json.GetProperty("jugadores").GetArrayLength());
        Assert.DoesNotContain("ABC-1234", json.GetRawText(), StringComparison.Ordinal);

        var cerrada = await (await cliente.GetAsync(new Uri(Base + "403", UriKind.Relative))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(cerrada.GetProperty("abierta").GetBoolean());
        Assert.Equal(1, (await (await cliente.GetAsync(new Uri(Base + "404", UriKind.Relative))).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jugadores").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri(Base + "999", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task En_silla_o_con_0_euros_no_se_toca_ni_con_el_codigo_guardado()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        var pareja = await cliente.GetFromJsonAsync<JsonElement>(new Uri(Base + "407", UriKind.Relative));
        Assert.True(pareja.GetProperty("sinCodigo").GetBoolean());
        Assert.False((await cliente.GetFromJsonAsync<JsonElement>(new Uri(Base + "401", UriKind.Relative))).GetProperty("sinCodigo").GetBoolean());

        foreach (var r in new[]
        {
            await Eliminar(cliente, 407, "GRA-0007"),
            await cliente.PostAsJsonAsync(new Uri(Base + "407/coach", UriKind.Relative), new { codigo = "GRA-0007", coach = 701 }),
        })
        {
            Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
            var json = await r.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("llamar-fep", json.GetProperty("motivo").GetString());
            Assert.Contains("91 510 34 00", json.GetProperty("detail").GetString(), StringComparison.Ordinal);
        }
        Assert.Empty(falso.Eliminadas);
        Assert.Empty(falso.Coach);
    }

    [Fact]
    public async Task Con_el_codigo_de_la_pareja_se_elimina()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        Assert.Empty(falso.Cache.Etiquetas);
        var r = await Eliminar(cliente, 401, "  abc-1234 ");
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        Assert.Equal("401:2031-05-01 11:00", Assert.Single(falso.Eliminadas));
        Assert.Equal("inscritos", Assert.Single(falso.Cache.Etiquetas));   // la lista de inscritos deja de estar en caché
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri(Base + "401", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Eliminar(cliente, 401, "ABC-1234")).StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Al_eliminar_una_pagada_se_avisa_a_la_pareja_y_a_competicion_con_el_pedido(bool falla)
    {
        var falso = new Falso { CorreoFalla = falla };
        falso.Parejas[401] = falso.Parejas[401] with
        {
            Emails = ["rosa@ejemplo.test", "no-vale", "tomas@ejemplo.test"], Genero = "M", Categoria = "ABSOLUTO", Cuota = 23.5m, Pagada = true, Pedido = "123456",
        };
        var cliente = Cliente(falso);

        Assert.Equal(HttpStatusCode.Forbidden, (await Eliminar(cliente, 401, "OTRO")).StatusCode);
        Assert.Empty(falso.Correos);
        Assert.Equal(HttpStatusCode.NoContent, (await Eliminar(cliente, 401, "ABC-1234")).StatusCode);   // aunque el correo falle

        Assert.Equal(2, falso.Correos.Count);
        var (pareja, fep) = (falso.Correos[0], falso.Correos[1]);
        Assert.Equal(("rosa@ejemplo.test", "tomas@ejemplo.test", "competicion@ejemplo.test"), (pareja.Para, pareja.Copia, pareja.ResponderA));
        Assert.Equal("Inscripción eliminada: ROSA PRUEBA y TOMAS PRUEBA · Open Prueba", pareja.Asunto);
        Assert.Contains("Categoría: Absoluta masculina", pareja.Texto, StringComparison.Ordinal);
        Assert.Contains("Importe de la inscripción: 47,00 €", pareja.Texto, StringComparison.Ordinal);
        Assert.Contains("para devolver el importe", pareja.Texto, StringComparison.Ordinal);
        Assert.DoesNotContain("123456", pareja.Texto, StringComparison.Ordinal);
        Assert.Equal(("competicion@ejemplo.test", "rosa@ejemplo.test"), (fep.Para, fep.ResponderA));
        Assert.Contains("Pedido de Redsys: 123456", fep.Texto, StringComparison.Ordinal);
        Assert.Contains("hay que tramitar la devolución", fep.Texto, StringComparison.Ordinal);
        Assert.Contains(falla ? "no se le ha podido avisar" : "se le ha mandado otro aviso", fep.Texto, StringComparison.Ordinal);
        Assert.All(falso.Correos, c => Assert.DoesNotContain("ABC-1234", c.Texto, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sin_pago_ni_email_solo_se_avisa_a_competicion_y_no_se_habla_de_devolver()
    {
        var falso = new Falso();
        Assert.Equal(HttpStatusCode.NoContent, (await Eliminar(Cliente(falso), 401, "ABC-1234")).StatusCode);

        var fep = Assert.Single(falso.Correos);
        Assert.Equal("competicion@ejemplo.test", fep.Para);
        Assert.Contains("No consta un pago con tarjeta", fep.Texto, StringComparison.Ordinal);
        Assert.DoesNotContain("devolución", fep.Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_codigo_de_otra_pareja_no_sirve()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        // En el ASP, el código de cualquier inscripción abría cualquier otra.
        var r = await Eliminar(cliente, 402, "ABC-1234");
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Contains("no es el de la inscripción de esta pareja", await r.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Empty(falso.Eliminadas);
    }

    [Fact]
    public async Task Sin_codigo_o_sin_codigo_guardado_no_se_elimina()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        Assert.Equal(HttpStatusCode.BadRequest, (await Eliminar(cliente, 401, null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Eliminar(cliente, 401, "   ")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Eliminar(cliente, 404, "cualquiera")).StatusCode);
        Assert.Empty(falso.Eliminadas);
    }

    [Fact]
    public async Task Con_la_inscripcion_cerrada_no_se_elimina()
    {
        var falso = new Falso();
        var r = await Eliminar(Cliente(falso), 403, "CER-0001");

        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal("inscripcion-cerrada", (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("motivo").GetString());
        Assert.Empty(falso.Eliminadas);
    }

    private static Task<HttpResponseMessage> CambiarCoach(HttpClient cliente, int id, string? codigo, int? coach, int? coach2) =>
        cliente.PostAsJsonAsync(new Uri($"{Base}{id}/coach", UriKind.Relative), new { codigo, coach, coach2 });

    [Fact]
    public async Task En_menores_dice_los_coach_y_en_los_demas_no()
    {
        var cliente = Cliente(new Falso());

        var menores = await (await cliente.GetAsync(new Uri(Base + "405", UriKind.Relative))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(menores.GetProperty("menores").GetBoolean());
        Assert.Equal(700, Assert.Single(menores.GetProperty("coach").EnumerateArray()).GetProperty("licencia").GetInt32());

        var absoluto = await (await cliente.GetAsync(new Uri(Base + "401", UriKind.Relative))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(absoluto.GetProperty("menores").GetBoolean());
        Assert.False(absoluto.TryGetProperty("coach", out var coach) && coach.ValueKind != JsonValueKind.Null);
    }

    [Theory]
    [InlineData(701, 702, "405:701:702:2031-05-01 11:00")]
    [InlineData(700, 701, "405:700:701:2031-05-01 11:00")]   // quien ya estaba no se vuelve a comprobar
    [InlineData(null, 701, "405:701:0:2031-05-01 11:00")]
    [InlineData(null, null, "405:0:0:2031-05-01 11:00")]     // sin coach
    public async Task Con_el_codigo_se_cambian_los_coach(int? coach, int? coach2, string guardado)
    {
        var falso = new Falso();
        var r = await CambiarCoach(Cliente(falso), 405, " men-0005", coach, coach2);

        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        Assert.Equal(guardado, Assert.Single(falso.Coach));
        Assert.Equal("inscritos", Assert.Single(falso.Cache.Etiquetas));
        Assert.Empty(falso.Eliminadas);
    }

    [Theory]
    [InlineData(405, "MEN-0005", 701, 701, HttpStatusCode.BadRequest)]    // el mismo dos veces
    [InlineData(405, "MEN-0005", 799, null, HttpStatusCode.BadRequest)]   // sin licencia de técnico renovada
    [InlineData(405, "", 701, null, HttpStatusCode.BadRequest)]
    [InlineData(405, "ABC-1234", 701, null, HttpStatusCode.Forbidden)]    // el código de otra pareja
    [InlineData(406, "MEN-0006", 701, null, HttpStatusCode.Conflict)]     // inscripción cerrada
    [InlineData(401, "ABC-1234", 701, null, HttpStatusCode.BadRequest)]   // no es de menores
    [InlineData(999, "ABC-1234", 701, null, HttpStatusCode.NotFound)]
    public async Task Lo_que_no_vale_no_cambia_los_coach(int id, string codigo, int? coach, int? coach2, HttpStatusCode estado)
    {
        var falso = new Falso();

        Assert.Equal(estado, (await CambiarCoach(Cliente(falso), id, codigo, coach, coach2)).StatusCode);
        Assert.Empty(falso.Coach);
    }

    [Fact]
    public async Task Tras_cinco_codigos_equivocados_la_pareja_se_bloquea()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        for (var i = 0; i < IntentosClave.Maximo; i++)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Eliminar(cliente, 402, $"MALO-{i}")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Eliminar(cliente, 402, "XYZ-9876")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Eliminar(cliente, 401, "ABC-1234")).StatusCode);   // las demás parejas, no
        Assert.Equal("401:2031-05-01 11:00", Assert.Single(falso.Eliminadas));
    }
}
