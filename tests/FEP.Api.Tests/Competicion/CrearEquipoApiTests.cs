using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Application.Licencias;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>
/// Crear un equipo con la clave del club (antes Camp_Equipos_Nuevo.asp + Camp_Equipos_Equipo.asp +
/// Camp_Equipos_Equipo_Intro.asp, accion=crear).
/// </summary>
public sealed class CrearEquipoApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Ruta = "/api/v1/competicion/inscripciones/equipos/nuevo/7401";
    private const string Clave = "CLUB-1122031-123456";
    private static readonly DateTime Ahora = new(2031, 5, 1, 11, 0, 0);

    private sealed class Falso : IModificacionEquiposRepository, ICreacionEquiposRepository, IAccesoClubRepository, ISolicitudClaveRepository,
        IEnvioCorreo, IReloj, IOutputCacheStore
    {
        public TorneoEquipoNuevoFila Torneo { get; set; } = new(
            "Cto. Equipos Prueba", Ahora.AddDays(3), "CLUBES", false, false, "N", "N", "0901001", "Club de Pádel Ejemplo", null, null,
            "00000009X", "responsable@ejemplo.test",
            [new("M", new(3, 4, 3, null, null, "S", "S", "S")), new("F", new(2, 8, 2, null, null, "S", "S", "S")), new("Z", new(1, 1, 1, null, null, "S", "S", "S"))]);

        public List<EquipoNuevo> Creados { get; } = [];
        public List<CorreoSaliente> Correos { get; } = [];
        public List<string> Etiquetas { get; } = [];
        public bool Ocupado { get; set; }

        public Task<TorneoEquipoNuevoFila?> TorneoAsync(int idTorneo, int idAcceso, CancellationToken ct) =>
            Task.FromResult((idTorneo, idAcceso) == (7401, 77) ? Torneo : null);

        public Task<EquipoCreadoFila?> CrearAsync(EquipoNuevo equipo, CancellationToken ct)
        {
            if (Ocupado)
            {
                return Task.FromResult<EquipoCreadoFila?>(null);
            }
            Creados.Add(equipo);
            return Task.FromResult<EquipoCreadoFila?>(new(900, CreacionEquipo.Codigo(900, equipo.Datos.Genero, equipo.Aleatorio), 2));
        }

        public Task<PreinscripcionesTorneo?> PreinscripcionesAsync(int idTorneo, CancellationToken ct) => Task.FromResult(idTorneo == 7401
            ? new PreinscripcionesTorneo("Cto. Equipos Prueba", "S", Ahora.AddDays(30), Torneo.FinInscripcion, [new(76, "Otro Club", "CLUB-OTRA"), new(77, "Club de Pádel Ejemplo", Clave)])
            : null);

        public Task<IReadOnlyList<InscripcionEquipoFila>> EquiposAsync(int idTorneo, int idAcceso, CancellationToken ct) => throw new NotSupportedException();

        public Task<EquipoEdicionFila?> EquipoAsync(int id, CancellationToken ct) => throw new NotSupportedException();

        public Task<bool> GuardarAsync(GuardadoEquipo cambios, CancellationToken ct) => throw new NotSupportedException();

        /// <summary>Selecciones: en cuántos de los tres años ha tenido licencia por la federación cada uno.</summary>
        public Dictionary<int, int> AniosConLicencia { get; } = new() { [100001] = 3, [100002] = 1, [100003] = 2 };

        public List<(int Federacion, int[] Anios, int[] Licencias)> AniosPedidos { get; } = [];

        public Task<IReadOnlyDictionary<int, int>> AniosLicenciaAsync(IReadOnlyCollection<int> licencias, int federacion, IReadOnlyList<int> anios, CancellationToken ct)
        {
            AniosPedidos.Add((federacion, [.. anios], [.. licencias]));
            return Task.FromResult<IReadOnlyDictionary<int, int>>(AniosConLicencia.Where(a => licencias.Contains(a.Key)).ToDictionary());
        }

        /// <summary>Copa: los clubes renovados de cada comunidad.</summary>
        public Task<IReadOnlyList<ClubCopaFila>> ClubesCopaAsync(int comunidad, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubCopaFila>>(comunidad == 9 ? [new("0901001 ", "Club de Pádel Ejemplo"), new("0901002", "Club Dos")] : []);

        public Task<IReadOnlyList<LicenciaPersonaFila>> LicenciasAsync(IReadOnlyCollection<int> licencias, int anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<LicenciaPersonaFila>>([.. new LicenciaPersonaFila[]
            {
                new(500001, "J", "CAPITAN PRUEBA", true, false), new(700001, "T", "TECNICO PRUEBA", true, true),
            }.Where(p => licencias.Contains(p.Licencia))]);

        /// <summary>Si se pidieron las licencias de silla.</summary>
        public bool? LicenciasSilla { get; private set; }

        public Task<IReadOnlyList<FichaJugadorFila>> JugadoresAsync(
            int idEquipo, int idTorneo, IReadOnlyCollection<int> licencias, int anio, bool silla, CancellationToken ct)
        {
            LicenciasSilla = silla;
            return Task.FromResult<IReadOnlyList<FichaJugadorFila>>([.. licencias.Where(l => l < 200000).Select(l => new FichaJugadorFila(
                l, "NUEVO", "PRUEBA", null, "00000000T", new DateTime(1980, 1, 1), "M", "611111111", "nuevo@ejemplo.test", "ESP", "S", "N", "N", "N",
                2031, "S", l == 100009 ? "0902002" : "0901001", null, 9, false, null, false, false, null, silla ? 100 + (l % 10) : null,
                l == 100009 ? 8 : 9, l == 100008 ? "C" : "N"))]);
        }

        public Task<FichaClaveFila?> FichaAsync(char tipo, int licencia, CancellationToken ct) =>
            Task.FromResult<FichaClaveFila?>(new(1, "CAPITAN", null, null, "capitan@ejemplo.test"));

        public Task<string> ClaveAsync(int idFicha, string nueva, CancellationToken ct) => throw new NotSupportedException();

        public bool Configurado => true;

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Add(correo);
            return Task.FromResult(true);
        }

        public DateTimeOffset AhoraUtc => new DateTimeOffset(Ahora, TimeSpan.FromHours(2)).ToUniversalTime();
        public DateTimeOffset AhoraMadrid => new(Ahora, TimeSpan.FromHours(2));
        public DateOnly HoyMadrid => DateOnly.FromDateTime(Ahora);

        public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken)
        {
            Etiquetas.Add(tag);
            return ValueTask.CompletedTask;
        }

        public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => ValueTask.FromResult<byte[]?>(null);

        public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    private HttpClient Cliente(Falso falso, bool conTarjeta = false) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        if (conTarjeta)
        {
            s.AddSingleton(new OpcionesPagoInscripcion
            {
                UrlRedsys = "https://sis-t.redsys.es:25443/sis/realizarPago", CodigoComercio = "999008881", Terminal = "001",
                Clave = "MDEyMzQ1Njc4OWFiY2RlZmdoaWprbG1u", UrlNotificacion = "https://api.ejemplo.test/notificacion", UrlWeb = "https://web.ejemplo.test/",
            });
        }

        s.AddSingleton<IModificacionEquiposRepository>(falso);
        s.AddSingleton<ICreacionEquiposRepository>(falso);
        s.AddSingleton<IAccesoClubRepository>(falso);
        s.AddSingleton<ISolicitudClaveRepository>(falso);
        s.AddSingleton<IEnvioCorreo>(falso);
        s.AddSingleton<IReloj>(falso);
        s.AddSingleton<IOutputCacheStore>(falso);
        s.AddSingleton(new IntentosClaveClub(falso));
        s.AddSingleton<IPagosEquiposRepository>(new AccesoClubApiTests.PagosFalsos());
    })).CreateClient();

    private static object Equipo(string clave = Clave, string genero = "m", int[]? jugadores = null, bool soloComprobar = false) => new
    {
        clave, genero, tipoLicenciaCapitan = "J", licenciaCapitan = 500001, telefono = "+34 600 111 222", email = "equipo@ejemplo.test",
        observaciones = " Hola ", tecnicos = new[] { 700001 }, jugadores = jugadores ?? [100001, 100002, 100003], soloComprobar,
    };

    private static async Task<(HttpStatusCode Estado, JsonElement Json)> Post(HttpClient c, string ruta, object cuerpo)
    {
        var r = await c.PostAsJsonAsync(new Uri(ruta, UriKind.Relative), cuerpo);
        return (r.StatusCode, await r.Content.ReadFromJsonAsync<JsonElement>());
    }

    [Fact]
    public async Task Con_la_clave_del_club_da_el_formulario_con_los_generos_del_torneo()
    {
        var (estado, json) = await Post(Cliente(new Falso()), Ruta + "/formulario", new { clave = " club-1122031-123456 " });

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal("Club de Pádel Ejemplo", json.GetProperty("club").GetString());
        var generos = json.GetProperty("generos").EnumerateArray().ToList();
        Assert.Equal(["Masculino", "Femenino"], generos.Select(g => g.GetProperty("nombre").GetString()));
        Assert.Equal((3, 4), (generos[0].GetProperty("minJugadores").GetInt32(), generos[0].GetProperty("maxJugadores").GetInt32()));
    }

    [Fact]
    public async Task Crea_el_equipo_a_nombre_del_club_de_la_clave_y_manda_su_codigo()
    {
        var falso = new Falso();

        var (estado, json) = await Post(Cliente(falso), Ruta, Equipo());

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal(900, json.GetProperty("id").GetInt32());
        Assert.Equal("Club de Pádel Ejemplo - Equipo 2", json.GetProperty("nombre").GetString());
        var codigo = json.GetProperty("codigo").GetString()!;
        Assert.Matches("^900-M-[1-9][0-9]{3}$", codigo);
        Assert.True(json.GetProperty("comprobacion").GetProperty("guardado").GetBoolean());

        var creado = Assert.Single(falso.Creados);
        Assert.Equal(("0901001", "M", 77, true, "00000009X"), (creado.Datos.Equipo, creado.Datos.Genero, creado.Datos.IdAcceso, creado.Datos.PorClubes, creado.DniResponsable));
        Assert.Equal([100001, 100002, 100003], creado.Datos.Nuevos.Select(n => n.Licencia));
        Assert.Equal([700001, 0, 0, 0, 0], creado.Datos.Tecnicos);
        Assert.Equal(2, falso.Correos.Count);
        Assert.Equal(("equipo@ejemplo.test", "responsable@ejemplo.test"), (falso.Correos[0].Para, falso.Correos[0].Copia));
        Assert.Equal("capitan@ejemplo.test", falso.Correos[1].Para);
        Assert.All(falso.Correos, c => Assert.Contains(codigo, c.Texto, StringComparison.Ordinal));
        Assert.Contains("Inscrito el", falso.Correos[0].Texto, StringComparison.Ordinal);
        Assert.Contains("inscritos", falso.Etiquetas);
    }

    [Fact]
    public async Task Solo_se_crean_los_equipos_que_preinscribio_el_club()
    {
        var falso = new Falso();
        falso.Torneo = falso.Torneo with { Cupos = [new("M", 4, 3), new("F", 1, 1)] };
        var cliente = Cliente(falso);

        var (_, formulario) = await Post(cliente, Ruta + "/formulario", new { clave = Clave });
        Assert.Equal([(4, 3), (1, 1)], formulario.GetProperty("generos").EnumerateArray()
            .Select(g => (g.GetProperty("preinscritos").GetInt32(), g.GetProperty("creados").GetInt32())));

        var (lleno, json) = await Post(cliente, Ruta, Equipo(genero: "F"));
        Assert.Equal(HttpStatusCode.BadRequest, lleno);
        Assert.Contains("preinscribió 1 equipo en femenino", json.GetProperty("detail").GetString(), StringComparison.Ordinal);
        Assert.Empty(falso.Creados);

        Assert.Equal(HttpStatusCode.OK, (await Post(cliente, Ruta, Equipo())).Estado);
        Assert.Equal(4, Assert.Single(falso.Creados).Maximo);   // se vuelve a mirar al guardar

        // Un género que no preinscribió ni sale ni se puede crear.
        falso.Torneo = falso.Torneo with { Cupos = [new("M", 4, 3), new("F", 0, 0)] };
        (_, formulario) = await Post(cliente, Ruta + "/formulario", new { clave = Clave });
        Assert.Equal("M", Assert.Single(formulario.GetProperty("generos").EnumerateArray()).GetProperty("genero").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(cliente, Ruta, Equipo(genero: "F"))).Estado);
    }

    [Fact]
    public async Task En_silla_van_las_licencias_de_silla_con_sus_puntos_sin_categoria_ni_club()
    {
        // Camp_Equipos_SillaNuevo.asp: licencia de silla (datoobssilla.asp, sin mirar el club) y puntos del ranking de silla.
        var falso = new Falso();
        falso.Torneo = falso.Torneo with { Silla = true };
        var cliente = Cliente(falso);

        var (_, formulario) = await Post(cliente, Ruta + "/formulario", new { clave = Clave });
        Assert.True(formulario.GetProperty("silla").GetBoolean());

        var (estado, json) = await Post(cliente, Ruta, Equipo(jugadores: [100001, 100009]));

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.True(falso.LicenciasSilla);
        var jugadores = json.GetProperty("comprobacion").GetProperty("jugadores");
        Assert.Equal(JsonValueKind.Null, jugadores[1].GetProperty("error").ValueKind);   // de otro club: en silla no se mira
        Assert.All(jugadores.EnumerateArray(), j => Assert.Equal(JsonValueKind.Null, j.GetProperty("categoria").ValueKind));
        Assert.Equal([101m, 109m], jugadores.EnumerateArray().Select(j => j.GetProperty("puntos").GetDecimal()));
        Assert.Equal([101m, 109m], Assert.Single(falso.Creados).Datos.Nuevos.Select(n => n.Puntos));
    }

    [Fact]
    public async Task Fuera_de_silla_los_nuevos_entran_con_0_puntos_como_la_actual()
    {
        var falso = new Falso();

        var (_, json) = await Post(Cliente(falso), Ruta, Equipo());

        Assert.False(falso.LicenciasSilla);
        Assert.All(Assert.Single(falso.Creados).Datos.Nuevos, n => Assert.Equal(0, n.Puntos));
    }

    [Fact]
    public async Task Comprobar_o_con_una_licencia_que_no_vale_no_crea_nada()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        var (_, comprobar) = await Post(cliente, Ruta, Equipo(soloComprobar: true));
        Assert.True(comprobar.GetProperty("comprobacion").GetProperty("valido").GetBoolean());
        Assert.Equal(JsonValueKind.Null, comprobar.GetProperty("id").ValueKind);

        var (_, mal) = await Post(cliente, Ruta, Equipo(jugadores: [100001, 100009]));
        Assert.False(mal.GetProperty("comprobacion").GetProperty("valido").GetBoolean());
        Assert.Equal("Club Competición distinto", mal.GetProperty("comprobacion").GetProperty("jugadores")[1].GetProperty("error").GetString());

        Assert.Empty(falso.Creados);
        Assert.Empty(falso.Correos);
    }

    [Fact]
    public async Task Si_un_jugador_entra_a_la_vez_en_otro_equipo_no_se_crea()
    {
        var falso = new Falso { Ocupado = true };

        var (estado, json) = await Post(Cliente(falso), Ruta, Equipo());

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("codigo").ValueKind);
        Assert.Contains("otro equipo", json.GetProperty("comprobacion").GetProperty("errores")[0].GetString(), StringComparison.Ordinal);
        Assert.Empty(falso.Correos);
    }

    [Theory]
    [InlineData("MAL", "M", HttpStatusCode.Forbidden)]
    [InlineData("", "M", HttpStatusCode.BadRequest)]
    [InlineData(Clave, "X", HttpStatusCode.BadRequest)]   // el torneo no tiene mixto
    public async Task Sin_la_clave_o_con_un_genero_que_no_hay_no_se_crea(string clave, string genero, HttpStatusCode esperado)
    {
        var falso = new Falso();

        Assert.Equal(esperado, (await Post(Cliente(falso), Ruta, Equipo(clave, genero))).Estado);
        Assert.Empty(falso.Creados);
    }

    [Theory]
    [InlineData("cerrada", "inscripcion-cerrada")]
    [InlineData("cancelado", "cancelado")]
    [InlineData("selecciones", "otro-proceso")]
    [InlineData("empresas", "otro-proceso")]
    [InlineData("sin-club", "sin-club")]
    [InlineData("sin-generos", "sin-categorias")]
    [InlineData("en-verificacion", "sin-codigo")]
    [InlineData("todos-creados", "sin-cupo")]
    public async Task Cuando_no_se_puede_dice_por_que(string caso, string motivo)
    {
        var falso = new Falso();
        falso.Torneo = caso switch
        {
            "cerrada" => falso.Torneo with { FinInscripcion = Ahora.AddMinutes(-1) },
            "cancelado" => falso.Torneo with { Torneo = "Cto. Equipos Prueba (cancelado)" },
            "selecciones" => falso.Torneo with { OtroProceso = true },
            "empresas" => falso.Torneo with { Empresas = "S" },
            "sin-club" => falso.Torneo with { Equipo = null },
            "en-verificacion" => falso.Torneo with { ClaveEnviada = false },
            "todos-creados" => falso.Torneo with { Cupos = [new("M", 4, 4), new("F", 0, 0)] },
            _ => falso.Torneo with { Desglose = [] },
        };
        var cliente = Cliente(falso);

        foreach (var (ruta, cuerpo) in new[] { (Ruta + "/formulario", new { clave = Clave }), (Ruta, Equipo()) })
        {
            var (estado, json) = await Post(cliente, ruta, cuerpo);
            Assert.Equal(HttpStatusCode.Conflict, estado);
            Assert.Equal(motivo, json.GetProperty("motivo").GetString());
        }
        Assert.Empty(falso.Creados);
    }
    [Fact]
    public async Task El_resguardo_lleva_la_cuota_y_el_enlace_para_pagarla()
    {
        var falso = new Falso();

        var (_, json) = await Post(Cliente(falso, conTarjeta: true), Ruta, Equipo());

        Assert.Equal(90m, json.GetProperty("cuota").GetDecimal());
        Assert.Equal(2, falso.Correos.Count);   // al equipo (con copia al responsable) y al capitán/a
        Assert.All(falso.Correos, c => Assert.Contains(
            "Cuota del equipo: 90 €. Puedes pagarla con tarjeta en https://web.ejemplo.test/pago-equipos?equipo=900", c.Texto, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Si_faltan_jugadores_el_resguardo_lo_avisa_como_la_pantalla()
    {
        // Se puede crear por debajo del mínimo y completarlo hasta el cierre: el aviso va también en el correo.
        var falso = new Falso();

        var (estado, json) = await Post(Cliente(falso), Ruta, Equipo(jugadores: [100001]));

        Assert.Equal(HttpStatusCode.OK, estado);
        var aviso = json.GetProperty("comprobacion").GetProperty("avisos")[0].GetString()!;
        Assert.StartsWith("Para participar, el equipo tiene que tener al menos", aviso, StringComparison.Ordinal);
        Assert.All(falso.Correos, c => Assert.Contains("Aviso: " + aviso, c.Texto, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sin_pago_con_tarjeta_el_resguardo_no_habla_de_la_cuota()
    {
        var falso = new Falso();

        await Post(Cliente(falso), Ruta, Equipo());

        Assert.All(falso.Correos, c => Assert.DoesNotContain("Cuota", c.Texto, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Con_la_clave_de_una_federacion_los_avisos_hablan_de_la_federacion()
    {
        // Ligas y selecciones: la clave es de la federación, no de un club.
        var falso = Seleccion("ABSOLUTO");
        falso.Torneo = falso.Torneo with { Cupos = [new("M", 4, 3), new("F", 1, 1)] };
        var cliente = Cliente(falso);

        var (_, json) = await Post(cliente, Ruta, Equipo(genero: "F"));
        Assert.Equal("La federación preinscribió 1 equipo en femenino y ya está creado.", json.GetProperty("detail").GetString());

        falso.Torneo = falso.Torneo with { Cupos = [new("M", 4, 4), new("F", 1, 1)] };
        (_, json) = await Post(cliente, Ruta + "/formulario", new { clave = Clave });
        Assert.StartsWith("La federación ya ha creado todos los equipos", json.GetProperty("detail").GetString(), StringComparison.Ordinal);

        falso.Torneo = falso.Torneo with { Cupos = null, ClaveEnviada = false };
        (_, json) = await Post(cliente, Ruta + "/formulario", new { clave = Clave });
        Assert.Equal("La preinscripción de la federación todavía está en verificación. Podrás crear los equipos cuando la FEP te mande el código.",
            json.GetProperty("detail").GetString());
    }

    private static Falso Seleccion(string modalidad = "SEL_ABS")
    {
        var falso = new Falso();
        falso.Torneo = falso.Torneo with
        {
            ClaseEquipos = "AUTONOMICA", Equipo = "9", Club = null, Federacion = "Federación de Prueba", ComunidadFederacion = 9, Modalidad = modalidad,
        };
        return falso;
    }

    private static object EquipoSeleccion(string?[] opciones, string?[]? categorias = null, bool soloComprobar = false) => new
    {
        clave = Clave, genero = "M", tipoLicenciaCapitan = "J", licenciaCapitan = 700001, telefono = "600111222", email = "equipo@ejemplo.test",
        tecnicos = Array.Empty<int>(), jugadores = new[] { 100001, 100002, 100003 }, soloComprobar, opciones, categoriasJuego = categorias,
    };

    [Fact]
    public async Task Una_seleccion_se_crea_aqui_con_capitan_tecnico_y_la_opcion_de_cada_jugador()
    {
        // Antes iban a la web actual (OtroProceso). Como Camp_Equipos_Selecciones.asp: capitán/a con licencia de técnico y la
        // opción de cada jugador/a; los tres años de licencia que se miran son este y los dos anteriores.
        var (estado, json) = await Post(Cliente(Seleccion()), Ruta + "/formulario", new { clave = Clave });

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.True(json.GetProperty("capitanEsTecnico").GetBoolean());
        Assert.Equal("31-30-29", json.GetProperty("seleccion").GetProperty("anios").GetString());
        Assert.False(json.GetProperty("seleccion").GetProperty("conCategoriaJuego").GetBoolean());
        Assert.Equal(JsonValueKind.Null, (await Post(Cliente(new Falso()), Ruta + "/formulario", new { clave = Clave })).Json.GetProperty("seleccion").ValueKind);
    }

    [Fact]
    public async Task Con_licencia_mira_los_tres_anios_y_con_nacido_o_residente_avisa_del_documento()
    {
        var falso = Seleccion();
        var cliente = Cliente(falso);

        // 100003 solo tiene dos de los tres años: con «Licencia» no vale.
        var (_, mal) = await Post(cliente, Ruta, EquipoSeleccion(["Licencia_36_meses", "Nacido_Comunidad", "Licencia_36_meses"]));
        var c = mal.GetProperty("comprobacion");
        Assert.False(c.GetProperty("valido").GetBoolean());
        Assert.Equal([null, null, "Sin licencia en 31-30-29"], c.GetProperty("jugadores").EnumerateArray().Select(j => j.GetProperty("error").GetString()));
        Assert.Empty(falso.Creados);
        var pedido = Assert.Single(falso.AniosPedidos);
        Assert.Equal(9, pedido.Federacion);
        Assert.Equal([2031, 2030, 2029], pedido.Anios);
        Assert.Equal([100001, 100003], pedido.Licencias);

        // Con «Residente» ya vale, y se avisa de lo que hay que mandar.
        var (estado, bien) = await Post(cliente, Ruta, EquipoSeleccion(["licencia_36_meses", "Nacido_Comunidad", "Residente"]));
        Assert.Equal(HttpStatusCode.OK, estado);
        var avisos = bien.GetProperty("comprobacion").GetProperty("avisos").EnumerateArray().Select(a => a.GetString()!).ToList();
        Assert.Contains(avisos, a => a.Contains("competicion@padelfederacion.es una copia de su DNI por las dos caras", StringComparison.Ordinal));
        Assert.Contains(avisos, a => a.Contains("certificado de empadronamiento actualizado", StringComparison.Ordinal));
        var creado = Assert.Single(falso.Creados);
        Assert.Equal(("9", "T", 700001), (creado.Datos.Equipo, creado.Datos.TipoLicenciaCapitan, creado.Datos.LicenciaCapitan));
        Assert.Equal([new(100001, "Licencia_36_meses", null), new(100002, "Nacido_Comunidad", null), new JugadorSeleccionFila(100003, "Residente", null)],
            creado.Datos.Selecciones!);
    }

    [Fact]
    public async Task Sin_opcion_o_en_menores_sin_categoria_de_juego_no_se_crea()
    {
        var falso = Seleccion("SEL_MEN");
        var cliente = Cliente(falso);

        var (_, formulario) = await Post(cliente, Ruta + "/formulario", new { clave = Clave });
        Assert.True(formulario.GetProperty("seleccion").GetProperty("conCategoriaJuego").GetBoolean());

        var (_, mal) = await Post(cliente, Ruta, EquipoSeleccion([null, "Residente", "Residente"], ["CAD", null, "ale"]));
        Assert.Equal(["Elige la opción del jugador/a.", "Elige la categoría en la que juega.", null],
            mal.GetProperty("comprobacion").GetProperty("jugadores").EnumerateArray().Select(j => j.GetProperty("error").GetString()));
        Assert.Empty(falso.Creados);

        var (estado, _) = await Post(cliente, Ruta, EquipoSeleccion(["Residente", "Residente", "Residente"], ["CAD", "INF", "ale"]));
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal(["CAD", "INF", "ALE"], Assert.Single(falso.Creados).Datos.Selecciones!.Select(s => s.CategoriaJuego));
    }
    private static Falso Copa()
    {
        var falso = new Falso();
        falso.Torneo = falso.Torneo with
        {
            Copa = true, Equipo = "9", Club = null, Federacion = "Federación de Prueba", ComunidadFederacion = 9, Cupos = null,
        };
        return falso;
    }

    private static object EquipoCopa(string? club, int? categoria, string? nombre, int[]? jugadores = null) => new
    {
        clave = Clave, genero = "M", tipoLicenciaCapitan = "J", licenciaCapitan = 500001, telefono = "600111222", email = "equipo@ejemplo.test",
        tecnicos = Array.Empty<int>(), jugadores = jugadores ?? [100001, 100002, 100003], clubCopa = club, categoriaCopa = categoria, nombreEquipo = nombre,
    };

    [Fact]
    public async Task La_copa_se_crea_aqui_y_la_federacion_elige_club_categoria_y_nombre()
    {
        // Antes iba a la web actual. Como Camp_Equipos_Copa_Nuevo.asp: los clubes renovados de la comunidad de la federación de
        // la clave y las seis categorías; el equipo va a nombre de la federación.
        var (estado, json) = await Post(Cliente(Copa()), Ruta + "/formulario", new { clave = Clave });

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal("Federación de Prueba", json.GetProperty("club").GetString());
        var copa = json.GetProperty("copa");
        Assert.Equal(["0901001", "0901002"], copa.GetProperty("clubes").EnumerateArray().Select(c => c.GetProperty("id").GetString()));
        Assert.Equal(6, copa.GetProperty("categorias").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, (await Post(Cliente(new Falso()), Ruta + "/formulario", new { clave = Clave })).Json.GetProperty("copa").ValueKind);
    }

    [Fact]
    public async Task En_la_copa_sin_club_categoria_o_nombre_no_se_crea_y_el_club_tiene_que_ser_de_la_lista()
    {
        var falso = Copa();
        var cliente = Cliente(falso);

        var (_, vacio) = await Post(cliente, Ruta, EquipoCopa(null, null, " "));
        var errores = vacio.GetProperty("comprobacion").GetProperty("errores").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("Elige el club al que pertenece el equipo.", errores);
        Assert.Contains("Elige la categoría del equipo.", errores);
        Assert.Contains("Escribe el nombre del equipo.", errores);

        // El ASP guardaba el club que llegara, aunque no fuera de la lista.
        var (_, otro) = await Post(cliente, Ruta, EquipoCopa("0999999", 7, "Equipo"));
        errores = [.. otro.GetProperty("comprobacion").GetProperty("errores").EnumerateArray().Select(e => e.GetString())];
        Assert.Contains("Ese club no es de los renovados de tu comunidad: elige uno de la lista.", errores);
        Assert.Contains("Elige la categoría del equipo.", errores);
        Assert.Empty(falso.Creados);
    }

    [Fact]
    public async Task En_la_copa_la_licencia_tiene_que_ser_de_la_federacion_y_no_de_opcion_c_o_s()
    {
        // Como datoobsCELA.asp: no se mira el club del jugador/a, sino la federación de su licencia.
        var falso = Copa();
        var cliente = Cliente(falso);

        var (_, mal) = await Post(cliente, Ruta, EquipoCopa("0901002", 2, "Equipo", [100001, 100008, 100009]));
        Assert.Equal([null, "Error tipo licencia", "Licencia por otra Federación"],
            mal.GetProperty("comprobacion").GetProperty("jugadores").EnumerateArray().Select(j => j.GetProperty("error").GetString()));
        Assert.Empty(falso.Creados);
    }

    [Fact]
    public async Task La_copa_se_guarda_de_una_vez_con_su_club_categoria_nombre_y_federacion()
    {
        var falso = Copa();

        var (estado, json) = await Post(Cliente(falso, conTarjeta: true), Ruta, EquipoCopa("0901002", 2, "  equipo copa "));

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal("EQUIPO COPA", json.GetProperty("nombre").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("cuota").ValueKind);   // la paga la federación con los demás (pago-copa)
        var creado = Assert.Single(falso.Creados).Datos;
        Assert.Equal("0901002", creado.Equipo);
        Assert.False(creado.PorClubes);
        Assert.Equal(new CopaGuardado("0901002", 9, 2, "EQUIPO COPA"), creado.Copa);
        Assert.Null(Assert.Single(falso.Creados).Maximo);
    }
}
