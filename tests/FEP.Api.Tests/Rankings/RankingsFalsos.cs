using FEP.Application.Integraciones;
using FEP.Application.Rankings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Rankings;

/// <summary>
/// Repositorio de rankings y credenciales falsos para los tests de API (cara nueva y fachada). Los datos tienen los
/// casos que cambian la respuesta: textos con espacios a la derecha, «TOP» y «Ñ» en el nombre, DNI nulo y con espacios,
/// decimales, comillas en un nombre y un torneo sin fecha.
/// </summary>
internal sealed class RankingsFalsos : IRankingsRepository, ICredencialesLegacy
{
    public Task<int?> ValidarAsync(string? orgId, string? secretKey, CancellationToken ct) =>
        Task.FromResult<int?>(orgId == "ORG" && secretKey == "CLAVE" ? 1 : null);

    public Task<IReadOnlyList<RankingTipoFila>> TiposAsync(int idFederacion, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<RankingTipoFila>>(idFederacion == 0
            // FEP: veteranos (sin puestos) y absoluto, este REPETIDO como en la BD real (CAT +55 MIXTO sale dos veces).
            ? [new(10100, 0, "Veteranos Masculino", "VETERANOS", "M", "VETERANOS"),
               new(101, 0, "Absoluto Masculino ", "ABSOLUTO", "M", "ABSOLUTO"),
               new(101, 0, "Absoluto Masculino ", "ABSOLUTO", "M", "ABSOLUTO")]
            : [new(
            101, 13, "Ranking Absoluto Masculino   ", "PAREJAS ", "M", "ABSOLUTO", new DateTime(2026, 11, 2), 2, 7, "Ranking Abs Masc.pdf ", 13)]);

    public Task<IReadOnlyList<RankingTipoFila>> TiposDeJugadorAsync(int licencia, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<RankingTipoFila>>([
            new(101, 13, "Ranking Absoluto Masculino   ", "PAREJAS ", "M", "ABSOLUTO"),
            new(10000, 0, "Ranking Único", "PAREJAS", "M", "ABSOLUTO")]);

    public Task<IReadOnlyList<PuestoFila>> ClasificacionAsync(
        int idFederacion, IReadOnlyCollection<int> tipos, int? provinciaClub, int? provinciaFicha, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PuestoFila>>([
            .. tipos.Contains(10100) ? Veteranos : [],
            .. !tipos.Contains(10100) || tipos.Contains(101) ? Absoluto : []]);

    // Veteranos: sin puestos calculados (todos a 0), en orden de licencia; dos con foto, uno sin ella y otro sin dato.
    private static readonly PuestoFila[] Veteranos =
            [
                new(10100, 119, 0, "Ricardo Veterano", null, 1, 57, 1, 57m, Foto: "S"),
                new(10100, 196, 0, "Jaime Veterano", null, 1, 190, 1, 190m, Foto: "S"),
                new(10100, 254, 0, "Javier Veterano", null, 1, 120, 1, 120m, Foto: "N"),
                new(10100, 264, 0, "Camilo Veterano", null, 2, 150, 1, 120m),
            ];

    private static readonly PuestoFila[] Absoluto =
            [
                new(101, 900002, 1, "Luis Ejemplo Ensayo", null, 5, 1500, 2, 1200.5m, 3, 1),
                new(101, 900001, 2, "Ana Peña TOP", " X0000001A ", 3, 900, 3, 900m)];

    public Task<IReadOnlyList<PuestoFepFila>> ClasificacionFepAsync(int tipo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PuestoFepFila>>(tipo != 10000 ? [] : [
            new("Ranking Único  ", new DateTime(2026, 11, 2, 10, 30, 0), 900002, 1, "Luis", "Ejemplo", null, 6, 2000.4m, 4, 1500.4m)]);

    public Task<(IReadOnlyList<PuestoUnicoFila> Puestos, IReadOnlyList<TorneoSumandoFila> Torneos)> RankingUnicoAsync(int tipo, CancellationToken ct) =>
        Task.FromResult<(IReadOnlyList<PuestoUnicoFila>, IReadOnlyList<TorneoSumandoFila>)>((
            [new(1, 900002, "12345", "Luis \"Lucho\" Ejemplo", 6, 2000.4m, 4, 1500.4m), new(2, 900005, null, "Óscar", 2, 800.5m, 2, 800.5m)],
            [new(900002, "Top Open 2025", new DateTime(2025, 11, 20), 1000.5m, "Campeón")]));

    public Task<IReadOnlyList<PuntosTorneoFila>> PuntosTorneoAsync(int idPrueba, int idFederacion, int tipo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PuntosTorneoFila>>([new(900002, "Luis Ejemplo", "FINAL     ", null, 500, null)]);

    public Task<int?> FederacionDeJugadorAsync(int licencia, CancellationToken ct) => Task.FromResult<int?>(licencia == 900002 ? 13 : null);

    public Task<(IReadOnlyList<HistorialFila> Filas, int TorneosAverage)> HistorialAsync(int licencia, int tipo, int idFederacion, CancellationToken ct) =>
        Task.FromResult<(IReadOnlyList<HistorialFila>, int)>(([
            new(1002, 2026, "Torneo Autonómico ", new DateTime(2026, 3, 1), "FINAL ", null, 500, null, true),
            new(1006, 2025, "Sin Fecha", null, "GRUPOS", "5", 100, "obs", true),
            new(1005, 2025, "Top Open", new DateTime(2025, 11, 20), "OCTAVOS", null, 400, null, false)], 1));

    /// <summary>La API con estos falsos en lugar del repositorio y las credenciales reales.</summary>
    public static WebApplicationFactory<Program> Api(FabricaApi fabrica) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        var falsos = new RankingsFalsos();
        s.AddSingleton<IRankingsRepository>(falsos);
        s.AddSingleton<ICredencialesLegacy>(falsos);
    }));
}
