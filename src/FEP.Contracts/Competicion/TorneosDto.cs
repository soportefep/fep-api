namespace FEP.Contracts.Competicion;

/// <summary>Torneo en un listado.</summary>
/// <param name="Id">Identificador público del torneo (<c>IdPrueba</c>).</param>
/// <param name="Federacion">Federación organizadora (0 = FEP).</param>
/// <param name="Nombre">Nombre del torneo.</param>
/// <param name="FechaInicio">Fecha de inicio.</param>
/// <param name="FechaFin">Fecha de fin.</param>
/// <param name="FinInscripcion">Fin del plazo de inscripción (hora de Madrid).</param>
/// <param name="Club">Club sede.</param>
/// <param name="Ciudad">Ciudad.</param>
/// <param name="Modalidad">Modalidad.</param>
/// <param name="Tipo">Tipo de torneo (PAREJAS, EQUIPOS…).</param>
public sealed record TorneoResumenDto(
    int Id, int Federacion, string Nombre, DateOnly? FechaInicio, DateOnly? FechaFin, DateTime? FinInscripcion,
    string? Club, string? Ciudad, string? Modalidad, string? Tipo);
