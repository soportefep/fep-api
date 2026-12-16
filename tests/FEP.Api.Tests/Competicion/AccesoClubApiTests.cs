using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Competicion;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>Zona del club (<c>POST /api/v1/competicion/torneos/{id}/club</c>): con su clave, solo sus equipos.</summary>
public sealed class AccesoClubApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private sealed class Falso : IAccesoClubRepository
    {
        public Task<PreinscripcionesTorneo?> PreinscripcionesAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult(idTorneo == 30153
                ? new PreinscripcionesTorneo("CTO. EQUIPOS", "S", DateTime.Today.AddDays(40), DateTime.Today.AddDays(20),
                    [new(1, "Club Uno", "CLUB-1122026-123456")])
                : null);

        public Task<IReadOnlyList<InscripcionEquipoFila>> EquiposAsync(int idTorneo, int idAcceso, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<InscripcionEquipoFila>>(
                [new(10, idTorneo, null, null, null, "SECRETO", "M", null, "Club Uno", null, 1, null, "ANA PRUEBA", false, ["ANA PRUEBA"])]);
    }

    private WebApplicationFactory<Program> Api() => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        s.AddSingleton<IAccesoClubRepository>(new Falso())));

    [Fact]
    public async Task Con_la_clave_da_los_equipos_del_club_sin_su_codigo()
    {
        var r = await Api().CreateClient().PostAsJsonAsync(
            new Uri("/api/v1/competicion/torneos/30153/club", UriKind.Relative), new { clave = "club-1122026-123456" });

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var texto = await r.Content.ReadAsStringAsync();
        Assert.DoesNotContain("SECRETO", texto, StringComparison.Ordinal);
        var json = JsonDocument.Parse(texto).RootElement;
        Assert.Equal("Club Uno", json.GetProperty("club").GetString());
        Assert.True(json.GetProperty("abierta").GetBoolean());
        Assert.Equal(10, json.GetProperty("equipos")[0].GetProperty("id").GetInt32());
        Assert.Contains("no-store", r.Headers.CacheControl?.ToString() ?? "", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(30153, "MAL", HttpStatusCode.Forbidden)]
    [InlineData(30153, "", HttpStatusCode.BadRequest)]
    [InlineData(999, "CLUB-1122026-123456", HttpStatusCode.NotFound)]
    public async Task Sin_la_clave_buena_no_da_nada(int torneo, string clave, HttpStatusCode esperado)
    {
        var r = await Api().CreateClient().PostAsJsonAsync(
            new Uri($"/api/v1/competicion/torneos/{torneo}/club", UriKind.Relative), new { clave });

        Assert.Equal(esperado, r.StatusCode);
        Assert.DoesNotContain("equipos", await r.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }
}
