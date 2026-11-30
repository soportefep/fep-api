using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Api.Tests.Soporte;
using FEP.Application.Asistente;
using FEP.Application.Comun;
using FEP.Application.Rankings;
using FEP.Contracts.Asistente;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Asistente;

/// <summary>
/// POST /api/v1/asistente/chat y sus piezas sin red: el corpus (Contenidos/asistente), las herramientas con un
/// repositorio de rankings falso, las instrucciones, el presupuesto y la validación, los errores y el límite de
/// peticiones del endpoint con un asistente falso. La llamada real a Claude no se prueba aquí (necesita clave y red).
/// </summary>
public sealed class AsistenteTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Ruta = "/api/v1/asistente/chat";

    // --- Corpus ------------------------------------------------------------------------------------------------------

    [Fact]
    public void El_corpus_carga_los_documentos_sin_DNI()
    {
        var corpus = fabrica.Services.GetRequiredService<ICorpusNormativa>();

        Assert.True(corpus.Documentos.Count(d => !d.SinTexto) >= 60);
        Assert.Contains("reglamentos", corpus.Categorias);
        Assert.Contains("memorias", corpus.Categorias);
        var texto = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Contenidos", "asistente", "corpus.json"));
        Assert.DoesNotMatch(@"\b([XYZ]\d{7}|\d{8})[A-Z]\b", texto);
    }

    [Theory]
    [InlineData("reglamento disciplina sanciones", "reglamentos-reglamentodisciplina2009")]
    [InlineData("tarifas jueces árbitro", "reglamentos-tarifas-jueces-arbitro-fep-2026")]
    [InlineData("estatutos asamblea general miembros", "estatutos-10-g61-estatutos-padel-cd-18-06-2026")]
    public void La_busqueda_encuentra_el_documento_esperado_entre_los_primeros(string consulta, string documento)
    {
        var corpus = fabrica.Services.GetRequiredService<ICorpusNormativa>();

        Assert.Contains(corpus.Buscar(consulta, null, 6), r => r.Documento.Id == documento);
    }

    [Fact]
    public void La_busqueda_filtra_por_categoria_y_no_devuelve_nada_sin_terminos()
    {
        var corpus = fabrica.Services.GetRequiredService<ICorpusNormativa>();

        Assert.All(corpus.Buscar("campeonato de españa", "circulares", 6), r => Assert.Equal("circulares", r.Documento.Categoria));
        Assert.Empty(corpus.Buscar("de la y el", null, 6));
        Assert.Empty(corpus.Buscar("   ", null, 6));
    }

    // --- Herramientas ------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Buscar_documentos_devuelve_fragmentos_con_documento_paginas_y_fuentes()
    {
        var r = await Herramientas().EjecutarAsync(HerramientasAsistente.BuscarDocumentos, Entrada(new { consulta = "reglamento disciplina sanciones" }), default);

        Assert.False(r.EsError);
        Assert.Contains("<fragmento documento=", r.Contenido, StringComparison.Ordinal);
        Assert.NotEmpty(r.Fuentes);
        Assert.All(r.Fuentes, f => Assert.Equal("documento", f.Tipo));
    }

    [Fact]
    public async Task Los_errores_de_entrada_se_devuelven_al_modelo()
    {
        var h = Herramientas();

        Assert.True((await h.EjecutarAsync(HerramientasAsistente.BuscarDocumentos, Entrada(new { consulta = "x", categoria = "recetas" }), default)).EsError);
        Assert.True((await h.EjecutarAsync(HerramientasAsistente.BuscarDocumentos, Entrada(new { }), default)).EsError);
        Assert.True((await h.EjecutarAsync(HerramientasAsistente.ConsultarRanking, Entrada(new { federacion = 0 }), default)).EsError);
        Assert.True((await h.EjecutarAsync(HerramientasAsistente.ConsultarRanking, Entrada(new { tipo = 99 }), default)).EsError);
        Assert.True((await h.EjecutarAsync(HerramientasAsistente.ListarRankings, Entrada(new { federacion = 150 }), default)).EsError);
        Assert.True((await h.EjecutarAsync("otra", Entrada(new { }), default)).EsError);
    }

    [Fact]
    public async Task Listar_documentos_filtra_por_categoria()
    {
        var r = await Herramientas().EjecutarAsync(HerramientasAsistente.ListarDocumentos, Entrada(new { categoria = "estatutos" }), default);

        var documentos = JsonDocument.Parse(r.Contenido).RootElement.EnumerateArray().ToList();
        Assert.NotEmpty(documentos);
        Assert.All(documentos, d => Assert.Equal("estatutos", d.GetProperty("categoria").GetString()));
    }

    [Fact]
    public async Task Los_rankings_y_los_primeros_puestos_salen_de_los_casos_de_uso()
    {
        var h = Herramientas();

        var lista = await h.EjecutarAsync(HerramientasAsistente.ListarRankings, Entrada(new { }), default);
        Assert.Contains("\"tipo\":1", lista.Contenido, StringComparison.Ordinal);

        var primeros = await h.EjecutarAsync(HerramientasAsistente.ConsultarRanking, Entrada(new { tipo = 1, limite = 1 }), default);
        var json = JsonDocument.Parse(primeros.Contenido).RootElement;
        Assert.Equal(2, json.GetProperty("jugadores").GetInt32());
        Assert.Equal("JUGADORA UNO", json.GetProperty("primeros")[0].GetProperty("jugador").GetString());
        Assert.Single(json.GetProperty("primeros").EnumerateArray());
        Assert.Equal(("ranking", "Absoluto femenino", null), (primeros.Fuentes[0].Tipo, primeros.Fuentes[0].Titulo, primeros.Fuentes[0].Detalle));
    }

    [Fact]
    public async Task Con_licencia_da_su_puesto_y_sus_torneos()
    {
        var h = Herramientas();

        var r = await h.EjecutarAsync(HerramientasAsistente.ConsultarRanking, Entrada(new { tipo = 1, licencia = 900002 }), default);
        var json = JsonDocument.Parse(r.Contenido).RootElement;
        Assert.Equal(2, json.GetProperty("puesto").GetProperty("posicion").GetInt32());
        Assert.Equal("Open de prueba", json.GetProperty("torneosRecientes")[0].GetProperty("torneo").GetString());
        Assert.Equal("licencia 900002", r.Fuentes[0].Detalle);
        Assert.DoesNotContain("dni", r.Contenido, StringComparison.OrdinalIgnoreCase);

        var fuera = await h.EjecutarAsync(HerramientasAsistente.ConsultarRanking, Entrada(new { tipo = 1, licencia = 123 }), default);
        Assert.False(fuera.EsError);
        Assert.Contains("no aparece", fuera.Contenido, StringComparison.Ordinal);
    }

    [Fact]
    public void Las_definiciones_tienen_esquema_de_objeto_y_las_instrucciones_el_catalogo()
    {
        var h = Herramientas();
        Assert.All(h.Definiciones, d => Assert.Equal("object", d.Esquema.GetProperty("type").GetString()));
        Assert.Equal(4, h.Definiciones.Select(d => d.Nombre).Distinct().Count());

        var instrucciones = InstruccionesAsistente.Construir(fabrica.Services.GetRequiredService<ICorpusNormativa>().Documentos);
        Assert.Contains(InstruccionesAsistente.MarcaDerivar, instrucciones, StringComparison.Ordinal);
        Assert.Contains("Reglamento", instrucciones, StringComparison.Ordinal);
    }

    // --- Presupuesto -------------------------------------------------------------------------------------------------

    [Fact]
    public void El_presupuesto_se_agota_y_se_renueva_al_dia_siguiente()
    {
        var reloj = new RelojFijo { HoyMadrid = new DateOnly(2026, 11, 17) };
        var presupuesto = new PresupuestoAsistente(new OpcionesAsistente { TokensDiarios = 1000 }, reloj);

        presupuesto.Registrar(999);
        Assert.True(presupuesto.HayPresupuesto());
        presupuesto.Registrar(1);
        Assert.False(presupuesto.HayPresupuesto());

        reloj.HoyMadrid = reloj.HoyMadrid.AddDays(1);
        Assert.True(presupuesto.HayPresupuesto());
        Assert.Equal(0, presupuesto.ConsumidosHoy);
    }

    // --- Endpoint ----------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("{}", "mensajes")]
    [InlineData("{\"mensajes\":[]}", "mensajes")]
    [InlineData("{\"mensajes\":[{\"rol\":\"asistente\",\"texto\":\"hola\"}]}", "mensajes[0].rol")]
    [InlineData("{\"mensajes\":[{\"rol\":\"usuario\",\"texto\":\"a\"},{\"rol\":\"usuario\",\"texto\":\"b\"}]}", "mensajes[0].rol")]
    [InlineData("{\"mensajes\":[{\"rol\":\"usuario\",\"texto\":\"  \"}]}", "mensajes[0].texto")]
    [InlineData("{\"mensajes\":[{\"rol\":\"usuario\",\"texto\":\"hola\"}],\"idioma\":\"fr\"}", "idioma")]
    public async Task Conversaciones_no_validas_devuelven_400(string json, string campo)
    {
        using var app = ConAsistente(new AsistenteFalso());
        using var cliente = app.CreateClient();

        using var respuesta = await cliente.PostAsync(new Uri(Ruta, UriKind.Relative), new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(problema.GetProperty("errors").EnumerateObject(), p => p.Name.Equals(campo, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Una_pregunta_demasiado_larga_devuelve_400()
    {
        using var app = ConAsistente(new AsistenteFalso());
        using var cliente = app.CreateClient();

        using var respuesta = await cliente.PostAsJsonAsync(new Uri(Ruta, UriKind.Relative),
            new PeticionChatDto([new MensajeChatDto("usuario", new string('a', ReglasChat.LongitudMaximaPregunta + 1))], "es"));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Una_conversacion_valida_llega_al_asistente_y_devuelve_su_respuesta_sin_cache()
    {
        var asistente = new AsistenteFalso();
        using var app = ConAsistente(asistente);
        using var cliente = app.CreateClient();

        using var respuesta = await cliente.PostAsJsonAsync(new Uri(Ruta, UriKind.Relative), new PeticionChatDto(
        [
            new MensajeChatDto("usuario", "¿Cuántas pruebas suman en el ranking?"),
            new MensajeChatDto("asistente", "Las 13 mejores."),
            new MensajeChatDto("usuario", "¿Y en veteranos?"),
        ], "es"));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("respuesta", cuerpo.GetProperty("texto").GetString());
        Assert.False(cuerpo.GetProperty("derivar").GetBoolean());
        Assert.Equal(3, asistente.Recibida!.Mensajes!.Count);
        Assert.True(respuesta.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Si_el_asistente_no_esta_disponible_devuelve_503_con_el_formulario_de_contacto()
    {
        using var app = ConAsistente(new AsistenteFalso { NoDisponible = true });
        using var cliente = app.CreateClient();

        using var respuesta = await cliente.PostAsJsonAsync(new Uri(Ruta, UriKind.Relative), new PeticionChatDto([new MensajeChatDto("usuario", "hola")], null));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("https://www.padelfederacion.es/Contacto", problema.GetProperty("urlContacto").GetString());
    }

    [Fact]
    public async Task Sin_clave_de_api_el_asistente_real_devuelve_503()
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")))
        {
            return; // en una máquina con la clave en el entorno esta prueba no aplica
        }

        using var cliente = fabrica.CreateClient();

        using var respuesta = await cliente.PostAsJsonAsync(new Uri(Ruta, UriKind.Relative), new PeticionChatDto([new MensajeChatDto("usuario", "hola")], "es"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
    }

    [Fact]
    public async Task Superado_el_limite_por_minuto_devuelve_429_con_retry_after_y_formulario()
    {
        using var app = fabrica.Con(("Asistente:PreguntasPorMinuto", "2"))
            .WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<IAsistente>(_ => new AsistenteFalso())));
        using var cliente = app.CreateClient();
        var peticion = new PeticionChatDto([new MensajeChatDto("usuario", "hola")], "es");

        for (var i = 0; i < 2; i++)
        {
            using var ok = await cliente.PostAsJsonAsync(new Uri(Ruta, UriKind.Relative), peticion);
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        using var respuesta = await cliente.PostAsJsonAsync(new Uri(Ruta, UriKind.Relative), peticion);

        Assert.Equal(HttpStatusCode.TooManyRequests, respuesta.StatusCode);
        Assert.True(respuesta.Headers.Contains("Retry-After"));
        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("https://www.padelfederacion.es/Contacto", problema.GetProperty("urlContacto").GetString());
    }

    // --- Utilidades --------------------------------------------------------------------------------------------------

    private HerramientasAsistente Herramientas() =>
        new(fabrica.Services.GetRequiredService<ICorpusNormativa>(), new ConsultarRankings(new RankingsFalsos()));

    private WebApplicationFactory<Program> ConAsistente(IAsistente asistente) =>
        fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped(_ => asistente)));

    private static Dictionary<string, JsonElement> Entrada(object valor)
    {
        using var documento = JsonDocument.Parse(JsonSerializer.Serialize(valor));
        return documento.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());
    }

    private sealed class AsistenteFalso : IAsistente
    {
        public bool NoDisponible { get; init; }

        public PeticionChatDto? Recibida { get; private set; }

        public Task<RespuestaChatDto> ResponderAsync(PeticionChatDto peticion, CancellationToken ct)
        {
            Recibida = peticion;
            return NoDisponible
                ? throw new AsistenteNoDisponibleException("prueba")
                : Task.FromResult(new RespuestaChatDto("respuesta", [], false, "https://www.padelfederacion.es/Contacto"));
        }
    }

    private sealed class RelojFijo : IReloj
    {
        public DateOnly HoyMadrid { get; set; }

        public DateTimeOffset AhoraUtc => new(HoyMadrid.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

        public DateTimeOffset AhoraMadrid => AhoraUtc;
    }

    /// <summary>Un ranking (federación 0, tipo 1) con dos jugadoras; la 900002 con un torneo.</summary>
    private sealed class RankingsFalsos : IRankingsRepository
    {
        public Task<IReadOnlyList<RankingTipoFila>> TiposAsync(int idFederacion, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<RankingTipoFila>>(idFederacion == 0 ? [new(1, 0, "Absoluto femenino", "PAREJAS", "F", "ABSOLUTO")] : []);

        public Task<IReadOnlyList<RankingTipoFila>> TiposDeJugadorAsync(int licencia, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<RankingTipoFila>>([]);

        public Task<IReadOnlyList<PuestoFila>> ClasificacionAsync(
            int idFederacion, IReadOnlyCollection<int> tipos, int? provinciaClub, int? provinciaFicha, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PuestoFila>>(
            [
                new(1, 900001, 1, "JUGADORA UNO", "00000000T", 10, 1200, 8, 1100),
                new(1, 900002, 2, "JUGADORA DOS", "00000001R", 9, 900, 8, 850),
            ]);

        public Task<IReadOnlyList<PuestoFepFila>> ClasificacionFepAsync(int tipo, CancellationToken ct) => throw new NotSupportedException();

        public Task<(IReadOnlyList<PuestoUnicoFila> Puestos, IReadOnlyList<TorneoSumandoFila> Torneos)> RankingUnicoAsync(int tipo, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PuntosTorneoFila>> PuntosTorneoAsync(int idPrueba, int idFederacion, int tipo, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<int?> FederacionDeJugadorAsync(int licencia, CancellationToken ct) => throw new NotSupportedException();

        public Task<(IReadOnlyList<HistorialFila> Filas, int TorneosAverage)> HistorialAsync(int licencia, int tipo, int idFederacion, CancellationToken ct) =>
            Task.FromResult<(IReadOnlyList<HistorialFila>, int)>(([new(7, 2026, "Open de prueba", new DateTime(2026, 10, 4), "FINAL", null, 300, null, true)], 8));
    }
}
