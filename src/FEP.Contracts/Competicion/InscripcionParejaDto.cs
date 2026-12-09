namespace FEP.Contracts.Competicion;

/// <summary>
/// Pareja inscrita en un torneo, para eliminar la inscripción (antes Camp_Parejas_ModInscripcion.asp). Sin datos
/// personales ni el código de inscripción: solo lo que ya enseña la lista pública de inscritos.
/// </summary>
/// <param name="Id">La inscripción (<c>IdInsc</c>).</param>
/// <param name="IdTorneo">El torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="FechaInicio">Día que empieza el torneo.</param>
/// <param name="FinInscripcion">Cierre de la inscripción (hora de Madrid): hasta entonces la pareja se puede eliminar.</param>
/// <param name="Abierta">La inscripción sigue abierta y la pareja se puede eliminar.</param>
/// <param name="Jugadores">Nombre y apellidos de los dos jugadores.</param>
public sealed record InscripcionParejaDto(
    int Id, int IdTorneo, string Torneo, DateOnly? FechaInicio, DateTime? FinInscripcion, bool Abierta, IReadOnlyList<string> Jugadores);

/// <summary>Para eliminar la inscripción de una pareja: el código de inscripción que se le mandó por email.</summary>
public sealed record EliminarInscripcionDto(string? Codigo);
