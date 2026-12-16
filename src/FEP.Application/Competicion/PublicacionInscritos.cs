namespace FEP.Application.Competicion;

/// <summary>
/// Cuándo se publican completos los equipos inscritos de un torneo por equipos: cuando ha cerrado la inscripción de equipos y
/// jugadores (no la preinscripción de clubes) o ha empezado el torneo. Mientras está abierta se ve qué equipos hay (como en
/// Camp_Equipos_Modificar.asp, para entrar en cada uno con su código), pero no sus jugadores, su capitán/a ni sus puntos. Las
/// parejas (también en silla) siempre se publican, para que cada una pueda comprobar que se ha inscrito bien.
/// </summary>
public static class PublicacionInscritos
{
    /// <summary>
    /// Si los equipos ya son públicos con todos sus datos: ha cerrado la inscripción (<paramref name="cierre"/>) o ha empezado el torneo
    /// (<paramref name="inicio"/>). Sin fecha de cierre se publican (no hay plazo que esperar).
    /// </summary>
    public static bool Publicados(DateTime? cierre, DateOnly? inicio, DateTime ahoraMadrid) =>
        cierre is not { } c || ahoraMadrid >= c || (inicio is { } i && DateOnly.FromDateTime(ahoraMadrid) >= i);

}

