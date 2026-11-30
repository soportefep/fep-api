using FEP.Application.Comun;
using FEP.Application.Contenidos;
using FEP.Contracts.Federacion;

namespace FEP.Application.Federacion;

/// <summary>Ficha de <c>SFEP_Federaciones</c>: solo lo que pinta la web (nunca claves, cuentas ni pasarelas).</summary>
public sealed record FichaFederacionFila(
    int Id, string? Nombre, string? Abreviatura, int? IdComunidad, string? Presidente, string? Direccion, string? CP,
    string? Localidad, string? Telefono1, string? Telefono2, string? Email, string? Web);

/// <summary>Licencias de jugador del año de una federación (para el puesto).</summary>
public sealed record LicenciasFederacionFila(int Federacion, int Licencias);

/// <summary>Licencias de un año de <c>SFEP_Web_Historial</c>.</summary>
public sealed record HistorialLicenciasFila(int Anio, int Licencias);

/// <summary>Recuentos del año, con las mismas uniones y filtros que Datos_Federacion.asp.</summary>
public sealed record EstadisticasFederacionFila(
    int Jugadores, int Tecnicos, int Arbitros, int Clubes, int Masculino, int Femenino, int Menores, int Sub23, int Senior,
    int Veteranos, IReadOnlyList<LicenciasFederacionFila> JugadoresPorFederacion, IReadOnlyList<HistorialLicenciasFila> Historial);

/// <summary>Acceso a la ficha y las estadísticas de una federación (lo implementa FEP.Infrastructure).</summary>
public interface IDatosFederacionRepository
{
    /// <summary>Ficha de la federación (0–99); <c>null</c> si no existe.</summary>
    Task<FichaFederacionFila?> FichaAsync(int id, CancellationToken ct);

    /// <summary>Recuentos del año <paramref name="anio"/> (0 = toda España) y el histórico de años anteriores.</summary>
    Task<EstadisticasFederacionFila> EstadisticasAsync(int id, int anio, CancellationToken ct);
}

/// <summary>
/// Casos de uso de Datos_Federacion.asp (docs/web-antigua/federacion.md, sección 3). Recuentos igual que hoy; diferencias:
/// 404 si la federación no existe (hoy, 500), puesto con desempate por id y sin las licencias sin federación, evolución
/// con todos los años del histórico y el actual con su año real, URLs absolutas.
/// </summary>
public sealed class ConsultarDatosFederacion(
    IDatosFederacionRepository repositorio, IReloj reloj, OpcionesContenidos opciones, ConsultarContenidos enlaces)
{
    public async Task<FederacionDetalleDto?> FichaAsync(int id, CancellationToken ct)
    {
        if (await repositorio.FichaAsync(id, ct).ConfigureAwait(false) is not { } f)
        {
            return null;
        }

        return new FederacionDetalleDto(
            f.Id,
            Texto.Requerido(f.Nombre),
            Texto.Limpio(f.Abreviatura),
            f.IdComunidad,
            Texto.Limpio(f.Presidente),
            Texto.Limpio(f.Direccion),
            Texto.Limpio(f.CP),
            Texto.Limpio(f.Localidad),
            [.. new[] { f.Telefono1, f.Telefono2 }.Select(Texto.Limpio).OfType<string>()],
            Texto.Limpio(f.Email),
            ConsultarContenidos.EnlaceSinEsquema(f.Web),
            enlaces.Fichero(opciones.CarpetaBanderas, $"{f.Id}.jpg"));
    }

    public async Task<EstadisticasFederacionDto?> EstadisticasAsync(int id, CancellationToken ct)
    {
        if (await repositorio.FichaAsync(id, ct).ConfigureAwait(false) is null)
        {
            return null;
        }

        var anio = reloj.HoyMadrid.Year;
        var e = await repositorio.EstadisticasAsync(id, anio, ct).ConfigureAwait(false);

        int? puesto = null;
        if (id != 0)
        {
            var posicion = e.JugadoresPorFederacion
                .OrderByDescending(f => f.Licencias).ThenBy(f => f.Federacion)
                .Select((f, i) => (f.Federacion, Puesto: i + 1))
                .FirstOrDefault(f => f.Federacion == id);
            puesto = posicion.Puesto == 0 ? null : posicion.Puesto;
        }

        return new EstadisticasFederacionDto(
            anio,
            e.Jugadores,
            puesto,
            e.Tecnicos,
            e.Arbitros,
            e.Clubes,
            new LicenciasPorGeneroDto(e.Masculino, e.Femenino),
            new LicenciasPorEdadDto(e.Menores, e.Sub23, e.Senior, e.Veteranos),
            [.. e.Historial.Where(h => h.Anio < anio).OrderBy(h => h.Anio).Select(h => new LicenciasAnioDto(h.Anio, h.Licencias)),
             new LicenciasAnioDto(anio, e.Jugadores)]);
    }
}
