using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Competicion;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>
/// Cara nueva de los inscritos y cuadros de un torneo (<c>/api/v1/competicion/torneos/{id}/inscritos</c> y
/// <c>…/cuadros</c>): visibilidad como la web pública, números como números, horarios con el desfase de Madrid, sin
/// arrastres entre filas y sin datos personales.
/// </summary>
public sealed class CompeticionTorneoApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private static DesgloseFila Desglose(params (string Columna, object? Valor)[] columnas) =>
        new(columnas.ToDictionary(c => c.Columna, c => c.Valor, StringComparer.OrdinalIgnoreCase));

    private sealed class Falsos : ITorneoCompeticionRepository
    {
        private static TorneoCompeticionFila Torneo(int id) => id switch
        {
            8001 => new(8001, "S", null, "PAREJAS   ", "ABSOLUTO"),
            8002 => new(8002, "N", null, "PAREJAS", "ABSOLUTO"),     // no visible
            8003 => new(8003, "S", "N", "PAREJAS", "PADEL"),         // cuadros ocultos
            8007 => new(8007, "S", null, "EQUIPOS", "ABSOLUTO"),     // por equipos, con los partidos de cada eliminatoria
            _ => new(id, "S", null, "PAREJAS", "PADEL"),
        };

        public Task<InscritosTorneoDatos?> InscritosAsync(int idPrueba, CancellationToken ct)
        {
            if (idPrueba is not (8001 or 8002 or 8004))
            {
                return Task.FromResult<InscritosTorneoDatos?>(null);
            }

            // 8001 (ABSOLUTO): masculino visible; femenino sin fila visible (oculto). 8004 (PADEL): solo las categorías del desglose.
            IReadOnlyList<DesgloseFila> desgloses = [
                Desglose(("Genero", "M"), ("Tipo", "ABSOLUTO"), ("Visible", "S "), ("Borrado", "N")),
                Desglose(("Genero", "M"), ("Tipo", "Cat40"), ("Visible", "S"), ("Borrado", "N")),
                Desglose(("Genero", "F"), ("Tipo", "ABSOLUTO"), ("Visible", "N"), ("Borrado", "N"))];
            IReadOnlyList<InscritoPublicoFila> inscritos = [
                new(11, "M", "ABSOLUTO", null, null, 90m, new DateTime(2026, 11, 2), "Solo ", "Prueba", null, "-", null,
                    0, null, null, null, null, null),
                new(12, "M", "ABSOLUTO", null, null, 150.5m, new DateTime(2026, 11, 3), "Ana", "Ejemplo ", "Prueba", "MAD", 80m,
                    900005, "Óscar", "Ejemplo", null, "AND", 70.5m, Jug1Firmado: true),
                new(13, "F", "ABSOLUTO", null, null, 200m, null, "Eva", "Oculta", null, null, null, 1, "Lía", "Oculta", null, null, null),
                new(14, "M", "Cat40", null, null, null, null, "Veterano", "Uno", null, null, null, 2, "Veterano", "Dos", null, null, null),
                new(15, "M", "SUB23", null, null, 5m, null, "Sin", "Desglose", null, null, null, 3, "Otra", "Cat", null, null, null),
                new(17, "M", "SUB23", null, null, 5m, new DateTime(2026, 11, 2), "Empate", "Primera", null, null, null, 5, "Otra", "Cat", null, null, null),
                new(18, "M", "SUB23", null, null, 5m, new DateTime(2026, 11, 3), "Empate", "Última", null, null, null, 6, "Otra", "Cat", null, null, null),
                new(16, "X", "Primera", 7, "Primera Mixta ", 10m, null, "Liga", "Uno", null, null, 5m, 4, "Liga", "Dos", null, null, 5m)];
            // Coach: desordenados, uno con espacios y otro sin nombre (no sale); la licencia 777001 nunca sale.
            IReadOnlyList<CoachInscritoFila> coaches = [
                new(777002, " Zoe Técnica Prueba ", false), new(777001, "Álvaro Coach Prueba", true), new(777003, "  ", true)];
            return Task.FromResult<InscritosTorneoDatos?>(new(Torneo(idPrueba), desgloses, inscritos, coaches));
        }

        public Task<CuadrosTorneoDatos?> CuadrosAsync(int idPrueba, CancellationToken ct)
        {
            if (idPrueba == 8007)
            {
                // Final entre el equipo 5 (arriba) y el 6 (abajo), 2/1. Partido 2 guardado con el equipo de abajo en Equipo1;
                // partido 3 aún sin alinear (no sale); el 1 repetido (vale el último).
                static PartidoEquiposFila P(int partido, int? e1, int? e2, string? a, string? b, string? c, string? d, int s1a, int s1b, int s2a, int s2b,
                    string? obs1, string gana1) =>
                    new("M", "ABSOLUTO", "Final", 1, 1, 1, partido, e1, e2, a, b, c, d, s1a, s1b, s2a, s2b, null, null, obs1, null, gana1, null);
                return Task.FromResult<CuadrosTorneoDatos?>(new(
                    Torneo(idPrueba), [], [new("M", "ABSOLUTO", "Final", 1)],
                    [new("M", "ABSOLUTO", "Final", 1, 1, 1, 5, null, null, null), new("M", "ABSOLUTO", "Final", 1, 1, 2, 6, null, null, null)],
                    [], [new(5, "CLUB ARRIBA"), new(6, "CLUB ABAJO")], [], new Dictionary<int, string>(), [],
                    [new("M", "ABSOLUTO", "Final", 1, 1, 1, null, "2/1", "S", "N", null, null)],
                    [
                        P(1, 5, 6, "Viejo", "Viejo", "Viejo", "Viejo", 1, 6, 1, 6, null, "0"),
                        P(1, 5, 6, " ANA UNO ", "BEA DOS", "CARLA TRES", "DIANA CUATRO", 7, 6, 6, 2, "--", "1"),
                        P(2, 6, 5, "EVA CINCO", "FE SEIS", "GEMA SIETE", "HELENA OCHO", 6, 3, 6, 4, "Abandono", "1"),
                        P(3, 5, 6, null, null, null, null, 0, 0, 0, 0, "--", "0"),
                    ]));
            }

            if (idPrueba is not (8001 or 8002 or 8003))
            {
                return Task.FromResult<CuadrosTorneoDatos?>(null);
            }

            IReadOnlyList<DesgloseFila> desgloses = [
                Desglose(("Genero", "M"), ("Tipo", "ABSOLUTO"), ("VerPrimera", "S"), ("VerGrupoA", "S"), ("VerSegunda", "N"), ("Consola2", 1), ("Cat2", 1),
                    ("TextoCuadros", "Línea \"uno\"\r\ndos")),
                Desglose(("Genero", "F"), ("Tipo", "ABSOLUTO"), ("VerCuadros", "N"))];
            IReadOnlyList<CuadroTorneoClaveFila> cuadros = [
                new("M", "ABSOLUTO", "Final               ", 1), new("M", "ABSOLUTO", "Final", 2), new("M", "ABSOLUTO", "Consola", 2),
                new("M", "ABSOLUTO", "GrupoA", 1), new("F", "ABSOLUTO", "Final", 1), new("X", "7", "Final", 1)];
            IReadOnlyList<LineaTorneoFila> lineas = [
                // Final de 1ª: semifinales (con un bye y una previa), final y campeón.
                new("M", "ABSOLUTO", "Final               ", 1, 2, 1, 1, "1 ", null, null),
                new("M", "ABSOLUTO", "Final               ", 1, 2, 2, 0, null, null, "E"),
                new("M", "ABSOLUTO", "Final               ", 1, 2, 3, 0, null, "A", null),
                new("M", "ABSOLUTO", "Final               ", 1, 2, 4, 3, "2", null, null),
                new("M", "ABSOLUTO", "Final               ", 1, 1, 1, 1, "1", null, null),
                new("M", "ABSOLUTO", "Final               ", 1, 1, 2, 3, "2", null, null),
                new("M", "ABSOLUTO", "Final               ", 1, 0, 1, 3, "2", null, null),
                // 2ª (oculta por VerSegunda) y su consolación (espejo).
                new("M", "ABSOLUTO", "Final", 2, 1, 1, 1, null, null, null),
                new("M", "ABSOLUTO", "Consola", 2, 1, 1, 1, null, null, null),
                // Grupo de 3 parejas: un partido por jornada.
                new("M", "ABSOLUTO", "GrupoA", 1, 1, 1, 1, null, null, null), new("M", "ABSOLUTO", "GrupoA", 1, 1, 2, 3, null, null, null),
                new("M", "ABSOLUTO", "GrupoA", 1, 2, 1, 1, null, null, null), new("M", "ABSOLUTO", "GrupoA", 1, 2, 2, 4, null, null, null),
                new("F", "ABSOLUTO", "Final", 1, 1, 1, 9, null, null, null),
                new("X", "7", "Final", 1, 1, 1, 1, null, null, null)];
            IReadOnlyList<JugadorCuadroFila> jugadores = [
                new("M", "ABSOLUTO", 1, 2, "Bea B"), new("M", "ABSOLUTO", 1, 1, "Ana A"),
                new("M", "ABSOLUTO", 3, 1, "Eva E"), new("M", "ABSOLUTO", 3, 2, "Fer F"), new("M", "ABSOLUTO", 4, 1, "Gil G")];
            IReadOnlyList<HorarioTorneoFila> horarios = [
                new("M", "ABSOLUTO", "Final", 1, 1, 1, 77, new DateTime(2027, 1, 12, 18, 30, 0), "Pista central ", "1 ", null, "S"),
                new("M", "ABSOLUTO", "Final", 1, 2, 2, 76, new DateTime(2027, 7, 11, 10, 0, 0), null, null, null, "N")];
            IReadOnlyList<ResultadoTorneoFila> resultados = [
                new("M", "ABSOLUTO", "Final", 1, 2, 1, 78, "6/4 6/3", "S", "N", null, null),
                new("M", "ABSOLUTO", "Final", 1, 1, 1, 77, "6/4 y lesión", "N", "S", "lesión--", null),
                new("M", "ABSOLUTO", "GrupoA", 1, 1, 1, null, "W.O.", "S", "N", null, null)];
            return Task.FromResult<CuadrosTorneoDatos?>(new(
                Torneo(idPrueba), desgloses, cuadros, lineas, jugadores, [], [new("M", "ABSOLUTO", "GrupoA", 1, "Grupo A ")],
                new Dictionary<int, string> { [7] = "Primera Mixta " }, horarios, resultados));
        }

        public Task<EquiposTorneoDatos?> EquiposAsync(int idPrueba, CancellationToken ct)
        {
            switch (idPrueba)
            {
                case 8004:
                    return Task.FromResult<EquiposTorneoDatos?>(new(Torneo(idPrueba), [], []));   // torneo sin equipos
                case 8005:
                    // Copa por comunidades: categorías por PuntosInicio, solo los aceptados y la comunidad de Grupo2.
                    return Task.FromResult<EquiposTorneoDatos?>(new(Torneo(idPrueba), [
                        new(20, "M", "PADEL SINEU", "Padel Sineu", 0m, 0, null, 17, 1, "S", "OTRA"),
                        new(21, "M", "CLUB INTERNACIONAL", "Club Internacional", 236m, 0, null, 1, 1, "S"),
                        new(22, "M", null, "Club Segunda", 10m, 2, null, 99, 2, "S", "ARAGÓN"),
                        new(23, "M", "No aceptado", "Club Fuera", 50m, 0, null, 1, 1, "N"),
                        new(24, "F", "Femenino", "Club F", 5m, 0, null, 6, 1, "S ")], [], "AUTONOMICA"));
                case 8006:
                    // Liga autonómica: el equipo es su federación; los de menores, por grupo.
                    return Task.FromResult<EquiposTorneoDatos?>(new(Torneo(idPrueba), [
                        new(30, "M", null, null, 1m, 1, 20, Federacion: "Federación Madrileña"),
                        new(31, "M", " ", "Club X", 2m, 0, null, Federacion: "Federación Aragonesa")], [], " autonomica "));
                case not (8001 or 8002):
                    return Task.FromResult<EquiposTorneoDatos?>(null);
            }

            // 8001: femenino y masculino desordenados; un equipo sin nombre (sale el del club), uno sin club y dos del mismo club.
            IReadOnlyList<EquipoInscritoFila> equipos = [
                new(10, "F", "Club Uno Femenino ", "Club Uno", 300m),
                new(11, "M", "  ", "Club Dos ", 150m, Comunidad: "ANDALUCIA", Capitan: " CAPITANA DE PRUEBA ", FechaInsc: new DateTime(2026, 12, 16, 9, 5, 0)),
                new(12, "M", "Selección de Madrid", null, 900m),
                new(13, "M", "Empate", "Club Tres", 150m),
                new(14, "M", null, "Club Dos", 10m, NumEquipo: 2)];
            IReadOnlyList<JugadorEquipoPublicoFila> jugadores = [
                new(11, "Luis", "Ejemplo", null, "MAD", 50m),
                new(11, "Ana ", "Prueba", "Ensayo", "-", 100m, 123456, "CAT35 ", IdTJ: 2295043, Firmado: true),
                new(12, "Óscar", "Canario", null, null, null)];
            // Máximo de jugadores del desglose: solo el masculino (el femenino no lo tiene).
            return Task.FromResult<EquiposTorneoDatos?>(new(Torneo(idPrueba), equipos, jugadores, MaxJugadores: new Dictionary<string, int> { ["M"] = 20 },
                Coaches: [new(11, 1, " COACH DE PRUEBA ", true, true, false)]));
        }
    }

    [Fact]
    public async Task Los_equipos_salen_por_genero_y_club_y_sin_datos_de_contacto()
    {
        var respuesta = await Api().CreateClient().GetStringAsync(new Uri("/api/v1/competicion/torneos/8001/equipos", UriKind.Relative));
        var json = JsonDocument.Parse(respuesta).RootElement;
        var grupos = json.GetProperty("grupos");

        Assert.Equal(["M", "F"], grupos.EnumerateArray().Select(g => g.GetProperty("genero").GetString()));
        Assert.Equal("Masculino", grupos[0].GetProperty("nombre").GetString());
        Assert.Equal(JsonValueKind.Null, grupos[0].GetProperty("categoria").ValueKind);
        Assert.Equal(20, grupos[0].GetProperty("maxJugadores").GetInt32());
        Assert.Equal(JsonValueKind.Null, grupos[1].GetProperty("maxJugadores").ValueKind);
        var masculinos = grupos[0].GetProperty("equipos");
        // Por club (o por nombre, si no tiene) y número de equipo, como la web pública.
        Assert.Equal([11, 14, 13, 12], masculinos.EnumerateArray().Select(e => e.GetProperty("id").GetInt32()));
        Assert.Equal("Selección de Madrid", masculinos[3].GetProperty("nombre").GetString());
        Assert.Equal(JsonValueKind.Null, masculinos[3].GetProperty("club").ValueKind);
        // Sin nombre de equipo: el del club (con su número si el club lleva más de uno), y la comunidad del club.
        Assert.Equal("Club Dos", masculinos[0].GetProperty("nombre").GetString());
        Assert.Equal("ANDALUCIA", masculinos[0].GetProperty("comunidad").GetString());
        Assert.Equal("Club Dos - Equipo 2", masculinos[1].GetProperty("nombre").GetString());
        // La fecha de inscripción, como la columna «Fecha» de la web actual; null si no consta.
        Assert.Equal(new DateTime(2026, 12, 16, 9, 5, 0), masculinos[0].GetProperty("fechaInscripcion").GetDateTime());
        Assert.Equal(JsonValueKind.Null, masculinos[1].GetProperty("fechaInscripcion").ValueKind);
        var jugadores = masculinos[0].GetProperty("jugadores");
        Assert.Equal(["Ana Prueba Ensayo", "Luis Ejemplo"], jugadores.EnumerateArray().Select(j => j.GetProperty("nombre").GetString()));
        Assert.Equal(JsonValueKind.Null, jugadores[0].GetProperty("federacion").ValueKind);   // «-» = sin federación
        Assert.Equal("MAD", jugadores[1].GetProperty("federacion").GetString());
        // Como el listado en Excel de la web: licencia y categoría por edad de cada jugador y el nombre del capitán/a.
        Assert.Equal(123456, jugadores[0].GetProperty("licencia").GetInt32());
        Assert.Equal("CAT35", jugadores[0].GetProperty("categoria").GetString());
        Assert.False(jugadores[1].TryGetProperty("licencia", out _));   // sin licencia, ni el campo
        // Para los enlaces de firmar las autorizaciones y del certificado: su número de inscripción y si ha firmado.
        Assert.Equal(2295043, jugadores[0].GetProperty("idInscripcion").GetInt32());
        Assert.True(jugadores[0].GetProperty("firmado").GetBoolean());
        Assert.False(jugadores[1].TryGetProperty("idInscripcion", out _));
        Assert.False(jugadores[1].TryGetProperty("firmado", out _));
        Assert.Equal("CAPITANA DE PRUEBA", masculinos[0].GetProperty("capitan").GetString());
        // Su coach (Coach a Coach5), con las tres comprobaciones de la web actual y sin el número de licencia.
        var coach = Assert.Single(masculinos[0].GetProperty("coaches").EnumerateArray());
        Assert.Equal("COACH DE PRUEBA", coach.GetProperty("nombre").GetString());
        Assert.True(coach.GetProperty("licenciaAlDia").GetBoolean());
        Assert.True(coach.GetProperty("registroTecnicos").GetBoolean());
        Assert.False(coach.GetProperty("firmado").GetBoolean());
        Assert.Equal(1, coach.EnumerateObject().Count(p => p.Name != "nombre" && p.Name.Contains("licencia", StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(0, masculinos[1].GetProperty("coaches").GetArrayLength());
        // Nada de contacto.
        foreach (var prohibido in new[] { "telefono", "email", "dni", "fechaNac", "clave" })
        {
            Assert.DoesNotContain($"\"{prohibido}\"", respuesta, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Un_torneo_sin_equipos_da_la_lista_vacia_y_uno_oculto_o_inexistente_404()
    {
        Assert.Equal(0, (await Get("/api/v1/competicion/torneos/8004/equipos")).GetProperty("grupos").GetArrayLength());
        foreach (var id in new[] { 8002, 9999 })
        {
            var r = await Api().CreateClient().GetAsync(new Uri($"/api/v1/competicion/torneos/{id}/equipos", UriKind.Relative));
            Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        }
    }

    [Fact]
    public async Task En_una_copa_por_comunidades_salen_por_categoria_solo_los_aceptados_y_con_su_comunidad()
    {
        var grupos = (await Get("/api/v1/competicion/torneos/8005/equipos")).GetProperty("grupos");

        Assert.Equal(["Masculino · Primera categoría", "Masculino · Segunda categoría", "Femenino · Primera categoría"],
            grupos.EnumerateArray().Select(g => g.GetProperty("nombre").GetString()));
        Assert.Equal("Primera categoría", grupos[0].GetProperty("categoria").GetString());
        var primera = grupos[0].GetProperty("equipos");
        // Sin el no aceptado (23); por club.
        Assert.Equal([21, 20], primera.EnumerateArray().Select(e => e.GetProperty("id").GetInt32()));
        // La comunidad que representa (Grupo2) manda sobre la de su club.
        Assert.Equal(["MADRID", "BALEARES"], primera.EnumerateArray().Select(e => e.GetProperty("comunidad").GetString()));
        var segunda = grupos[1].GetProperty("equipos")[0];
        // Grupo2 desconocido: la comunidad del club. En la copa el nombre es el del club aunque sea «AUTONOMICA».
        Assert.Equal("ARAGÓN", segunda.GetProperty("comunidad").GetString());
        Assert.Equal("Club Segunda - Equipo 2", segunda.GetProperty("nombre").GetString());
        Assert.Equal("ANDALUCIA", grupos[2].GetProperty("equipos")[0].GetProperty("comunidad").GetString());
    }

    [Fact]
    public async Task En_una_liga_autonomica_el_equipo_es_su_federacion_y_los_de_menores_van_por_grupo()
    {
        var grupos = (await Get("/api/v1/competicion/torneos/8006/equipos")).GetProperty("grupos");

        Assert.Equal(["Masculino", "Masculino · Cadete"], grupos.EnumerateArray().Select(g => g.GetProperty("nombre").GetString()));
        Assert.Equal("Federación Aragonesa", grupos[0].GetProperty("equipos")[0].GetProperty("nombre").GetString());
        Assert.Equal("Federación Madrileña - Equipo 1", grupos[1].GetProperty("equipos")[0].GetProperty("nombre").GetString());
    }

    private WebApplicationFactory<Program> Api() => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        s.AddSingleton<ITorneoCompeticionRepository>(new Falsos())));

    private async Task<JsonElement> Get(string ruta) =>
        await Api().CreateClient().GetFromJsonAsync<JsonElement>(new Uri(ruta, UriKind.Relative));

    [Fact]
    public async Task Los_inscritos_salen_por_categoria_visible_de_mas_a_menos_puntos()
    {
        var inscritos = await Get("/api/v1/competicion/torneos/8001/inscritos");
        var categorias = inscritos.GetProperty("categorias");

        Assert.Equal(8001, inscritos.GetProperty("idTorneo").GetInt32());
        // Absoluta primero; el género femenino no tiene desglose visible; en ABSOLUTO la categoría sin desglose (SUB23)
        // sale (como Camp_Parejas_Inscritos, que lista todo el género); la de liga, con su nombre.
        Assert.Equal(["ABSOLUTO/M", "Cat40/M", "SUB23/M", "7/X"],
            categorias.EnumerateArray().Select(c => c.GetProperty("categoria").GetString() + "/" + c.GetProperty("genero").GetString()));
        Assert.Equal(["Absoluta masculina", "Categoría +40 años masculina", "SUB23 masculina", "Primera Mixta"],
            categorias.EnumerateArray().Select(c => c.GetProperty("nombre").GetString()));

        var parejas = categorias[0].GetProperty("parejas");
        Assert.Equal([12, 11], parejas.EnumerateArray().Select(p => p.GetProperty("idPareja").GetInt32()));
        var primera = parejas[0];
        Assert.Equal(150.5m, primera.GetProperty("puntos").GetDecimal());
        Assert.Equal(new DateTime(2026, 11, 3), primera.GetProperty("fechaInscripcion").GetDateTime());
        var jugador = primera.GetProperty("jugadores")[0];
        Assert.Equal("Ana Ejemplo Prueba", jugador.GetProperty("nombre").GetString());
        Assert.Equal("MAD", jugador.GetProperty("federacion").GetString());
        Assert.Equal(80m, jugador.GetProperty("puntos").GetDecimal());
        Assert.Equal(JsonValueKind.Null, jugador.GetProperty("ranking").ValueKind);
        // Quién ha firmado las cláusulas de la inscripción (para los enlaces de firmar y del certificado de participación).
        Assert.True(jugador.GetProperty("firmado").GetBoolean());
        Assert.False(primera.GetProperty("jugadores")[1].GetProperty("firmado").GetBoolean());
        // Busca pareja: un solo jugador; federación «-» → null.
        var sola = parejas[1].GetProperty("jugadores");
        Assert.Equal(1, sola.GetArrayLength());
        Assert.Equal(("Solo Prueba", JsonValueKind.Null), (sola[0].GetProperty("nombre").GetString(), sola[0].GetProperty("federacion").ValueKind));
    }

    [Fact]
    public async Task Con_los_mismos_puntos_va_antes_la_ultima_pareja_inscrita()
    {
        // Como Camp_Parejas_Inscritos.asp (PtPareja DESC, FechaInscripcion DESC); la que no tiene fecha, detrás.
        var sub23 = (await Get("/api/v1/competicion/torneos/8001/inscritos")).GetProperty("categorias")[2];

        Assert.Equal([18, 17, 15], sub23.GetProperty("parejas").EnumerateArray().Select(p => p.GetProperty("idPareja").GetInt32()));
    }

    [Theory]
    [InlineData("Primera categoría", "M", "Primera categoría masculina")]
    [InlineData("Primera categoría", "F", "Primera categoría femenina")]
    [InlineData("CADETE FEMENINO", "F", "CADETE FEMENINO")]
    [InlineData("MASCULINA", "M", "MASCULINA")]
    [InlineData("Primera Mixta", "X", "Primera Mixta")]
    public void La_categoria_de_una_liga_dice_si_es_masculina_o_femenina(string nombre, string genero, string esperado) =>
        Assert.Equal(esperado, ConsultarCompeticionTorneo.NombreCategoriaLiga(nombre, genero));

    [Fact]
    public async Task Los_inscritos_no_llevan_datos_personales()
    {
        var json = await Api().CreateClient().GetStringAsync(new Uri("/api/v1/competicion/torneos/8001/inscritos", UriKind.Relative));

        foreach (var campo in new[] { "dni", "telefono", "telf", "email", "fechaNac", "nacimiento", "licencia", "idFicha", "777001" })
        {
            Assert.DoesNotContain(campo, json, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Los_coach_inscritos_salen_por_nombre_con_si_han_aceptado_las_clausulas()
    {
        var inscritos = await Get("/api/v1/competicion/torneos/8001/inscritos");

        var coaches = inscritos.GetProperty("coaches").EnumerateArray()
            .Select(c => (c.GetProperty("nombre").GetString(), c.GetProperty("aceptaClausulas").GetBoolean())).ToList();
        Assert.Equal([("Álvaro Coach Prueba", true), ("Zoe Técnica Prueba", false)], coaches);
    }

    [Fact]
    public async Task Fuera_de_ABSOLUTO_solo_salen_las_categorias_del_desglose()
    {
        var categorias = (await Get("/api/v1/competicion/torneos/8004/inscritos")).GetProperty("categorias");

        Assert.Equal(["ABSOLUTO", "Cat40", "7"], categorias.EnumerateArray().Select(c => c.GetProperty("categoria").GetString()));
    }

    [Theory]
    [InlineData("8002/inscritos")]   // no visible
    [InlineData("9999/inscritos")]   // no existe
    [InlineData("8002/cuadros")]
    [InlineData("9999/cuadros")]
    [InlineData("0/cuadros")]
    public async Task Un_torneo_oculto_o_inexistente_es_404(string ruta)
    {
        var respuesta = await Api().CreateClient().GetAsync(new Uri("/api/v1/competicion/torneos/" + ruta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Los_cuadros_visibles_salen_con_rondas_partidos_horarios_y_campeon()
    {
        var cuadros = await Get("/api/v1/competicion/torneos/8001/cuadros");

        // Ocultos: la 2ª (VerSegunda = N), su consolación espejo y todo el femenino (VerCuadros = N).
        Assert.Equal(["Final/1", "GrupoA/1", "Final/1"],
            cuadros.EnumerateArray().Select(c => c.GetProperty("fase").GetString() + "/" + c.GetProperty("nivel").GetInt32()));

        var final = cuadros[0];
        Assert.Equal("ABSOLUTO - MASCULINO - 1ª Categoría", final.GetProperty("titulo").GetString());
        Assert.Equal("Línea \"uno\"\r\ndos", final.GetProperty("observaciones").GetString());
        Assert.Equal(["Semifinales", "Final"], final.GetProperty("rondas").EnumerateArray().Select(r => r.GetProperty("nombre").GetString()));

        var semis = final.GetProperty("rondas")[0];
        Assert.Equal(2, semis.GetProperty("avance").GetInt32());
        var s1 = semis.GetProperty("partidos")[0];
        Assert.Equal(["Ana A", "Bea B"], s1.GetProperty("pareja1").GetProperty("jugadores").EnumerateArray().Select(j => j.GetString()));
        Assert.Equal(1, s1.GetProperty("pareja1").GetProperty("cabezaDeSerie").GetInt32());
        Assert.Equal(["BYE"], s1.GetProperty("pareja2").GetProperty("jugadores").EnumerateArray().Select(j => j.GetString()));
        Assert.Equal(JsonValueKind.Null, s1.GetProperty("pareja2").GetProperty("idPareja").ValueKind);
        Assert.Equal((1, "6/4 6/3", 78), (s1.GetProperty("ganador").GetInt32(), s1.GetProperty("resultado").GetString(), s1.GetProperty("idPartido").GetInt32()));
        Assert.Equal(JsonValueKind.Null, s1.GetProperty("horario").ValueKind);
        var s2 = semis.GetProperty("partidos")[1];
        Assert.Equal(["PREVIA A"], s2.GetProperty("pareja1").GetProperty("jugadores").EnumerateArray().Select(j => j.GetString()));
        // Horario de verano: +02:00. Sin resultado ni incidencia (no se arrastran de otro partido).
        Assert.Equal("2027-07-11T10:00:00+02:00", s2.GetProperty("horario").GetString());
        Assert.Equal(JsonValueKind.Null, s2.GetProperty("ganador").ValueKind);
        Assert.Equal(JsonValueKind.Null, s2.GetProperty("incidencia").ValueKind);

        var laFinal = final.GetProperty("rondas")[1].GetProperty("partidos")[0];
        Assert.Equal("2027-01-12T18:30:00+01:00", laFinal.GetProperty("horario").GetString());
        Assert.Equal(("Pista central", "1", true), (laFinal.GetProperty("lugar").GetString(), laFinal.GetProperty("pista").GetString(), laFinal.GetProperty("streaming").GetBoolean()));
        Assert.Equal((2, "6/4 y lesión", "lesión"), (laFinal.GetProperty("ganador").GetInt32(), laFinal.GetProperty("resultado").GetString(), laFinal.GetProperty("incidencia").GetString()));
        Assert.Equal(JsonValueKind.Null, laFinal.GetProperty("streamingUrl").ValueKind);
        Assert.Equal((3, 1), (final.GetProperty("campeon").GetProperty("idPareja").GetInt32(), final.GetProperty("finalista").GetProperty("idPareja").GetInt32()));
    }

    [Fact]
    public async Task Cada_grupo_es_un_cuadro_con_sus_jornadas_y_la_liga_lleva_el_nombre_de_su_categoria()
    {
        var cuadros = await Get("/api/v1/competicion/torneos/8001/cuadros");
        var grupo = cuadros[1];

        Assert.Equal("ABSOLUTO - MASCULINO - Grupo A", grupo.GetProperty("titulo").GetString());
        // 3 parejas distintas (1, 3, 4): «Jornada n» por partido, en orden ascendente; sin campeón.
        Assert.Equal(["Jornada 1", "Jornada 2"], grupo.GetProperty("rondas").EnumerateArray().Select(r => r.GetProperty("nombre").GetString()));
        var partido = grupo.GetProperty("rondas")[0].GetProperty("partidos")[0];
        Assert.Equal((1, 3), (partido.GetProperty("pareja1").GetProperty("idPareja").GetInt32(), partido.GetProperty("pareja2").GetProperty("idPareja").GetInt32()));
        Assert.Equal("W.O.", partido.GetProperty("resultado").GetString());
        Assert.Equal(JsonValueKind.Null, partido.GetProperty("idPartido").ValueKind);
        Assert.Equal(JsonValueKind.Null, grupo.GetProperty("campeon").ValueKind);

        Assert.Equal("Primera Mixta - MIXTO - Cuadro Final", cuadros[2].GetProperty("titulo").GetString());
    }

    [Fact]
    public async Task Por_equipos_cada_eliminatoria_lleva_sus_partidos_con_las_parejas_en_el_lado_de_su_equipo()
    {
        var cuadros = await Get("/api/v1/competicion/torneos/8007/cuadros");
        var final = cuadros[0].GetProperty("rondas")[0].GetProperty("partidos")[0];
        Assert.Equal(["CLUB ARRIBA"], final.GetProperty("pareja1").GetProperty("jugadores").EnumerateArray().Select(j => j.GetString()));

        var partidos = final.GetProperty("enfrentamiento");
        Assert.Equal(2, partidos.GetArrayLength());   // el 3 aún no se ha alineado
        static string[] Nombres(JsonElement p, string lado) => [.. p.GetProperty(lado).EnumerateArray().Select(j => j.GetString()!)];

        var p1 = partidos[0];
        Assert.Equal(1, p1.GetProperty("numero").GetInt32());
        Assert.Equal(["ANA UNO", "BEA DOS"], Nombres(p1, "jugadores1"));
        Assert.Equal(["CARLA TRES", "DIANA CUATRO"], Nombres(p1, "jugadores2"));
        Assert.Equal((1, "7/6-6/2"), (p1.GetProperty("ganador").GetInt32(), p1.GetProperty("resultado").GetString()));
        Assert.Equal(JsonValueKind.Null, p1.GetProperty("incidencia").ValueKind);

        // Guardado al revés (Equipo1 es el de abajo): parejas, sets y ganador se dan la vuelta.
        var p2 = partidos[1];
        Assert.Equal(["GEMA SIETE", "HELENA OCHO"], Nombres(p2, "jugadores1"));
        Assert.Equal(["EVA CINCO", "FE SEIS"], Nombres(p2, "jugadores2"));
        Assert.Equal((2, "3/6-4/6", "Abandono"), (p2.GetProperty("ganador").GetInt32(), p2.GetProperty("resultado").GetString(), p2.GetProperty("incidencia").GetString()));

        // Sin licencias: la respuesta solo lleva nombres.
        Assert.DoesNotContain("lic", partidos.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Por_parejas_los_partidos_no_llevan_enfrentamiento()
    {
        var cuadros = await Get("/api/v1/competicion/torneos/8001/cuadros");

        Assert.Equal(JsonValueKind.Null, cuadros[0].GetProperty("rondas")[0].GetProperty("partidos")[0].GetProperty("enfrentamiento").ValueKind);
    }

    [Fact]
    public async Task Con_los_cuadros_del_torneo_ocultos_la_lista_esta_vacia()
    {
        var cuadros = await Get("/api/v1/competicion/torneos/8003/cuadros");

        Assert.Equal(0, cuadros.GetArrayLength());
    }
}
