using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Application.Integraciones;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>
/// Repositorio de competición, credenciales y reloj falsos para los tests de API (cara nueva y fachada). Las credenciales
/// ORG/CLAVE son de la federación 13.
/// </summary>
internal sealed class CompeticionFalsos : ICompeticionRepository, ICredencialesLegacy, IReloj
{
    public FiltroTorneos? UltimoFiltro { get; private set; }

    public IReadOnlyCollection<int>? UltimosAnios { get; private set; }

    public (int Saltar, int Limite, DateTime Antes)? UltimaPagina { get; private set; }

    public DateTimeOffset AhoraUtc => new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    public DateTimeOffset AhoraMadrid => AhoraUtc.ToOffset(TimeSpan.FromHours(1));

    public DateOnly HoyMadrid => new(2026, 11, 30);

    public Task<int?> ValidarAsync(string? orgId, string? secretKey, CancellationToken ct) =>
        Task.FromResult<int?>(orgId == "ORG" && secretKey == "CLAVE" ? 13 : null);

    public Task<bool> FederacionExisteAsync(int idFederacion, CancellationToken ct) => Task.FromResult(idFederacion is 0 or 13);

    public Task<IReadOnlyList<CalendarioFila>> CalendarioAsync(int idFederacion, int anio, string? categoria, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<CalendarioFila>>([
            new(new DateTime(2026, 3, 1), null, "Copa \"Menores\"", null, "Categoría Menores "),
            new(new DateTime(2026, 5, 1), new DateTime(2026, 5, 3), "Campeonato Autonómico", "Madrid", "ABSOLUTO")]);

    /// <summary>Añade dos torneos con plazos de inscripción alrededor del reloj (solo para los tests del filtro).</summary>
    public bool ConPlazos { get; init; }

    public Task<IReadOnlyList<TorneoFila>> TorneosAsync(FiltroTorneos filtro, CancellationToken ct)
    {
        UltimoFiltro = filtro;
        List<TorneoFila> filas = filtro.IdFederacion == 0 ? [] : [
            new(2001, 13, "Open Prueba Madrid  ", "Club de Pádel Ejemplo", new DateTime(2026, 12, 12), new DateTime(2026, 12, 14),
                new DateTime(2026, 12, 9, 9, 5, 0), "PAREJAS   ", "PADEL", "Madrid ", " cartel open.jpg", "Absoluta", "Absoluta FFAA"),
            new(2004, 13, "Torneo Sin Club", null, new DateTime(2026, 3, 8), null, null, "PAREJAS", "PADEL", null)];
        if (ConPlazos && filas.Count > 0)
        {
            // Reloj: 30/11/2026 10:00 en Madrid. Uno cerró hace un minuto y otro cierra mañana (antes que el 2001).
            filas.Add(new(2006, 13, "Plazo Cerrado", null, new DateTime(2026, 12, 20), null, new DateTime(2026, 11, 30, 9, 59, 0), "PAREJAS", "PADEL", null));
            // Sin FotoCartel pero con banner de eventos (como en la BD real), y la modalidad de una selección.
            filas.Add(new(2007, 13, "Cierra Mañana &#9917;", null, new DateTime(2026, 12, 5), null, new DateTime(2026, 12, 1, 12, 0, 0), "EQUIPOS", "SEL_VET", null,
                CartelBanner: "Cartel Copa.png", FinPreinscripcion: new DateTime(2026, 11, 30, 12, 0, 0)));
        }
        return Task.FromResult<IReadOnlyList<TorneoFila>>(filas);
    }

    public Task<IReadOnlyList<TorneoFila>> TorneosEmpresasAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<TorneoFila>>([
        new(2012, 0, " Máster Empresas ", "Club Prueba", new DateTime(2018, 11, 30), new DateTime(2018, 12, 2), null, "EQUIPOS", "ABSOLUTO", "Fuengirola", FotoCartel: "master.jpg"),
        new(2011, 0, "Fase Empresas", null, new DateTime(2015, 10, 16), null, null, "PAREJAS", "ABSOLUTO", null)]);

    public Task<IReadOnlyList<TorneoFila>> TorneosImpulsoAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<TorneoFila>>([
        new(2014, 0, " Impulso Castellón ", "Club Prueba", new DateTime(2026, 5, 25), new DateTime(2026, 5, 31), null, "PAREJAS", "ABSOLUTO", "Castellón", LinkCuadros: "ejemplo.test/torneos/impulso"),
        new(2013, 0, "Impulso Santander", null, new DateTime(2017, 6, 5), null, null, "PAREJAS", "ABSOLUTO", null, LinkCuadros: " ")]);

    public Task<(int Total, IReadOnlyList<TorneoFila> Filas)> FinalizadosAsync(int idFederacion, DateTime antesDe, int saltar, int limite, CancellationToken ct)
    {
        UltimaPagina = (saltar, limite, antesDe);
        return Task.FromResult<(int, IReadOnlyList<TorneoFila>)>((1, saltar > 0 ? [] : [
            new(2005, 0, "Campeonato FEP Prueba", null, new DateTime(2026, 4, 28), new DateTime(2026, 5, 1), null, "PAREJAS", "PADEL", "Sevilla")]));
    }

    public Task<bool> TorneoExisteAsync(int idPrueba, CancellationToken ct) => Task.FromResult(idPrueba == 2001);

    public Task<NacimientoFila?> NacimientoAsync(int licencia, CancellationToken ct) => Task.FromResult(licencia switch
    {
        900001 => new NacimientoFila(false, 2010),
        900002 => new NacimientoFila(false, 1990),
        900003 => new NacimientoFila(true, null),     // fecha «»
        900004 => new NacimientoFila(false, null),    // fecha NULL
        _ => (NacimientoFila?)null,                    // sin ficha
    });

    public Task<IReadOnlyList<CategoriaTorneoFila>> CategoriasPorEdadAsync(int idPrueba, IReadOnlyCollection<int> anios, CancellationToken ct)
    {
        UltimosAnios = anios;
        return Task.FromResult<IReadOnlyList<CategoriaTorneoFila>>(anios.Contains(0) ? [] : [
            new("CADETE  ", "Cadete ", 2009), new("ABSOLUTO", null, null), new("ALEVIN", "  ", 2015)]);
    }

    public Task<int?> FederacionDeJugadorAsync(int licencia, CancellationToken ct) => Task.FromResult<int?>(licencia == 900002 ? 13 : null);

    /// <summary>La API con estos falsos (una instancia por llamada; quien la crea puede inspeccionarla).</summary>
    public WebApplicationFactory<Program> Api(FabricaApi fabrica) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<ICompeticionRepository>(this);
        s.AddSingleton<ICredencialesLegacy>(this);
        s.AddSingleton<IReloj>(this);
    }));
}
