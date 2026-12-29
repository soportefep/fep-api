using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>
/// «Busco pareja» de menores: lista sin emails, alta con clave, contacto por correo con límites y campo trampa, y cambios
/// o baja con la clave personal.
/// </summary>
public sealed class BuscoParejaApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Base = "/api/v1/competicion/torneos/7001/busco-pareja";
    private static readonly DateTime Ahora = new(2026, 12, 4, 11, 0, 0);

    private sealed class Falso : IBuscoParejaRepository, IEnvioCorreo, IReloj
    {
        public Dictionary<int, TorneoBuscoPareja> Torneos { get; } = new()
        {
            [7001] = new(7001, "Master Menores Prueba", "MENORES", null, Ahora.AddDays(3)),
            [7002] = new(7002, "Open Absoluto Prueba", "ABSOLUTO", null, Ahora.AddDays(3)),
            [7003] = new(7003, "Menores Cerrado", "MENORES", null, Ahora.AddDays(-1)),
        };

        public Dictionary<int, AltaBuscoParejaFila> Altas { get; } = new()
        {
            [1] = new(1, 7001, 347003, "CESAR PRUEBA", "M", "INFANTIL", "DRIVE", "TOLEDO", "cesar@ejemplo.test", "Juego los sábados", Ahora.AddDays(-2), "P"),
            [2] = new(2, 7001, 347005, "JAIME PRUEBA", "M", "ALEVIN", "REVES", "TOLEDO", "jaime@ejemplo.test", null, Ahora.AddDays(-1), "P"),
            [3] = new(3, 7001, 347007, "ANA INSCRITA", "F", "CADETE", "AMBOS", "MADRID", "ana@ejemplo.test", null, Ahora.AddDays(-1), "V"),
        };

        public Dictionary<int, FichaBuscoPareja> Fichas { get; } = new()
        {
            [347003] = new(347003, "Cesar", "Prueba", null, "M"),
            [347005] = new(347005, "Jaime", "Prueba", null, "M"),
            [347009] = new(347009, " Lucia ", "Ensayo", "Test", "F"),
        };

        public Dictionary<int, string> Claves { get; } = new() { [347003] = "Clave1", [347005] = "Clave2", [347009] = "Clave9" };

        public SituacionBuscoPareja Situacion { get; set; } = new(2014, 2008, false);

        public List<NuevoContactoBuscoPareja> Contactos { get; } = [];

        public List<CorreoSaliente> Correos { get; } = [];

        public ContactosRecientes Recientes { get; set; } = new(0, 0, 0, 0);

        public bool CorreoFunciona { get; set; } = true;

        public Task<TorneoBuscoPareja?> TorneoAsync(int idTorneo, CancellationToken ct) => Task.FromResult(Torneos.GetValueOrDefault(idTorneo));

        public Task<IReadOnlyList<AltaBuscoParejaFila>> DisponiblesAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AltaBuscoParejaFila>>([.. Altas.Values.Where(a => a.IdTorneo == idTorneo && a.Estado == "P").OrderBy(a => a.Fecha)]);

        public Task<AltaBuscoParejaFila?> AltaAsync(int id, CancellationToken ct) => Task.FromResult(Altas.GetValueOrDefault(id));

        public Task<bool> EnListaAsync(int idTorneo, int licencia, CancellationToken ct) =>
            Task.FromResult(Altas.Values.Any(a => a.IdTorneo == idTorneo && a.Licencia == licencia && a.Estado == "P"));

        public Task<FichaBuscoPareja?> FichaAsync(int licencia, CancellationToken ct) => Task.FromResult(Fichas.GetValueOrDefault(licencia));

        public Task<SituacionBuscoPareja> SituacionAsync(int idTorneo, int licencia, string categoria, CancellationToken ct) => Task.FromResult(Situacion);

        public Task<bool> ClaveCorrectaAsync(int licencia, string clave, CancellationToken ct) =>
            Task.FromResult(Claves.TryGetValue(licencia, out var c) && c == clave);

        public Task<int> CrearAsync(NuevaAltaBuscoPareja alta, CancellationToken ct)
        {
            var id = Altas.Keys.Max() + 1;
            Altas[id] = new(id, alta.IdTorneo, alta.Licencia, alta.Jugador, alta.Genero, alta.Categoria, alta.Lado, alta.Provincia, alta.Email,
                alta.Observaciones, alta.Fecha, "P");
            return Task.FromResult(id);
        }

        public Task ModificarAsync(CambioAltaBuscoPareja cambio, CancellationToken ct)
        {
            Altas[cambio.Id] = Altas[cambio.Id] with
            {
                Categoria = cambio.Categoria, Lado = cambio.Lado, Provincia = cambio.Provincia, Email = cambio.Email, Observaciones = cambio.Observaciones,
            };
            return Task.CompletedTask;
        }

        public Task BajaAsync(int id, DateTime fecha, CancellationToken ct)
        {
            Altas[id] = Altas[id] with { Estado = "B" };
            return Task.CompletedTask;
        }

        public Task<ContactosRecientes> ContactosRecientesAsync(int idAlta, int quienLicencia, string quienEmail, DateTime desde, CancellationToken ct) =>
            Task.FromResult(Recientes);

        public Task GuardarContactoAsync(NuevoContactoBuscoPareja contacto, CancellationToken ct)
        {
            Contactos.Add(contacto);
            return Task.CompletedTask;
        }

        public bool Configurado => true;

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            if (CorreoFunciona)
            {
                Correos.Add(correo);
            }
            return Task.FromResult(CorreoFunciona);
        }

        public DateTimeOffset AhoraUtc => new DateTimeOffset(Ahora, TimeSpan.FromHours(1)).ToUniversalTime();
        public DateTimeOffset AhoraMadrid => new(Ahora, TimeSpan.FromHours(1));
        public DateOnly HoyMadrid => DateOnly.FromDateTime(Ahora);
    }

    private HttpClient Cliente(Falso falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IBuscoParejaRepository>(falso);
        s.AddSingleton<IEnvioCorreo>(falso);
        s.AddSingleton<IReloj>(falso);
    })).CreateClient();

    private static object Alta(int licencia = 347009, string clave = "Clave9", string categoria = "infantil", string email = "lucia@ejemplo.test") =>
        new { licencia, clave, categoria, lado = "Revés", provincia = "a coruña", email, observaciones = "  Nivel medio\r\n" };

    [Fact]
    public async Task La_lista_trae_los_disponibles_sin_email_y_las_opciones_del_formulario()
    {
        var respuesta = await Cliente(new Falso()).GetAsync(new Uri(Base, UriKind.Relative));
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.True(respuesta.Headers.CacheControl?.NoStore);
        Assert.True(json.GetProperty("abierto").GetBoolean());
        var jugadores = json.GetProperty("jugadores");
        Assert.Equal(2, jugadores.GetArrayLength());   // la inscrita (V) no sale
        var primero = jugadores[0];
        Assert.Equal((1, 347003, "CESAR PRUEBA", "INFANTIL", "Juego los sábados"),
            (primero.GetProperty("id").GetInt32(), primero.GetProperty("licencia").GetInt32(), primero.GetProperty("jugador").GetString(),
             primero.GetProperty("categoria").GetString(), primero.GetProperty("observaciones").GetString()));
        Assert.False(primero.TryGetProperty("email", out _));
        Assert.DoesNotContain("@", await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(5, json.GetProperty("categorias").GetArrayLength());
        Assert.Equal(52, json.GetProperty("provincias").GetArrayLength());
    }

    [Theory]
    [InlineData(7002)]   // no es de menores
    [InlineData(7003)]   // inscripción cerrada
    public async Task Fuera_de_menores_o_con_la_inscripcion_cerrada_no_esta_abierto(int idTorneo)
    {
        var falso = new Falso();
        falso.Altas[9] = new(9, idTorneo, 347005, "JAIME PRUEBA", "M", "ALEVIN", "REVES", "TOLEDO", "jaime@ejemplo.test", null, Ahora, "P");
        var cliente = Cliente(falso);
        var lista = await cliente.GetFromJsonAsync<JsonElement>(new Uri($"/api/v1/competicion/torneos/{idTorneo}/busco-pareja", UriKind.Relative));
        var alta = await cliente.PostAsJsonAsync(new Uri($"/api/v1/competicion/torneos/{idTorneo}/busco-pareja", UriKind.Relative), Alta());

        Assert.False(lista.GetProperty("abierto").GetBoolean());
        Assert.Equal(0, lista.GetProperty("jugadores").GetArrayLength());
        Assert.Equal(HttpStatusCode.Conflict, alta.StatusCode);
    }

    [Fact]
    public async Task Torneo_inexistente_404()
    {
        var respuesta = await Cliente(new Falso()).GetAsync(new Uri("/api/v1/competicion/torneos/9999/busco-pareja", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task El_alta_guarda_el_nombre_de_la_ficha_y_normaliza_las_opciones()
    {
        var falso = new Falso();
        var respuesta = await Cliente(falso).PostAsJsonAsync(new Uri(Base, UriKind.Relative), Alta());
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var nueva = falso.Altas[json.GetProperty("id").GetInt32()];
        Assert.Equal(("LUCIA ENSAYO TEST", "F", "INFANTIL", "REVES", "A CORUÑA", "lucia@ejemplo.test", "Nivel medio", "P"),
            (nueva.Jugador, nueva.Genero, nueva.Categoria, nueva.Lado, nueva.Provincia, nueva.Email, nueva.Observaciones, nueva.Estado));
        Assert.Equal(Ahora, nueva.Fecha);
    }

    [Fact]
    public async Task El_alta_con_la_clave_mal_da_403_y_no_guarda_nada()
    {
        var falso = new Falso();
        var respuesta = await Cliente(falso).PostAsJsonAsync(new Uri(Base, UriKind.Relative), Alta(clave: "clave9"));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal(3, falso.Altas.Count);
    }

    [Theory]
    [InlineData(1996, 2008, false, HttpStatusCode.BadRequest)]     // adulto
    [InlineData(2007, null, false, HttpStatusCode.BadRequest)]     // el torneo no dice sus años: 18 como mucho
    [InlineData(2008, null, false, HttpStatusCode.Created)]
    [InlineData(null, 2008, false, HttpStatusCode.BadRequest)]     // sin fecha de nacimiento
    [InlineData(2008, 2008, false, HttpStatusCode.Created)]
    [InlineData(2014, 2008, true, HttpStatusCode.Conflict)]        // ya inscrito
    public async Task Solo_se_apunta_quien_tiene_edad_y_no_esta_inscrito(int? nacimiento, int? minimo, bool inscrito, HttpStatusCode esperado)
    {
        var falso = new Falso { Situacion = new(nacimiento, minimo, inscrito) };
        var respuesta = await Cliente(falso).PostAsJsonAsync(new Uri(Base, UriKind.Relative), Alta());

        Assert.Equal(esperado, respuesta.StatusCode);
        Assert.Equal(esperado == HttpStatusCode.Created ? 4 : 3, falso.Altas.Count);
    }

    [Fact]
    public async Task Una_licencia_que_ya_esta_en_la_lista_no_se_repite()
    {
        var respuesta = await Cliente(new Falso()).PostAsJsonAsync(new Uri(Base, UriKind.Relative), Alta(licencia: 347003, clave: "Clave1"));
        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("categoria", "SENIOR")]
    [InlineData("email", "no-es-un-email")]
    [InlineData("licencia", "")]
    public async Task Datos_no_validos_dan_400_con_el_campo(string campo, string valor)
    {
        object cuerpo = campo switch
        {
            "categoria" => Alta(categoria: valor),
            "email" => Alta(email: valor),
            _ => Alta(licencia: 123),   // licencia sin ficha
        };
        var respuesta = await Cliente(new Falso()).PostAsJsonAsync(new Uri(Base, UriKind.Relative), cuerpo);
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.True(json.GetProperty("errors").TryGetProperty(campo, out _));
    }

    [Fact]
    public async Task Contactar_manda_el_correo_al_jugador_con_respuesta_a_quien_contacta_y_lo_guarda()
    {
        var falso = new Falso();
        var respuesta = await Cliente(falso).PostAsJsonAsync(new Uri(Base + "/1/contacto", UriKind.Relative),
            new { licencia = 347009, clave = "Clave9", email = "lucia@ejemplo.test", mensaje = "Hola, juego de revés y busco pareja infantil." });

        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        var correo = Assert.Single(falso.Correos);
        Assert.Equal(("cesar@ejemplo.test", "lucia@ejemplo.test", "Busco pareja · Master Menores Prueba"), (correo.Para, correo.ResponderA, correo.Asunto));
        Assert.Contains("LUCIA ENSAYO TEST", correo.Texto, StringComparison.Ordinal);
        Assert.Contains("347009", correo.Texto, StringComparison.Ordinal);
        Assert.Contains("busco pareja infantil", correo.Texto, StringComparison.Ordinal);
        var guardado = Assert.Single(falso.Contactos);
        Assert.Equal((1, 347009, "LUCIA ENSAYO TEST"), (guardado.IdAlta, guardado.QuienLicencia, guardado.QuienJugador));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Clave1")]   // la de otra persona
    public async Task Sin_la_clave_de_su_licencia_no_se_puede_contactar(string? clave)
    {
        var falso = new Falso();
        var respuesta = await Cliente(falso).PostAsJsonAsync(new Uri(Base + "/1/contacto", UriKind.Relative),
            new { licencia = 347009, clave, email = "otro@ejemplo.test", mensaje = "Hola, escribo en nombre de otra persona." });

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Empty(falso.Correos);
        Assert.Empty(falso.Contactos);
    }

    [Fact]
    public async Task Con_cinco_claves_equivocadas_la_licencia_se_bloquea_aunque_luego_sea_la_buena()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        for (var i = 0; i < IntentosClave.Maximo; i++)
        {
            Assert.Equal(HttpStatusCode.Forbidden,
                (await cliente.PostAsJsonAsync(new Uri(Base + "/1/acceso", UriKind.Relative), new { clave = "mala" })).StatusCode);
        }

        var buena = await cliente.PostAsJsonAsync(new Uri(Base + "/1/acceso", UriKind.Relative), new { clave = "Clave1" });
        var otra = await cliente.PostAsJsonAsync(new Uri(Base + "/1/contacto", UriKind.Relative),
            new { licencia = 347009, clave = "Clave9", email = "lucia@ejemplo.test", mensaje = "Hola, ¿jugamos juntos el torneo?" });

        Assert.Equal(HttpStatusCode.TooManyRequests, buena.StatusCode);
        Assert.Contains("15 minutos", await buena.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Accepted, otra.StatusCode);   // a las demás licencias no les afecta
    }

    [Fact]
    public async Task Con_el_campo_trampa_relleno_responde_bien_pero_no_manda_nada()
    {
        var falso = new Falso();
        var respuesta = await Cliente(falso).PostAsJsonAsync(new Uri(Base + "/1/contacto", UriKind.Relative),
            new { licencia = 347009, email = "robot@ejemplo.test", mensaje = "Compra barato en nuestra tienda", web = "http://spam.test" });

        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        Assert.Empty(falso.Correos);
        Assert.Empty(falso.Contactos);
    }

    [Fact]
    public async Task Un_segundo_contacto_al_mismo_jugador_el_mismo_dia_da_429()
    {
        var falso = new Falso { Recientes = new ContactosRecientes(1, 1, 1, 1) };
        var respuesta = await Cliente(falso).PostAsJsonAsync(new Uri(Base + "/1/contacto", UriKind.Relative),
            new { licencia = 347009, clave = "Clave9", email = "lucia@ejemplo.test", mensaje = "Hola otra vez, ¿has visto mi correo?" });

        Assert.Equal(HttpStatusCode.TooManyRequests, respuesta.StatusCode);
        Assert.Empty(falso.Correos);
    }

    [Fact]
    public async Task Demasiados_contactos_desde_la_misma_licencia_dan_429()
    {
        var falso = new Falso { Recientes = new ContactosRecientes(0, BuscoPareja.ContactosPorRemitente, 0, 0) };
        var respuesta = await Cliente(falso).PostAsJsonAsync(new Uri(Base + "/1/contacto", UriKind.Relative),
            new { licencia = 347009, clave = "Clave9", email = "lucia@ejemplo.test", mensaje = "Hola, ¿jugamos juntos el torneo?" });

        Assert.Equal(HttpStatusCode.TooManyRequests, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("Mira http://a.test y http://b.test")]   // más de un enlace
    [InlineData("corto")]
    public async Task Mensajes_no_validos_dan_400(string mensaje)
    {
        var respuesta = await Cliente(new Falso()).PostAsJsonAsync(new Uri(Base + "/1/contacto", UriKind.Relative),
            new { licencia = 347009, clave = "Clave9", email = "lucia@ejemplo.test", mensaje });
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task No_se_puede_contactar_con_quien_ya_se_inscribio_ni_contigo_mismo()
    {
        var cliente = Cliente(new Falso());
        var inscrita = await cliente.PostAsJsonAsync(new Uri(Base + "/3/contacto", UriKind.Relative),
            new { licencia = 347009, clave = "Clave9", email = "lucia@ejemplo.test", mensaje = "Hola, ¿jugamos juntos el torneo?" });
        var mismo = await cliente.PostAsJsonAsync(new Uri(Base + "/1/contacto", UriKind.Relative),
            new { licencia = 347003, email = "cesar@ejemplo.test", mensaje = "Hola, ¿jugamos juntos el torneo?" });

        Assert.Equal(HttpStatusCode.Conflict, inscrita.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, mismo.StatusCode);
    }

    [Fact]
    public async Task Si_el_correo_falla_da_503_y_no_guarda_el_contacto()
    {
        var falso = new Falso { CorreoFunciona = false };
        var respuesta = await Cliente(falso).PostAsJsonAsync(new Uri(Base + "/1/contacto", UriKind.Relative),
            new { licencia = 347009, clave = "Clave9", email = "lucia@ejemplo.test", mensaje = "Hola, ¿jugamos juntos el torneo?" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
        Assert.Empty(falso.Contactos);
    }

    [Fact]
    public async Task Con_la_clave_se_ven_los_datos_con_email_se_modifican_y_se_da_de_baja()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        var mal = await cliente.PostAsJsonAsync(new Uri(Base + "/1/acceso", UriKind.Relative), new { clave = "otra" });
        var acceso = await cliente.PostAsJsonAsync(new Uri(Base + "/1/acceso", UriKind.Relative), new { clave = "Clave1" });
        var datos = await acceso.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.Forbidden, mal.StatusCode);
        Assert.Equal(HttpStatusCode.OK, acceso.StatusCode);
        Assert.Equal("cesar@ejemplo.test", datos.GetProperty("email").GetString());

        var cambio = await cliente.PutAsJsonAsync(new Uri(Base + "/1", UriKind.Relative),
            new { clave = "Clave1", categoria = "CADETE", lado = "AMBOS", provincia = "MADRID", email = "nuevo@ejemplo.test", observaciones = "" });
        Assert.Equal(HttpStatusCode.OK, cambio.StatusCode);
        Assert.Equal(("CADETE", "AMBOS", "MADRID", "nuevo@ejemplo.test", (string?)null),
            (falso.Altas[1].Categoria, falso.Altas[1].Lado, falso.Altas[1].Provincia, falso.Altas[1].Email, falso.Altas[1].Observaciones));

        var baja = await cliente.PostAsJsonAsync(new Uri(Base + "/1/baja", UriKind.Relative), new { clave = "Clave1" });
        var otraVez = await cliente.PostAsJsonAsync(new Uri(Base + "/1/baja", UriKind.Relative), new { clave = "Clave1" });
        Assert.Equal(HttpStatusCode.NoContent, baja.StatusCode);
        Assert.Equal("B", falso.Altas[1].Estado);
        Assert.Equal(HttpStatusCode.Conflict, otraVez.StatusCode);
    }

    [Fact]
    public async Task Un_alta_de_otro_torneo_no_se_puede_tocar_desde_este()
    {
        var falso = new Falso();
        falso.Altas[9] = new(9, 7003, 347005, "JAIME PRUEBA", "M", "ALEVIN", "REVES", "TOLEDO", "jaime@ejemplo.test", null, Ahora, "P");
        var respuesta = await Cliente(falso).PostAsJsonAsync(new Uri(Base + "/9/baja", UriKind.Relative), new { clave = "Clave2" });

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal("P", falso.Altas[9].Estado);
    }
}
