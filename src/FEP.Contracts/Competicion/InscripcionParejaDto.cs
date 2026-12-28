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
/// <param name="Menores">Es un torneo de menores: además se pueden cambiar los coach de la pareja.</param>
/// <param name="Coach">Menores: los coach de la pareja, hasta dos (los que ya enseña la lista de coach); en los demás, <c>null</c>.</param>
/// <param name="SinCodigo">Silla, inclusivo o torneo de 0 €: no hay código y la inscripción se cambia o se elimina llamando a la FEP.</param>
public sealed record InscripcionParejaDto(
    int Id, int IdTorneo, string Torneo, DateOnly? FechaInicio, DateTime? FinInscripcion, bool Abierta, IReadOnlyList<string> Jugadores,
    bool Menores = false, IReadOnlyList<CoachParejaDto>? Coach = null, bool SinCodigo = false);

/// <summary>Coach de una pareja de menores.</summary>
/// <param name="Licencia">Su licencia de técnico.</param>
/// <param name="Nombre">Nombre y apellidos (<c>null</c> si la licencia no tiene ficha).</param>
public sealed record CoachParejaDto(int Licencia, string? Nombre);

/// <summary>Para cambiar los coach de una pareja de menores: el que se deja vacío se quita.</summary>
/// <param name="Codigo">El código de inscripción que se mandó por email.</param>
/// <param name="Coach">Licencia de técnico del primer coach.</param>
/// <param name="Coach2">Licencia de técnico del segundo.</param>
public sealed record CambiarCoachDto(string? Codigo, int? Coach, int? Coach2);

/// <summary>Para eliminar la inscripción de una pareja: el código de inscripción que se le mandó por email.</summary>
public sealed record EliminarInscripcionDto(string? Codigo);
