namespace FEP.Application.Competicion;

/// <summary>
/// Jugador inscrito en un torneo por equipos con lo que lleva su certificado de participación (de
/// <c>SFEP_Inscripciones_Equipos_Jugadores</c>, su equipo, el torneo y el club organizador).
/// </summary>
/// <param name="Aceptado">Ha firmado la aceptación de la inscripción (<c>FechaAceptacion</c> no vacía).</param>
/// <param name="FinInscripcion">Fin del plazo de inscripción del torneo (hora de Madrid).</param>
/// <param name="Sorteado">
/// El torneo ya está sorteado: tiene cuadros en <c>SFEP_Torneos_Cuadros</c> (el sorteo lo hace la FEP desde SFEP, después
/// del cierre de la inscripción). Como Camp_Parejas_Inscritos.asp, que solo enseñaba el certificado con cuadros.
/// </param>
public sealed record JugadorCertificadoFila(
    int Id, int? Licencia, string? Nombre, string? Apellido1, string? Apellido2, string? Dni, bool Aceptado,
    int IdTorneo, string? Torneo, int? Anio, DateTime? FechaInicio, DateTime? FechaFin, DateTime? FinInscripcion,
    string? Club, string? Localidad, bool Sorteado = true);

/// <summary>Certificados de participación de los torneos por equipos y por parejas.</summary>
public interface ICertificadosRepository
{
    /// <summary>Jugador inscrito (no borrado, de un equipo y un torneo no borrados); <c>null</c> si no existe.</summary>
    Task<JugadorCertificadoFila?> JugadorAsync(int id, CancellationToken ct);

    /// <summary>
    /// Jugadores (1 y 2, los que tienen licencia) de una pareja inscrita (<c>SFEP_Inscripciones</c> no borrada, de un torneo
    /// no borrado), con <see cref="JugadorCertificadoFila.Id"/> = <c>IdInsc</c>. Firmado = cláusula LOPD aceptada
    /// (<c>AceptaLOPDJugN</c> = «S», Aceptar_Clausulas.asp). Vacía si no existe.
    /// </summary>
    Task<IReadOnlyList<JugadorCertificadoFila>> ParejaAsync(int idInscripcion, CancellationToken ct);

    /// <summary>
    /// Si la clave personal (<c>SFEP_Fichas.ClaveMod</c>) de esa licencia es esa. Se compara en la BD: la clave nunca sale
    /// de ella. Falso si la ficha no tiene clave.
    /// </summary>
    Task<bool> ClaveCorrectaAsync(int licencia, string clave, CancellationToken ct);
}
