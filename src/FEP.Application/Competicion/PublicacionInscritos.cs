namespace FEP.Application.Competicion;

/// <summary>
/// Cuándo se publican los equipos inscritos de un torneo por equipos: solo cuando ha cerrado la inscripción de equipos y
/// jugadores (no la preinscripción de clubes) o ha empezado el torneo. Mientras está abierta nadie ve el listado: cada club
/// ve sus equipos con la clave de su preinscripción (<see cref="AccesoClub"/>). Las parejas (también en silla) siempre
/// se publican, para que cada una pueda comprobar que se ha inscrito bien.
/// </summary>
public static class PublicacionInscritos
{
    /// <summary>
    /// Si los equipos ya son públicos: ha cerrado la inscripción (<paramref name="cierre"/>) o ha empezado el torneo
    /// (<paramref name="inicio"/>). Sin fecha de cierre se publican (no hay plazo que esperar).
    /// </summary>
    public static bool Publicados(DateTime? cierre, DateOnly? inicio, DateTime ahoraMadrid) =>
        cierre is not { } c || ahoraMadrid >= c || (inicio is { } i && DateOnly.FromDateTime(ahoraMadrid) >= i);

}

