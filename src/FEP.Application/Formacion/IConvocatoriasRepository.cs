namespace FEP.Application.Formacion;

/// <summary>Fila de <c>SFEP_Formacion_Calendario</c> tal como sale de la BD (sin normalizar).</summary>
public sealed record ConvocatoriaFormacion(
    string? Titulo,
    string? Categoria,
    DateTime? FechaInicio,
    DateTime? FechaFin,
    string? Lugar,
    string? Localidad,
    DateTime? FechaInscripcion);

/// <summary>Acceso a las convocatorias de formación (lo implementa FEP.Infrastructure).</summary>
public interface IConvocatoriasRepository
{
    /// <summary>
    /// Acciones de la FEP (federación 0), no borradas, con la inscripción abierta y cuyo tope de inscripción es
    /// posterior a <paramref name="ahoraMadrid"/>, de las categorías indicadas, ordenadas por tope.
    /// </summary>
    Task<IReadOnlyList<ConvocatoriaFormacion>> ObtenerAbiertasAsync(
        IReadOnlyCollection<string> categoriasBd, DateTime ahoraMadrid, CancellationToken ct);
}
