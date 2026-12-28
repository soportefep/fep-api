namespace FEP.Application.Competicion;

/// <summary>
/// Jugador inscrito en un torneo por equipos (de <c>SFEP_Inscripciones_Equipos_Jugadores</c>) o en una pareja (de
/// <c>SFEP_Inscripciones</c>) con lo que lleva su certificado de participación y lo que hace falta para firmar las
/// autorizaciones de la inscripción.
/// </summary>
/// <param name="Aceptado">Ha firmado las autorizaciones (equipos: <c>FechaAceptacion</c> no vacía; parejas: <c>AceptaLOPDJugN</c> = «S»).</param>
/// <param name="FinInscripcion">Fin del plazo de inscripción del torneo (hora de Madrid).</param>
/// <param name="Sorteado">
/// El torneo ya está sorteado: tiene cuadros en <c>SFEP_Torneos_Cuadros</c> (el sorteo lo hace la FEP desde SFEP, después
/// del cierre de la inscripción). Como Camp_Parejas_Inscritos.asp, que solo enseñaba el certificado con cuadros.
/// </param>
/// <param name="Silla">Torneo del circuito de silla: la licencia y su clave son las de silla.</param>
/// <param name="Equipo">Nombre del equipo (solo en los torneos por equipos).</param>
/// <param name="Menores">Torneo de menores: las autorizaciones las firma el padre, la madre o el tutor.</param>
/// <param name="Num">En las parejas, si es el jugador 1 o el 2; en los equipos, 0.</param>
public sealed record JugadorCertificadoFila(
    int Id, int? Licencia, string? Nombre, string? Apellido1, string? Apellido2, string? Dni, bool Aceptado,
    int IdTorneo, string? Torneo, int? Anio, DateTime? FechaInicio, DateTime? FechaFin, DateTime? FinInscripcion,
    string? Club, string? Localidad, bool Sorteado = true, bool Silla = false, string? Equipo = null, bool Menores = false, int Num = 0)
{
    /// <summary>Nombre y apellidos, sin espacios de más.</summary>
    public string NombreCompleto =>
        string.Join(' ', new[] { Nombre, Apellido1, Apellido2 }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()));
}

/// <summary>Certificados de participación y firma de las autorizaciones de los torneos por equipos y por parejas.</summary>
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
    /// Si la clave personal (<c>SFEP_Fichas.ClaveMod</c>) de esa licencia es esa (de silla si <paramref name="silla"/>). Se
    /// compara en la BD: la clave nunca sale de ella. Falso si la ficha no tiene clave.
    /// </summary>
    Task<bool> ClaveCorrectaAsync(int licencia, string clave, CancellationToken ct, bool silla = false);

    /// <summary>
    /// Firma las autorizaciones de un jugador de un equipo (como Camp_Equipos_Firmar.asp): LOPD aceptada, cesión de
    /// imágenes sí o no, el padre/madre/tutor si es menor y la fecha de la firma (<c>FechaAceptacion</c>).
    /// </summary>
    Task FirmarEquipoAsync(int id, bool aceptaImagenes, string? tutor, string? dniTutor, DateTime ahora, CancellationToken ct);

    /// <summary>
    /// Firma las cláusulas del jugador 1 o 2 de una pareja (como Aceptar_Clausulas.asp): LOPD e imágenes. En menores, también
    /// quién ha firmado por él (Autorizaciones-Firmar.asp del circuito); <c>null</c>: no se toca.
    /// </summary>
    Task FirmarParejaAsync(int idInscripcion, int num, bool aceptaImagenes, string? tutor, string? dniTutor, CancellationToken ct);
}
