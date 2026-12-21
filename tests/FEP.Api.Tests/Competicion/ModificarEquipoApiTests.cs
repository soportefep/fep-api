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
/// Modificar un equipo inscrito con su código (antes Camp_Equipos_Equipo_Modificar.asp + Camp_Equipos_Equipo_Intro.asp,
/// accion=modificar): todo se comprueba en el servidor, los jugadores que siguen no se tocan y el resguardo va por email.
/// </summary>
public sealed class ModificarEquipoApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Base = "/api/v1/competicion/inscripciones/equipos/";
    private const string Codigo = "601-M-1234";
    private static readonly DateTime Ahora = new(2031, 5, 1, 11, 0, 0);

    private static EquipoEdicionFila Equipo(int id, DateTime? fin = null, bool copa = false, bool otroProceso = false, string tecnicoCapitan = "N") =>
        new(id, 7401, "Cto. Equipos Prueba", fin ?? Ahora.AddDays(3), Codigo, "M", null, "Club de Pádel Ejemplo", null, 1, "CLUBES",
            copa, otroProceso, "N", tecnicoCapitan, "0901001", null, 77, "J", 500001, "CAPITAN PRUEBA", "600000000", "equipo@ejemplo.test",
            "Sin observaciones", [new(700001, "TECNICO PRUEBA")],
            [new(100001, "ANA", "UNO", null, "CAT40", 120m), new(100002, "LUIS", "DOS", null, "CAT45", 80m)],
            [new(3, 4, 4, 1920, 1986, "S", "S", "S")], "responsable@ejemplo.test");

    private static FichaJugadorFila Ficha(int licencia, string club = "0901001", string genero = "M") =>
        new(licencia, "NUEVO", "PRUEBA", licencia.ToString(System.Globalization.CultureInfo.InvariantCulture), "00000000T",
            new DateTime(1980, 1, 1), genero, "611111111", "nuevo@ejemplo.test", "ESP", "S", "N", "N", "N", 2031, "S", club, null, 9,
            false, null, false, false, null);

    private sealed class Falso : IModificacionEquiposRepository, FEP.Application.Licencias.ISolicitudClaveRepository, IEnvioCorreo, IReloj
    {
        public Dictionary<int, EquipoEdicionFila> Equipos { get; } = new()
        {
            [601] = Equipo(601),
            [602] = Equipo(602, fin: Ahora.AddMinutes(-1)),
            [603] = Equipo(603, copa: true),
            [604] = Equipo(604, otroProceso: true),
            [605] = Equipo(605, tecnicoCapitan: "S"),
            [606] = Equipo(606) with { Silla = true },
        };

        public List<LicenciaPersonaFila> Personas { get; } =
        [
            new(500001, "J", "CAPITAN PRUEBA", true, false),
            new(500002, "J", "CAPITAN CADUCADO", false, false),
            new(700001, "T", "TECNICO PRUEBA", true, true),
            new(700002, "T", "TECNICO SIN REGISTRO", true, false),
        ];

        public Dictionary<int, FichaJugadorFila> Fichas { get; } = new()
        {
            [100003] = Ficha(100003),
            [100004] = Ficha(100004, club: "0902002"),
            [100005] = Ficha(100005, genero: "F"),
            [100006] = Ficha(100006),
            [100007] = Ficha(100007),
        };

        public List<GuardadoEquipo> Guardados { get; } = [];

        public List<CorreoSaliente> Correos { get; } = [];

        /// <summary>Email de la licencia del capitán/a.</summary>
        public string? EmailCapitan { get; set; }

        public Task<FEP.Application.Licencias.FichaClaveFila?> FichaAsync(char tipo, int licencia, CancellationToken ct) =>
            Task.FromResult<FEP.Application.Licencias.FichaClaveFila?>(new(1, "CAPITAN", null, null, EmailCapitan));

        public Task<string> ClaveAsync(int idFicha, string nueva, CancellationToken ct) => throw new NotSupportedException();

        public CacheQueApunta Cache { get; } = new();

        public Task<EquipoEdicionFila?> EquipoAsync(int id, CancellationToken ct) => Task.FromResult(Equipos.GetValueOrDefault(id));

        public Task<IReadOnlyList<LicenciaPersonaFila>> LicenciasAsync(IReadOnlyCollection<int> licencias, int anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<LicenciaPersonaFila>>([.. Personas.Where(p => licencias.Contains(p.Licencia))]);

        public Task<IReadOnlyList<FichaJugadorFila>> JugadoresAsync(
            int idEquipo, int idTorneo, IReadOnlyCollection<int> licencias, int anio, bool silla, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<FichaJugadorFila>>(
                [.. licencias.Where(Fichas.ContainsKey).Select(l => silla ? Fichas[l] with { Puntos = 50m + (l % 10) } : Fichas[l])]);

        public Task<bool> GuardarAsync(GuardadoEquipo cambios, CancellationToken ct)
        {
            Guardados.Add(cambios);
            return Task.FromResult(Equipos.ContainsKey(cambios.Id));
        }

        /// <summary>Selecciones: en cuántos de los tres años ha tenido licencia por la federación cada uno.</summary>
        public Dictionary<int, int> AniosConLicencia { get; } = new() { [100001] = 3, [100003] = 1 };

        public List<int[]> AniosPedidos { get; } = [];

        public Task<IReadOnlyDictionary<int, int>> AniosLicenciaAsync(IReadOnlyCollection<int> licencias, int federacion, IReadOnlyList<int> anios, CancellationToken ct)
        {
            AniosPedidos.Add([.. licencias]);
            return Task.FromResult<IReadOnlyDictionary<int, int>>(AniosConLicencia.Where(a => licencias.Contains(a.Key)).ToDictionary());
        }

        public Task<IReadOnlyList<ClubCopaFila>> ClubesCopaAsync(int comunidad, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubCopaFila>>(comunidad == 9 ? [new("0901001", "Club de Pádel Ejemplo"), new("0901002", "Club Dos")] : []);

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

    private HttpClient Cliente(Falso falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IModificacionEquiposRepository>(falso);
        s.AddSingleton<IEnvioCorreo>(falso);
        s.AddSingleton<FEP.Application.Licencias.ISolicitudClaveRepository>(falso);
        s.AddSingleton<IReloj>(falso);
        s.AddSingleton(new IntentosCodigoEquipo(falso));
        s.AddSingleton<IOutputCacheStore>(falso.Cache);
    })).CreateClient();

    private static Task<HttpResponseMessage> Edicion(HttpClient c, int id, string? codigo) =>
        c.PostAsJsonAsync(new Uri($"{Base}{id}/edicion", UriKind.Relative), new { codigo });

    private static object Cambios(
        int[]? jugadores = null, int[]? tecnicos = null, int capitan = 500001, string tipo = "J", string email = "nuevo-equipo@ejemplo.test",
        bool soloComprobar = false, string codigo = Codigo) =>
        new
        {
            codigo, tipoLicenciaCapitan = tipo, licenciaCapitan = capitan, telefono = "+34 600 111 222", email,
            observaciones = "  Llegamos el viernes ", tecnicos = tecnicos ?? [700001], jugadores = jugadores ?? [100001, 100003, 100006],
            soloComprobar,
        };

    private static async Task<(HttpStatusCode Estado, JsonElement Json)> Modificar(HttpClient c, int id, object cambios)
    {
        var r = await c.PostAsJsonAsync(new Uri($"{Base}{id}/modificar", UriKind.Relative), cambios);
        return (r.StatusCode, await r.Content.ReadFromJsonAsync<JsonElement>());
    }

    [Fact]
    public async Task Con_el_codigo_ensena_los_datos_del_equipo_para_modificarlo_sin_el_codigo()
    {
        var r = await Edicion(Cliente(new Falso()), 601, " 601-m-1234 ");
        var json = await r.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("Club de Pádel Ejemplo - Equipo 1", json.GetProperty("nombre").GetString());
        Assert.Equal("Masculino", json.GetProperty("genero").GetString());
        Assert.Equal(500001, json.GetProperty("capitan").GetProperty("licencia").GetInt32());
        Assert.Equal("J", json.GetProperty("capitan").GetProperty("tipoLicencia").GetString());
        Assert.Equal("600000000", json.GetProperty("telefono").GetString());
        Assert.Equal("equipo@ejemplo.test", json.GetProperty("email").GetString());
        Assert.Equal("TECNICO PRUEBA", json.GetProperty("tecnicos")[0].GetProperty("nombre").GetString());
        Assert.Equal("ANA UNO", json.GetProperty("jugadores")[0].GetProperty("nombre").GetString());
        Assert.Equal((3, 4), (json.GetProperty("minJugadores").GetInt32(), json.GetProperty("maxJugadores").GetInt32()));
        Assert.DoesNotContain(Codigo, json.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("responsable@", json.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_el_codigo_correcto_o_fuera_de_plazo_no_se_ven_los_datos()
    {
        var c = Cliente(new Falso());

        Assert.Equal(HttpStatusCode.BadRequest, (await Edicion(c, 601, " ")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Edicion(c, 601, "OTRO")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Edicion(c, 999, Codigo)).StatusCode);
        foreach (var (id, motivo) in new[] { (602, "inscripcion-cerrada"), (603, "copa"), (604, "otro-proceso") })
        {
            var r = await Edicion(c, id, Codigo);
            Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
            Assert.Equal(motivo, (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("motivo").GetString());
        }
    }

    [Theory]
    [InlineData("capitan@ejemplo.test", 2)]
    [InlineData("NUEVO-EQUIPO@ejemplo.test", 1)]   // ya es el del equipo
    [InlineData("responsable@ejemplo.test", 1)]    // ya lo recibe en copia
    public async Task El_resguardo_con_el_codigo_llega_tambien_al_email_del_capitan(string email, int correos)
    {
        var falso = new Falso { EmailCapitan = email };
        await Modificar(Cliente(falso), 601, Cambios());

        Assert.Equal(correos, falso.Correos.Count);
        if (correos == 2)
        {
            Assert.Equal((email, null), (falso.Correos[1].Para, falso.Correos[1].Copia));
            Assert.Contains("601-M-1234", falso.Correos[1].Texto, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Guarda_altas_y_bajas_sin_tocar_a_los_que_siguen_y_manda_el_resguardo()
    {
        var falso = new Falso();
        var (estado, json) = await Modificar(Cliente(falso), 601, Cambios());

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.True(json.GetProperty("guardado").GetBoolean());
        Assert.True(json.GetProperty("correoEnviado").GetBoolean());
        var g = Assert.Single(falso.Guardados);
        Assert.Equal([100002], g.Quitar);
        Assert.Equal([100003, 100006], g.Nuevos.Select(n => n.Licencia));
        Assert.All(g.Nuevos, n => Assert.Equal(("CAT50", "M", 0m), (n.Categoria, n.Genero, n.Puntos)));
        Assert.Equal(("J", 500001, "CAPITAN PRUEBA"), (g.TipoLicenciaCapitan, g.LicenciaCapitan, g.Capitan));
        Assert.Equal(("+34 600 111 222", "nuevo-equipo@ejemplo.test", "Llegamos el viernes"), (g.Telefono, g.Email, g.Observaciones));
        Assert.Equal([700001, 0, 0, 0, 0], g.Tecnicos);
        Assert.True(g.PorClubes);
        Assert.Equal(4, g.JugadoresPuntuan);
        Assert.Equal(77, g.IdAcceso);
        Assert.Equal("inscritos", Assert.Single(falso.Cache.Etiquetas));

        // El jugador que sigue conserva sus puntos y su categoría.
        var ana = json.GetProperty("jugadores")[0];
        Assert.Equal((120m, "CAT40", false), (ana.GetProperty("puntos").GetDecimal(), ana.GetProperty("categoria").GetString(), ana.GetProperty("nuevo").GetBoolean()));

        var correo = Assert.Single(falso.Correos);
        Assert.Equal(("nuevo-equipo@ejemplo.test", "responsable@ejemplo.test"), (correo.Para, correo.Copia));
        Assert.Equal("Resguardo inscripción Equipo: Cto. Equipos Prueba", correo.Asunto);
        Assert.Contains("Código del equipo: 601-M-1234", correo.Texto, StringComparison.Ordinal);
        Assert.Contains("NUEVO PRUEBA 100003 (licencia 100003)", correo.Texto, StringComparison.Ordinal);
        Assert.Contains("TECNICO PRUEBA (licencia 700001)", correo.Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_silla_las_altas_van_con_la_licencia_de_silla_sus_puntos_y_sin_categoria_ni_club()
    {
        // Camp_Equipos_EquipoSilla_Modificar.asp: datoobssilla.asp no mira el club ni pone categoría; los puntos, del ranking de silla.
        var falso = new Falso();
        var cliente = Cliente(falso);

        var edicion = await (await Edicion(cliente, 606, Codigo)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(edicion.GetProperty("silla").GetBoolean());

        var (estado, json) = await Modificar(cliente, 606, Cambios(jugadores: [100001, 100004, 100006]));

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.True(json.GetProperty("guardado").GetBoolean());
        var g = Assert.Single(falso.Guardados);
        Assert.Equal([(100004, null, 54m), (100006, null, 56m)], g.Nuevos.Select(n => (n.Licencia, n.Categoria, n.Puntos)));
    }

    [Fact]
    public async Task Solo_comprobar_no_guarda_ni_manda_nada()
    {
        var falso = new Falso();
        var (_, json) = await Modificar(Cliente(falso), 601, Cambios(soloComprobar: true));

        Assert.False(json.GetProperty("guardado").GetBoolean());
        Assert.True(json.GetProperty("valido").GetBoolean());
        Assert.Empty(falso.Guardados);
        Assert.Empty(falso.Correos);
        Assert.Empty(falso.Cache.Etiquetas);
    }

    [Fact]
    public async Task Si_algo_no_vale_dice_que_y_no_guarda()
    {
        var falso = new Falso();
        var (_, json) = await Modificar(Cliente(falso), 601,
            Cambios(jugadores: [100001, 100004, 100005, 100099], tecnicos: [700002], capitan: 500002, email: "no-es-un-email"));

        Assert.False(json.GetProperty("guardado").GetBoolean());
        Assert.False(json.GetProperty("valido").GetBoolean());
        Assert.Equal("Licencia no renovada", json.GetProperty("capitan").GetProperty("error").GetString());
        Assert.Equal("No está inscrito en el Registro Nacional de Técnicos", json.GetProperty("tecnicos")[0].GetProperty("error").GetString());
        var errores = json.GetProperty("jugadores").EnumerateArray().Select(j => j.GetProperty("error").GetString()).ToList();
        Assert.Equal([null, "Club Competición distinto", "Error de género", "No existe esta licencia"], errores);
        Assert.Contains("Escribe un email de contacto válido.", json.GetProperty("errores").EnumerateArray().Select(e => e.GetString()));
        Assert.Empty(falso.Guardados);
        Assert.Empty(falso.Correos);
    }

    [Fact]
    public async Task Maximo_de_jugadores_repetidos_y_aviso_del_minimo()
    {
        var c = Cliente(new Falso());

        var (_, demasiados) = await Modificar(c, 601, Cambios(jugadores: [100001, 100002, 100003, 100006, 100007]));
        Assert.Contains("Como máximo 4 jugadores/as por equipo.", demasiados.GetProperty("errores").EnumerateArray().Select(e => e.GetString()));

        var (_, repetido) = await Modificar(c, 601, Cambios(jugadores: [100001, 100001], soloComprobar: true));
        Assert.Contains("Hay algún jugador/a repetido.", repetido.GetProperty("errores").EnumerateArray().Select(e => e.GetString()));

        var (_, pocos) = await Modificar(c, 601, Cambios(jugadores: [100001], soloComprobar: true));
        Assert.True(pocos.GetProperty("valido").GetBoolean());
        Assert.StartsWith("Para participar, el equipo tiene que tener al menos 3", pocos.GetProperty("avisos")[0].GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_el_torneo_pide_capitan_tecnico_su_licencia_es_de_tecnico()
    {
        var falso = new Falso();
        var (_, conJugador) = await Modificar(Cliente(falso), 605, Cambios(capitan: 500001, soloComprobar: true));
        Assert.Equal("No existe ningún técnico con este número", conJugador.GetProperty("capitan").GetProperty("error").GetString());

        var (_, conTecnico) = await Modificar(Cliente(falso), 605, Cambios(capitan: 700001, tipo: "J"));
        Assert.True(conTecnico.GetProperty("guardado").GetBoolean());
        Assert.Equal("T", Assert.Single(falso.Guardados).TipoLicenciaCapitan);
    }

    [Fact]
    public async Task Con_otro_codigo_no_se_modifica()
    {
        var falso = new Falso();
        var r = await Cliente(falso).PostAsJsonAsync(new Uri($"{Base}601/modificar", UriKind.Relative), Cambios(codigo: "502-M-9876"));

        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Empty(falso.Guardados);
    }
    private static EquipoEdicionFila Seleccion(int id) => Equipo(id) with
    {
        ClaseEquipos = "AUTONOMICA", Equipo = "9", Club = null, Federacion = "Federación de Prueba", ComunidadFederacion = 9, Modalidad = "SEL_ABS",
        Jugadores = [new(100001, "ANA", "UNO", null, "SEN", 0m, "Nacido_Comunidad"), new(100002, "LUIS", "DOS", null, "SEN", 0m, "Licencia_36_meses")],
    };

    [Fact]
    public async Task Una_seleccion_se_modifica_aqui_y_solo_se_comprueban_las_opciones_que_cambian()
    {
        var falso = new Falso();
        falso.Equipos[606] = Seleccion(606);
        var cliente = Cliente(falso);

        // Como Camp_Equipos_Selecciones_Modificar.asp: cada jugador/a con la opción que tiene guardada.
        var edicion = await (await Edicion(cliente, 606, Codigo)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(edicion.GetProperty("capitanEsTecnico").GetBoolean());
        Assert.Equal("31-30-29", edicion.GetProperty("seleccion").GetProperty("anios").GetString());
        Assert.Equal(["Nacido_Comunidad", "Licencia_36_meses"], edicion.GetProperty("jugadores").EnumerateArray().Select(j => j.GetProperty("opcion").GetString()));

        object Cambio(string opcion3) => new
        {
            codigo = Codigo, tipoLicenciaCapitan = "T", licenciaCapitan = 700001, telefono = "600111222", email = "equipo@ejemplo.test",
            tecnicos = Array.Empty<int>(), jugadores = new[] { 100001, 100002, 100003 },
            opciones = new[] { "Licencia_36_meses", "Licencia_36_meses", opcion3 },
        };

        // ANA pasa a «Licencia» (se mira: tiene los tres años); LUIS sigue igual (no se mira); 100003 es nuevo y solo tiene uno.
        var (_, mal) = await Modificar(cliente, 606, Cambio("Licencia_36_meses"));
        Assert.Equal([null, null, "Sin licencia en 31-30-29"], mal.GetProperty("jugadores").EnumerateArray().Select(j => j.GetProperty("error").GetString()));
        Assert.Equal([100001, 100003], Assert.Single(falso.AniosPedidos));
        Assert.Empty(falso.Guardados);

        var (estado, bien) = await Modificar(cliente, 606, Cambio("Nacido_Comunidad"));
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.True(bien.GetProperty("guardado").GetBoolean());
        var aviso = Assert.Single(bien.GetProperty("avisos").EnumerateArray().Select(a => a.GetString()!), a => a.Contains("DNI", StringComparison.Ordinal));
        Assert.StartsWith("NUEVO PRUEBA 100003", aviso, StringComparison.Ordinal);
        Assert.Equal(["Licencia_36_meses", "Licencia_36_meses", "Nacido_Comunidad"], Assert.Single(falso.Guardados).Selecciones!.Select(s => s.Opcion));
    }
    [Fact]
    public async Task Un_equipo_de_la_copa_se_modifica_aqui_con_su_club_categoria_y_nombre()
    {
        // Como Camp_Equipos_Copa_Modificar.asp: se puede cambiar el club (de los de la comunidad de su federación), la categoría y
        // el nombre. Sin federación (Grupo2) no se sabe de qué clubes puede ser: sigue sin poderse (603).
        var falso = new Falso();
        falso.Equipos[607] = Equipo(607, copa: true) with { NombreEquipo = "EQUIPO COPA", CopaDatos = new(9, 9, "0901001", 3) };
        var cliente = Cliente(falso);

        var edicion = await (await Edicion(cliente, 607, Codigo)).Content.ReadFromJsonAsync<JsonElement>();
        var copa = edicion.GetProperty("copa");
        Assert.Equal(("0901001", 3, "EQUIPO COPA"), (copa.GetProperty("club").GetString(), copa.GetProperty("categoria").GetInt32(), copa.GetProperty("nombreEquipo").GetString()));
        Assert.Equal(2, copa.GetProperty("clubes").GetArrayLength());

        var (estado, json) = await Modificar(cliente, 607, new
        {
            codigo = Codigo, tipoLicenciaCapitan = "J", licenciaCapitan = 500001, telefono = "600111222", email = "equipo@ejemplo.test",
            tecnicos = Array.Empty<int>(), jugadores = new[] { 100001, 100002 }, clubCopa = "0901002", categoriaCopa = 4, nombreEquipo = "Otro nombre",
        });

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.True(json.GetProperty("guardado").GetBoolean());
        var g = Assert.Single(falso.Guardados);
        Assert.Equal(new CopaGuardado("0901002", 9, 4, "OTRO NOMBRE"), g.Copa);
        Assert.Equal("0901002", g.Equipo);
        Assert.False(g.PorClubes);
    }
}
