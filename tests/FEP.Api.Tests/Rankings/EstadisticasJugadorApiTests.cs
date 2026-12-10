using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Rankings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Rankings;

/// <summary>
/// Estadísticas de un jugador (Estadisticas.asp): balances de partidos, sets y juegos, última pareja, mejor resultado,
/// evolución, equipos y categoría por edad, sin DNI ni fecha de nacimiento.
/// </summary>
public sealed class EstadisticasJugadorApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Ruta = "/api/v1/competicion/rankings/jugadores/";

    private static readonly int AnioActual = DateTime.UtcNow.Year;

    private sealed class Falsas : IEstadisticasJugadorRepository
    {
        public Task<EstadisticasJugadorFilas?> EstadisticasAsync(int licencia, CancellationToken ct) => Task.FromResult(licencia switch
        {
            900002 => new EstadisticasJugadorFilas(
                new(900002, "Luis ", "Ejemplo", null, "Luis Ejemplo", new DateTime(AnioActual - 30, 5, 1), "S", " Club A ", null),
                [new(1, new DateTime(2026, 3, 1), 4, "Pedro Antiguo"), new(2, new DateTime(2026, 6, 1), 7, "Juan Reciente")],
                [
                    // Torneo 1, pareja 4: gana 6-3 6-4 como pareja 1.
                    new(1, 4, 9, "S", "N", 6, 3, 6, 4, null, null),
                    // Torneo 2, pareja 7: pierde 6-4 3-6 5-7 como pareja 2 (un set ganado).
                    new(2, 1, 7, "S", "N", 6, 4, 3, 6, 7, 5),
                    // Partido de otras parejas: no cuenta.
                    new(2, 1, 2, "S", "N", 6, 0, 6, 0, null, null),
                ],
                [new(2, 2, 1), new(1, 3, 2), new(1, 3, 3), new(2, 0, 1)],
                [new(new DateTime(2026, 6, 3), 12, 900m), new(new DateTime(2026, 5, 27), 15, 850.5m)],
                [new(3001, 2025, "Cto. España por Equipos ", new DateTime(2025, 10, 5), "S", "N")],
                new(new DateTime(2025, 1, 13), 9, 700m)),
            900005 => new EstadisticasJugadorFilas(
                new(900005, "Menor", "Ejemplo", null, null, new DateTime(AnioActual - 14, 1, 1), "S", null, null), [], [], [], [], []),
            _ => null,
        });
    }

    private HttpClient Cliente() => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        s.AddSingleton<IEstadisticasJugadorRepository>(new Falsas()))).CreateClient();

    [Fact]
    public async Task Las_estadisticas_cuentan_partidos_sets_y_juegos_de_su_pareja_y_no_traen_datos_personales()
    {
        var e = await Cliente().GetFromJsonAsync<JsonElement>(new Uri(Ruta + "900002/estadisticas", UriKind.Relative));

        Assert.Equal("Luis Ejemplo", e.GetProperty("jugador").GetString());
        Assert.Equal("SENIOR", e.GetProperty("categoria").GetString());
        Assert.Equal("Club A", e.GetProperty("clubAutonomico").GetString());
        Assert.Equal("https://www.padelfederacion.es/gESTION/Fotos/900002.jpg", e.GetProperty("fotoUrl").GetString());
        Assert.Equal((1, 1), Balance(e, "partidos"));
        Assert.Equal((3, 2), Balance(e, "sets"));     // 6-3, 6-4, 4-6, 6-3, 5-7
        Assert.Equal((27, 23), Balance(e, "juegos"));
        Assert.Equal("Juan Reciente", e.GetProperty("ultimaPareja").GetString());
        Assert.Equal("Cuartos", e.GetProperty("mejorResultado").GetProperty("ronda").GetString());
        Assert.Equal("Primera Categoría", e.GetProperty("mejorResultado").GetProperty("nivel").GetString());
        Assert.Equal(2, e.GetProperty("mejorResultado").GetProperty("veces").GetInt32());
        Assert.Equal(["2026-05-27", "2026-06-03"], e.GetProperty("evolucion").EnumerateArray().Select(x => x.GetProperty("fecha").GetString()));
        Assert.Equal("Cto. España por Equipos", e.GetProperty("torneosEquipos")[0].GetProperty("torneo").GetString());
        Assert.False(e.GetProperty("torneosEquipos")[0].GetProperty("puntua").GetBoolean());
        Assert.False(e.TryGetProperty("dni", out _));
        Assert.False(e.TryGetProperty("fechaNac", out _));
        Assert.Equal(2, e.GetProperty("torneosJugados").GetInt32());
        Assert.Equal([("Campeón", 1), ("Cuartos", 2)], e.GetProperty("palmares").EnumerateArray().Select(p => (p.GetProperty("ronda").GetString(), p.GetProperty("veces").GetInt32())));
        Assert.Equal(["Juan Reciente", "Pedro Antiguo"], e.GetProperty("companeros").EnumerateArray().Select(c => c.GetProperty("jugador").GetString()));
        Assert.Equal(9, e.GetProperty("mejorPuesto").GetProperty("posicion").GetInt32());
    }

    [Fact]
    public async Task De_un_menor_con_foto_se_publica_y_sin_partidos_no_hay_balances()
    {
        var e = await Cliente().GetFromJsonAsync<JsonElement>(new Uri(Ruta + "900005/estadisticas", UriKind.Relative));

        Assert.Equal("INFANTIL", e.GetProperty("categoria").GetString());
        Assert.Equal("https://www.padelfederacion.es/gESTION/Fotos/900005.jpg", e.GetProperty("fotoUrl").GetString());
        Assert.Equal(JsonValueKind.Null, e.GetProperty("partidos").ValueKind);
        Assert.Equal(JsonValueKind.Null, e.GetProperty("mejorResultado").ValueKind);
    }

    [Fact]
    public async Task Un_jugador_que_no_existe_da_404()
    {
        var r = await Cliente().GetAsync(new Uri(Ruta + "123/estadisticas", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    private static (int, int) Balance(JsonElement e, string campo) =>
        (e.GetProperty(campo).GetProperty("ganados").GetInt32(), e.GetProperty(campo).GetProperty("perdidos").GetInt32());
}
