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

    /// <summary>Pagos del club: preinscripción de 120 € sin pagar y el equipo 10 con 60 € de cuota sin pagar.</summary>
    internal sealed class PagosFalsos : IPagosEquiposRepository
    {
        public List<string> Pedidos { get; } = [];

        public Task<PreinscripcionPagoFila?> PreinscripcionAsync(int idAcceso, CancellationToken ct) =>
            Task.FromResult(idAcceso == 1 ? new PreinscripcionPagoFila(1, 30153, "CTO. EQUIPOS", "Club Uno", 120m, null, "P", 0) : null);

        public Task<EquipoPagoFila?> EquipoAsync(int idEquipo, CancellationToken ct) => Task.FromResult(idEquipo switch
        {
            10 => new EquipoPagoFila(10, 30153, "CTO. EQUIPOS", "Los de prueba", "M", 60m, null, null, 0),
            11 => new EquipoPagoFila(11, 30153, "CTO. EQUIPOS", "Pagado", "M", 60m, "0000", null, 0),
            900 => new EquipoPagoFila(900, 7401, "Cto. Equipos Prueba", "Recién creado", "M", 90m, null, null, 0),   // CrearEquipoApiTests
            _ => (EquipoPagoFila?)null,
        });

        public async Task<IReadOnlyList<EquipoPagoFila>> EquiposAsync(IReadOnlyCollection<int> idEquipos, CancellationToken ct) =>
            [.. (await Task.WhenAll(idEquipos.Select(i => EquipoAsync(i, ct)))).OfType<EquipoPagoFila>()];

        public Task<int> NuevoPedidoPreinscripcionAsync(int idAcceso, CancellationToken ct)
        {
            Pedidos.Add("p" + idAcceso);
            return Task.FromResult(4100);
        }

        public Task<int> NuevoPedidoEquipoAsync(int idEquipo, decimal importe, CancellationToken ct)
        {
            Pedidos.Add("e" + idEquipo);
            return Task.FromResult(4101);
        }

        public Task<PedidoEquiposFila?> PorPedidoAsync(int pedido, CancellationToken ct) => Task.FromResult<PedidoEquiposFila?>(null);

        public Task<bool> RecuperarPedidoAsync(bool deAcceso, IReadOnlyCollection<int> ids, int pedido, CancellationToken ct) => Task.FromResult(false);

        public Task<bool> MarcarPagadoAsync(PedidoEquiposFila p, int pedido, CancellationToken ct) => Task.FromResult(true);

        public Task AnotarRechazoAsync(PedidoEquiposFila p, int pedido, string respuesta, CancellationToken ct) => Task.CompletedTask;

        public Task<TorneoPagoFila?> TorneoAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult(idTorneo == 28854 ? new TorneoPagoFila(28854, "COPA DE ESPAÑA", 0) : null);

        public Task<IReadOnlyList<FederacionCopaFila>> FederacionesCopaAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<FederacionCopaFila>>([new(1, "MAD", "FEDERACIÓN MADRILEÑA DE PÁDEL")]);

        public Task<IReadOnlyList<EquipoCopaFila>> EquiposCopaAsync(int idTorneo, int idFederacion, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EquipoCopaFila>>([new(801, "MADRID 1", "M", 1, 160m, null, null), new(802, "MADRID 2", "F", 2, 160m, "0000", null)]);

        public Task<int> NuevoPedidoCopaAsync(int idTorneo, IReadOnlyList<(int IdEquipo, decimal Importe)> equipos, CancellationToken ct)
        {
            Pedidos.AddRange(equipos.Select(e => "c" + e.IdEquipo));
            return Task.FromResult(4200);
        }

        public Task<IReadOnlyList<ClaveFederacionFila>> ClavesFederacionAsync(int idTorneo, int idFederacion, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClaveFederacionFila>>(idFederacion == 1 ? [new("FED-MADRID", "fed@ejemplo.test")] : []);

        public async Task<bool> TransferenciaAsync(
            int idTorneo, IReadOnlyList<(int IdEquipo, decimal Importe)> equipos, string archivo, DateTime ahora, Func<Task> guardar, CancellationToken ct)
        {
            await guardar();
            Pedidos.AddRange(equipos.Select(e => "t" + e.IdEquipo));
            return true;
        }
    }

    private WebApplicationFactory<Program> Api() => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IAccesoClubRepository>(new Falso());
        s.AddSingleton<IPagosEquiposRepository>(new PagosFalsos());
    }));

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
        Assert.Equal(60m, json.GetProperty("equipos")[0].GetProperty("cuota").GetDecimal());
        Assert.False(json.GetProperty("equipos")[0].GetProperty("pagado").GetBoolean());
        Assert.Equal(120m, json.GetProperty("preinscripcion").GetProperty("importe").GetDecimal());
        Assert.False(json.GetProperty("preinscripcion").GetProperty("pagada").GetBoolean());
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
