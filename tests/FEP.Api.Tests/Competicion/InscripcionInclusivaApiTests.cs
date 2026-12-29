using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>Inscripción en un torneo inclusivo (antes Camp_Parejas_Inclusivo.asp y Camp_Parejas_Inclusivo_intro.asp).</summary>
public sealed class InscripcionInclusivaApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Base = "/api/v1/competicion/inscripciones/inclusivo/torneos/";
    private static readonly DateTime Ahora = new(2031, 5, 1, 11, 0, 0);

    private sealed class Falso : IInscripcionInclusivaRepository, IAltaInscripcionesRepository, IEnvioCorreo, IReloj
    {
        public List<NuevaInscripcionInclusiva> Guardadas { get; } = [];
        public List<CorreoSaliente> Correos { get; } = [];
        public List<FichaInclusivaFila> Fichas { get; } =
        [
            new(11, "00000009-D", "Rosa", "Prueba", null, new DateTime(1990, 2, 1), 5001),
            new(12, "00000014Z", "Sin", "Licencia", null, new DateTime(1991, 3, 2), 0),
        ];
        public HashSet<int> Primeros { get; } = [];
        public HashSet<int> Sancionados { get; } = [];

        private static TorneoAltaFila T(int id, string? circuito, int dias) =>
            new(id, "Inclusivo Prueba", "S", 0, 2031, "PAREJAS", "ABSOLUTO", circuito, "N", Ahora.AddDays(dias), "N", "N", 0, null, null);

        public Task<TorneoAltaFila?> TorneoAsync(int idTorneo, CancellationToken ct) => Task.FromResult(idTorneo switch
        {
            7500 => T(7500, "INCLUSIVO", 5),
            7501 => T(7501, "INCLUSIVO", -1),
            7502 => T(7502, null, 5),
            _ => null,
        });

        public Task<IReadOnlyList<DesgloseAltaFila>> DesglosesAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DesgloseAltaFila>>([new("X", "ABSOLUTO", 0m, 0, 0, 0, 0, 0, 0, "S", "S", "S", 0)]);

        public Task<JugadorAltaFila?> JugadorAsync(int licencia, int anio, CancellationToken ct, bool silla = false) => Task.FromResult(licencia == 6001 && anio == 2031
            ? new JugadorAltaFila(6001, "Tomas", "Federado", null, new DateTime(1985, 6, 15), "00000001R", "M", 13, 28, "S", "28001", 13, 28, "S", "N", "N")
            : null);

        public Task<IReadOnlyList<ComunidadInclusivoDto>> ComunidadesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ComunidadInclusivoDto>>([new(13, "Madrid")]);

        public Task<IReadOnlyList<FichaInclusivaFila>> FichasAsync(string dni, string nombre, string apellido1, string? apellido2, DateOnly fechaNacimiento, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<FichaInclusivaFila>>([.. Fichas.Where(f => f.Dni!.Replace("-", "", StringComparison.Ordinal) == dni
                || (f.Nombre == nombre && f.Apellido1 == apellido1 && DateOnly.FromDateTime(f.FechaNac!.Value) == fechaNacimiento))]);

        public Task<bool> EntreLosPrimerosAsync(int licencia, CancellationToken ct) => Task.FromResult(Primeros.Contains(licencia));

        public Task<bool> YaInscritoAsync(int idTorneo, int licencia, string genero, CancellationToken ct) => Task.FromResult(Guardadas.Exists(g => g.Licencia == licencia));

        public Task<InscripcionInclusivaGuardada> GuardarAsync(NuevaInscripcionInclusiva n, CancellationToken ct)
        {
            Guardadas.Add(n);
            return Task.FromResult(new InscripcionInclusivaGuardada(901, "7500-901-1234"));
        }

        public bool Configurado => true;

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Add(correo);
            return Task.FromResult(true);
        }

        public Task<bool> TecnicoAsync(int licencia, int anio, CancellationToken ct) => Task.FromResult(false);
        public Task<NombreTecnicoFila?> NombreTecnicoAsync(int licencia, int anio, CancellationToken ct) => Task.FromResult<NombreTecnicoFila?>(null);
        public Task<bool> YaInscritoMenoresAsync(int idTorneo, int licencia, string? categoria, CancellationToken ct) => Task.FromResult(false);
        public Task<bool> SancionadoAsync(int licencia, CancellationToken ct, bool silla = false) => Task.FromResult(Sancionados.Contains(licencia));
        public Task<decimal> PuntosAsync(int licencia, int idFederacion, int tipoRanking, CancellationToken ct) => Task.FromResult(0m);
        public Task<InscripcionGuardada> GuardarAsync(NuevaInscripcionPareja p, CancellationToken ct) => throw new NotSupportedException();
        public Task<InscripcionGuardada?> GuardarSinPagoAsync(NuevaInscripcionPareja p, CancellationToken ct, string? genero = null, string? categoria = null) => throw new NotSupportedException();
        public Task<IReadOnlyList<InscripcionPendienteFila>> PendientesAsync(int idTorneo, CancellationToken ct) => throw new NotSupportedException();
        public Task<InscripcionGuardada?> PrepararPagoAsync(int id, decimal cuota, int sufijo, CancellationToken ct) => throw new NotSupportedException();
        public Task<InscripcionPagoFila?> PorPedidoAsync(int pedido, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> MarcarPagadaAsync(int id, string respuesta, CancellationToken ct) => throw new NotSupportedException();
        public Task AnotarMenoresAsync(int id, DateTime ahora, CancellationToken ct) => throw new NotSupportedException();
        public Task AnotarRechazoAsync(int id, string respuesta, CancellationToken ct) => throw new NotSupportedException();

        public DateTimeOffset AhoraUtc => new DateTimeOffset(Ahora, TimeSpan.FromHours(2)).ToUniversalTime();
        public DateTimeOffset AhoraMadrid => new(Ahora, TimeSpan.FromHours(2));
        public DateOnly HoyMadrid => DateOnly.FromDateTime(Ahora);
    }

    private HttpClient Cliente(Falso falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IInscripcionInclusivaRepository>(falso);
        s.AddSingleton<IAltaInscripcionesRepository>(falso);
        s.AddSingleton<IEnvioCorreo>(falso);
        s.AddSingleton<IReloj>(falso);
    })).CreateClient();

    private static async Task<(HttpStatusCode Estado, JsonElement Json)> Inscribir(HttpClient cliente, object datos, int torneo = 7500)
    {
        var r = await cliente.PostAsJsonAsync(new Uri(Base + torneo, UriKind.Relative), datos);
        return (r.StatusCode, await r.Content.ReadFromJsonAsync<JsonElement>());
    }

    private static object EnSilla(string dni, string fecha = "1995-04-03", string nombre = "Nueva", string? email = null, int comunidad = 13, string? genero = "F") =>
        new { tipo = "silla", dni, fechaNacimiento = fecha, nombre, apellido1 = "Prueba", genero, idComunidad = comunidad, email, aceptaPrivacidad = true };

    private static string Detalle(JsonElement json) => json.GetProperty("detail").GetString()!;

    [Fact]
    public async Task El_formulario_dice_si_se_puede_inscribir_y_trae_las_comunidades()
    {
        var cliente = Cliente(new Falso());
        var abierto = await cliente.GetFromJsonAsync<JsonElement>(new Uri(Base + "7500/formulario", UriKind.Relative));
        Assert.True(abierto.GetProperty("abierta").GetBoolean());
        Assert.Equal("Madrid", abierto.GetProperty("comunidades")[0].GetProperty("nombre").GetString());
        Assert.Equal("cerrada", (await cliente.GetFromJsonAsync<JsonElement>(new Uri(Base + "7501/formulario", UriKind.Relative))).GetProperty("motivo").GetString());
        Assert.Equal("no-inclusivo", (await cliente.GetFromJsonAsync<JsonElement>(new Uri(Base + "7502/formulario", UriKind.Relative))).GetProperty("motivo").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri(Base + "7599/formulario", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task En_silla_sin_ficha_se_crean_la_ficha_y_la_licencia_y_se_manda_el_resguardo()
    {
        var falso = new Falso();
        var (estado, json) = await Inscribir(Cliente(falso), EnSilla("0000 0023-t", email: "nueva@ejemplo.test"));

        Assert.Equal(HttpStatusCode.Created, estado);
        Assert.Equal((901, true, true, "Nueva Prueba"), (json.GetProperty("idInscripcion").GetInt32(), json.GetProperty("licenciaNueva").GetBoolean(),
            json.GetProperty("resguardo").GetBoolean(), json.GetProperty("jugador").GetString()));
        var g = Assert.Single(falso.Guardadas);
        Assert.Equal((true, 0, "00000023T", "ABSOLUTO"), (g.Silla, g.Licencia, g.Dni, g.Categoria));
        Assert.Equal(new AltaLicenciaInclusiva(null, 2031, 13, "F", false), g.Alta);
        // Sin código en la respuesta ni en el email: se elimina llamando.
        var texto = Assert.Single(falso.Correos).Texto;
        Assert.Contains("llama a la federación: 91 510 34 00", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("7500-901-1234", texto + json.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("ódigo", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("eliminar-inscripcion", texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_silla_con_ficha_se_usa_su_licencia_aunque_el_dni_este_escrito_de_otra_manera_y_solo_una_vez()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        var (mal, fecha) = await Inscribir(cliente, EnSilla("00000009D"));
        Assert.Equal(HttpStatusCode.BadRequest, mal);
        Assert.Contains("fecha de nacimiento", Detalle(fecha), StringComparison.Ordinal);
        Assert.DoesNotContain("Rosa", fecha.GetRawText(), StringComparison.Ordinal);

        var (bien, json) = await Inscribir(cliente, EnSilla("00000009D", "1990-02-01"));
        Assert.Equal((HttpStatusCode.Created, false, "Rosa Prueba"), (bien, json.GetProperty("licenciaNueva").GetBoolean(), json.GetProperty("jugador").GetString()));
        Assert.Equal((5001, (AltaLicenciaInclusiva?)null), (falso.Guardadas[0].Licencia, falso.Guardadas[0].Alta));

        var (otra, repe) = await Inscribir(cliente, EnSilla("00000009D", "1990-02-01"));
        Assert.Equal(HttpStatusCode.BadRequest, otra);
        Assert.Contains("Ya está inscrito", Detalle(repe), StringComparison.Ordinal);
        Assert.Single(falso.Guardadas);
    }

    [Fact]
    public async Task En_silla_con_ficha_y_sin_licencia_solo_se_crea_la_licencia()
    {
        var falso = new Falso();
        Assert.Equal(HttpStatusCode.Created, (await Inscribir(Cliente(falso), EnSilla("00000014Z", "1991-03-02"))).Estado);
        Assert.Equal(12, Assert.Single(falso.Guardadas).Alta?.IdFicha);
    }

    [Fact]
    public async Task En_silla_faltan_datos_o_ya_hay_una_ficha_con_otro_dni()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        foreach (var (datos, texto) in new[]
        {
            (EnSilla("00000023A"), "no es correcto"), (EnSilla("00000023T", comunidad: 99), "comunidad"), (EnSilla("00000023T", genero: null), "género"),
            (EnSilla("00000023T", "1990-02-01", "Rosa"), "otro DNI"), (EnSilla("00000023T", email: "mal"), "email"),
            (new { tipo = "otro", aceptaPrivacidad = true }, "Elige"),
        })
        {
            var (estado, json) = await Inscribir(cliente, datos);
            Assert.Equal(HttpStatusCode.BadRequest, estado);
            Assert.Contains(texto, Detalle(json), StringComparison.Ordinal);
        }
        Assert.Empty(falso.Guardadas);
    }

    [Fact]
    public async Task Un_federado_con_su_licencia_su_dni_y_su_fecha_que_no_este_entre_los_primeros_del_ranking()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        object Datos(int licencia = 6001, string dni = "00000001r", string fecha = "1985-06-15") =>
            new { tipo = "federado", licencia, dni, fechaNacimiento = fecha, aceptaPrivacidad = true };

        Assert.Contains("licencia", Detalle((await Inscribir(cliente, Datos(1))).Json), StringComparison.Ordinal);
        Assert.Contains("DNI no coincide", Detalle((await Inscribir(cliente, Datos(dni: "00000002W"))).Json), StringComparison.Ordinal);
        Assert.Contains("fecha", Detalle((await Inscribir(cliente, Datos(fecha: "1985-06-16"))).Json), StringComparison.Ordinal);
        falso.Primeros.Add(6001);
        Assert.Contains("ranking", Detalle((await Inscribir(cliente, Datos())).Json), StringComparison.Ordinal);
        falso.Primeros.Clear();
        Assert.Empty(falso.Guardadas);

        Assert.Equal(HttpStatusCode.Created, (await Inscribir(cliente, Datos())).Estado);
        Assert.Equal((false, 6001), (falso.Guardadas[0].Silla, falso.Guardadas[0].Licencia));
    }

    [Fact]
    public async Task Con_una_inhabilitacion_nacional_no_se_inscribe_ni_federado_ni_en_silla_aunque_no_tenga_licencia()
    {
        var falso = new Falso();
        falso.Sancionados.Add(6001);
        falso.Fichas.Add(new(13, "00000023T", "Nueva", "Prueba", null, new DateTime(1995, 4, 3), 0, Sancionada: true));
        var cliente = Cliente(falso);
        foreach (var datos in new[] { EnSilla("00000023T"), new { tipo = "federado", licencia = 6001, dni = "00000001R", fechaNacimiento = "1985-06-15", aceptaPrivacidad = true } })
        {
            var (estado, json) = await Inscribir(cliente, datos);
            Assert.Equal(HttpStatusCode.BadRequest, estado);
            Assert.Contains("Tiene una incidencia en un torneo anterior", Detalle(json), StringComparison.Ordinal);
        }
        Assert.Empty(falso.Guardadas);
    }

    [Fact]
    public async Task Cerrado_o_de_otro_circuito_no_se_inscribe()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        Assert.Equal((HttpStatusCode.Conflict, "cerrada"), (await Inscribir(cliente, EnSilla("00000023T"), 7501)) is var (e, j) ? (e, j.GetProperty("motivo").GetString()) : default);
        Assert.Equal(HttpStatusCode.Conflict, (await Inscribir(cliente, EnSilla("00000023T"), 7502)).Estado);
        Assert.Equal(HttpStatusCode.NotFound, (await Inscribir(cliente, EnSilla("00000023T"), 7599)).Estado);
        Assert.Empty(falso.Guardadas);
    }
}
