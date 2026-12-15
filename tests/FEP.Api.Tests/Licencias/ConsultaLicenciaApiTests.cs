using System.Net;
using System.Net.Http.Json;
using FEP.Application.Competicion;
using FEP.Application.Comun;
using FEP.Application.Licencias;
using FEP.Contracts.Licencias;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Licencias;

/// <summary>
/// «Consultar tu licencia» (antes Licencias_TuLicenciaOk.asp): la ficha solo con la licencia y la clave, y los tres datos que se
/// pueden cambiar. Datos inventados.
/// </summary>
public sealed class ConsultaLicenciaApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Ruta = "/api/v1/licencias/consulta";
    private const string Clave = "ClaveR1x";

    private sealed class Falso : IConsultaLicenciaRepository, IReloj
    {
        public string ClaveActual { get; set; } = Clave;

        public FichaPersonaFila Ficha { get; set; } = new(
            7, 990201, "00000001R", "ROSA", "PRUEBA", "EJEMPLO", "F", new DateTime(1985, 1, 1), "C/ Inventada 1", "26000", "Logroño", "La Rioja",
            "La Rioja", "", "600000001", "rosa.prueba@example.test", "S", "S", "D", "Domiciliación", "ES0000001111222233334567");

        public LicenciaTipoFila Jugador { get; set; } = new(
            "J", 990201, 2031, "S", 5, "Federación de Prueba", "PRUEBA", "Absoluta", "CLUB UNO", "CLUB DOS", "", null, null, "0500002");

        public List<LicenciaTipoFila> Otras { get; } = [new("T", 5001, 2030, "S", 5, "Federación de Prueba", "PRUEBA", null, null, null, null, "MON", "N")];

        public List<InscripcionFichaFila> Inscripciones { get; } = [];

        public List<CambiosFicha> Guardados { get; } = [];

        public bool Guarda { get; set; } = true;

        public UsoClubFila Uso { get; set; } = new(false, null);

        public Task<UsoClubFila> UsoClubAsync(int idFicha, int anio, CancellationToken ct) => Task.FromResult(Uso);

        public int? LicenciaHistorico { get; private set; }

        public Task<int?> AccesoAsync(int licencia, string clave, CancellationToken ct) =>
            Task.FromResult<int?>(licencia is 990201 or 5001 && clave == ClaveActual ? 7 : null);

        public Task<FichaPersonaFila?> FichaAsync(int idFicha, CancellationToken ct) => Task.FromResult<FichaPersonaFila?>(Ficha);

        public Task<IReadOnlyList<LicenciaTipoFila>> LicenciasAsync(int idFicha, int anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<LicenciaTipoFila>>([.. Otras, Jugador]);

        public Task<IReadOnlyList<SancionFila>> SancionesAsync(int idFicha, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<SancionFila>>([new(new DateTime(2030, 3, 2), "TORNEO UNO", "No presentado", "S", "N")]);

        public Task<IReadOnlyList<InscripcionFichaFila>> InscripcionesAsync(int licenciaJugador, DateOnly desde, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<InscripcionFichaFila>>(Inscripciones);

        public Task<IReadOnlyList<TorneoJugadoFila>> HistoricoAsync(int licenciaJugador, int maximo, CancellationToken ct)
        {
            LicenciaHistorico = licenciaJugador;
            return Task.FromResult<IReadOnlyList<TorneoJugadoFila>>(
            [
                new(31, "TORNEO DOS", new DateTime(2030, 9, 8), "Absoluta", 1, 0), new(30, "TORNEO UNO", new DateTime(2030, 3, 2), "Absoluta", 301, 99),
            ]);
        }

        public Task<IReadOnlyList<ClubAltaFila>> ClubesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubAltaFila>>([new("0500002", "CLUB DOS", "Logroño"), new("0500003", "CLUB TRES", "Haro")]);

        public Task<bool> GuardarAsync(int idFicha, int anio, CambiosFicha cambios, CancellationToken ct)
        {
            if (Guarda)
            {
                Guardados.Add(cambios);
                ClaveActual = cambios.Clave ?? ClaveActual;
                Jugador = Jugador with { ClubNacional = cambios.ClubNacional?.Club ?? Jugador.ClubNacional };
                Ficha = Ficha with { EnvioEmail = cambios.Comunicaciones switch { true => "S", false => "N", null => Ficha.EnvioEmail } };
            }

            return Task.FromResult(Guarda);
        }

        public DateTimeOffset AhoraUtc => new(2031, 5, 1, 9, 0, 0, TimeSpan.Zero);
        public DateTimeOffset AhoraMadrid => AhoraUtc.ToOffset(TimeSpan.FromHours(2));
        public DateOnly HoyMadrid => DateOnly.FromDateTime(AhoraMadrid.DateTime);
    }

    private HttpClient Cliente(Falso falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IConsultaLicenciaRepository>(falso);
        s.AddSingleton<IReloj>(falso);
    })).CreateClient();

    private static Task<HttpResponseMessage> Consultar(HttpClient cliente, int licencia = 990201, string clave = Clave) =>
        cliente.PostAsJsonAsync(new Uri(Ruta, UriKind.Relative), new { licencia, clave });

    private static Task<HttpResponseMessage> Cambiar(HttpClient cliente, object cambio) =>
        cliente.PostAsJsonAsync(new Uri(Ruta + "/cambios", UriKind.Relative), cambio);

    private static async Task<FichaLicenciaDto> Ficha(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<FichaLicenciaDto>())!;
    }

    [Fact]
    public async Task Con_la_licencia_y_la_clave_devuelve_la_ficha_sin_la_clave_ni_la_cuenta_entera()
    {
        var falso = new Falso();
        var r = await Consultar(Cliente(falso));
        var texto = await r.Content.ReadAsStringAsync();
        var f = await Ficha(r);

        Assert.True(r.Headers.CacheControl?.NoStore);
        Assert.DoesNotContain(Clave, texto, StringComparison.Ordinal);
        Assert.DoesNotContain("1111", texto, StringComparison.Ordinal);
        Assert.Equal("•••• 4567", f.Datos.Cuenta);
        Assert.Equal("ROSA PRUEBA EJEMPLO", f.Nombre);
        Assert.Equal("https://www.padelfederacion.es/gESTION/Fotos/990201.jpg", f.FotoUrl);
        Assert.True(f.RecibeComunicaciones);
        Assert.Equal(["J", "T"], f.Licencias.Select(l => l.Tipo));
        Assert.True(f.Licencias[0].Tramitada);
        Assert.Equal("CLUB UNO", f.Licencias[0].ClubAutonomico);
        Assert.False(f.Licencias[1].Tramitada);
        Assert.Equal("Monitor", f.Licencias[1].TipoTecnico);
        Assert.Equal("No presentado", Assert.Single(f.Sanciones).Sancion);
        Assert.Equal(990201, falso.LicenciaHistorico);
        Assert.Equal(("Primera", "Campeón/a"), (f.Historico[0].Nivel, f.Historico[0].Ronda));
        Assert.Equal(("Previa 3.ª", null), (f.Historico[1].Nivel, f.Historico[1].Ronda));
        Assert.Empty(falso.Guardados);
    }

    [Fact]
    public async Task Tambien_se_entra_con_la_licencia_de_tecnico()
    {
        Assert.Equal(990201, (await Ficha(await Consultar(Cliente(new Falso()), 5001))).Licencias[0].Numero);
    }

    [Fact]
    public async Task Sin_domiciliacion_no_dice_la_cuenta()
    {
        var falso = new Falso();
        falso.Ficha = falso.Ficha with { Fp = "T" };
        Assert.Null((await Ficha(await Consultar(Cliente(falso)))).Datos.Cuenta);
    }

    [Fact]
    public async Task Con_otra_clave_da_401_y_tras_cinco_fallos_se_bloquea()
    {
        var cliente = Cliente(new Falso());
        for (var i = 0; i < IntentosClave.Maximo; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Consultar(cliente, clave: "otra")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Consultar(cliente)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Cambiar(cliente, new { licencia = 990201, clave = Clave, recibeComunicaciones = false })).StatusCode);
    }

    [Fact]
    public async Task Sin_licencia_o_sin_clave_da_400()
    {
        var cliente = Cliente(new Falso());
        Assert.Equal(HttpStatusCode.BadRequest, (await Consultar(cliente, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Consultar(cliente, clave: " ")).StatusCode);
    }

    [Theory]
    [InlineData(2031, "S", "Absoluta", 5, true, "PRUEBA")]
    [InlineData(2031, "S", "Absoluta", 19, true, "ESPAÑOLA")]   // La Rioja la expide la FEP
    [InlineData(2031, "S", "Semestral", 5, false, null)]        // no es anual
    [InlineData(2031, "N", "Absoluta", 5, false, null)]         // sin tramitar
    [InlineData(2030, "S", "Absoluta", 5, false, null)]         // de otro año
    public async Task El_carne_es_de_la_licencia_anual_tramitada_este_ano(int anio, string tramitado, string categoria, int federacion, bool disponible, string? expide)
    {
        var falso = new Falso();
        falso.Jugador = falso.Jugador with { Anio = anio, Tramitado = tramitado, Categoria = categoria, Federacion = federacion };
        var carne = (await Ficha(await Consultar(Cliente(falso)))).Carne;

        Assert.Equal(disponible, carne.Disponible);
        Assert.Equal(expide, carne.Expide);
        Assert.Equal(disponible ? new DateOnly(2031, 12, 31) : null, carne.ValidoHasta);
        Assert.Equal(disponible, carne.Motivo is null);
    }

    [Fact]
    public async Task Las_inscripciones_dicen_como_va_el_torneo()
    {
        var falso = new Falso();
        falso.Inscripciones.AddRange(
        [
            new(1, "ABIERTO", "Absoluta", new(2031, 5, 20), new(2031, 5, 24), new(2031, 5, 1, 12, 0, 0)),
            new(2, "CERRADO", "Absoluta", new(2031, 5, 2), new(2031, 5, 4), new(2031, 4, 25)),
            new(3, "EN JUEGO", "Absoluta", new(2031, 5, 1), new(2031, 5, 1), new(2031, 4, 20)),
        ]);
        Assert.Equal(["abierta", "cerrada", "en-juego"], (await Ficha(await Consultar(Cliente(falso)))).Inscripciones.Select(i => i.Estado));
    }

    [Fact]
    public async Task Cambia_la_clave_las_comunicaciones_y_el_club_nacional()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        var f = await Ficha(await Cambiar(cliente, new { licencia = 990201, clave = Clave, claveNueva = "Nueva2031", recibeComunicaciones = false, idClubNacional = "0500003" }));

        Assert.False(f.RecibeComunicaciones);
        Assert.Equal("CLUB TRES", f.ClubNacional!.Nombre);
        Assert.Equal(new CambiosFicha("Nueva2031", false, new("0500003", "CLUB TRES", "Haro")), Assert.Single(falso.Guardados));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Consultar(cliente)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Consultar(cliente, clave: "Nueva2031")).StatusCode);
    }

    [Theory]
    [InlineData("corta12")]
    [InlineData("demasiado12")]
    [InlineData("con espa1")]
    [InlineData("contraseña")]
    public async Task La_clave_nueva_tiene_de_8_a_10_letras_o_numeros(string nueva)
    {
        var falso = new Falso();
        Assert.Equal(HttpStatusCode.BadRequest, (await Cambiar(Cliente(falso), new { licencia = 990201, clave = Clave, claveNueva = nueva })).StatusCode);
        Assert.Empty(falso.Guardados);
    }

    [Fact]
    public async Task No_cambia_nada_sin_la_clave_actual_ni_con_un_club_que_no_esta_en_la_lista_ni_sin_cambios()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Cambiar(cliente, new { licencia = 990201, clave = "otra", claveNueva = "Nueva2031" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Cambiar(cliente, new { licencia = 990201, clave = Clave, idClubNacional = "9999999" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Cambiar(cliente, new { licencia = 990201, clave = Clave })).StatusCode);
        Assert.Empty(falso.Guardados);
    }

    [Theory]
    [InlineData(2031, "S", "812", false)]   // ya ha jugado con un equipo
    [InlineData(2031, "N", "", false)]      // sin tramitar
    [InlineData(2030, "S", "", false)]      // de otro año
    [InlineData(2031, "S", "0", true)]
    public async Task El_club_nacional_solo_se_cambia_con_la_licencia_del_ano_y_sin_haber_jugado(int anio, string tramitado, string torneo, bool sePuede)
    {
        var falso = new Falso();
        falso.Jugador = falso.Jugador with { Anio = anio, Tramitado = tramitado, TorneoNac = torneo };
        var cliente = Cliente(falso);
        var club = (await Ficha(await Consultar(cliente))).ClubNacional!;

        Assert.Equal(sePuede, club.SePuedeCambiar);
        Assert.Equal(sePuede ? ["0500003"] : [], club.Clubes.Select(c => c.IdClub));   // sin el que ya tiene
        Assert.Equal(sePuede ? HttpStatusCode.OK : HttpStatusCode.Conflict,
            (await Cambiar(cliente, new { licencia = 990201, clave = Clave, idClubNacional = "0500003" })).StatusCode);
    }

    [Fact]
    public async Task Si_ya_ha_jugado_o_puntuado_aunque_no_este_fijado_en_la_licencia_no_cambia_de_club()
    {
        var falso = new Falso { Uso = new(true, null) };
        var cliente = Cliente(falso);

        Assert.Contains("ligado/a a ese club hasta el 31 de diciembre de 2031", (await Ficha(await Consultar(cliente))).ClubNacional!.Motivo, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, (await Cambiar(cliente, new { licencia = 990201, clave = Clave, idClubNacional = "0500003" })).StatusCode);
        Assert.Empty(falso.Guardados);
    }

    [Theory]
    [InlineData("CLUB DOS", false)]
    [InlineData(null, true)]   // se quedó sin club: puede elegir uno
    public async Task Solo_se_cambia_de_club_una_vez_al_ano(string? actual, bool sePuede)
    {
        var falso = new Falso { Uso = new(false, new DateTime(2031, 3, 4)) };
        falso.Jugador = falso.Jugador with { ClubNacional = actual, IdClubNacional = actual is null ? null : "0500002" };
        var cliente = Cliente(falso);
        var club = (await Ficha(await Consultar(cliente))).ClubNacional!;

        Assert.Equal(sePuede ? null : "Ya cambiaste de club el 04/03/2031 y solo se permite un cambio al año. Podrás volver a cambiarlo en 2032.", club.Motivo);
        Assert.Equal(sePuede ? HttpStatusCode.OK : HttpStatusCode.Conflict,
            (await Cambiar(cliente, new { licencia = 990201, clave = Clave, idClubNacional = "0500003" })).StatusCode);
    }

    [Fact]
    public async Task Elegir_el_club_que_ya_tiene_no_gasta_el_cambio()
    {
        var falso = new Falso();
        Assert.Equal(HttpStatusCode.BadRequest, (await Cambiar(Cliente(falso), new { licencia = 990201, clave = Clave, idClubNacional = "0500002" })).StatusCode);
        Assert.Empty(falso.Guardados);
    }

    [Fact]
    public async Task Si_juega_con_un_equipo_mientras_cambia_el_club_da_409()
    {
        var falso = new Falso { Guarda = false };
        Assert.Equal(HttpStatusCode.Conflict, (await Cambiar(Cliente(falso), new { licencia = 990201, clave = Clave, idClubNacional = "0500003" })).StatusCode);
    }
}
