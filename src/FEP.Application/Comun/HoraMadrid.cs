namespace FEP.Application.Comun;

/// <summary>Fechas de la BD heredada, que se guardan en hora de Madrid sin zona.</summary>
public static class HoraMadrid
{
    private static readonly TimeZoneInfo Zona =
        TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Madrid", out var iana) ? iana
        : TimeZoneInfo.FindSystemTimeZoneById("Romance Standard Time");

    /// <summary>
    /// La fecha y hora tal cual (hora de Madrid) con el desfase que tenía Madrid ese día (+01:00 o +02:00). Una hora que
    /// no existe (el salto de marzo) o que se repite (octubre) toma el desfase de invierno.
    /// </summary>
    public static DateTimeOffset ConDesfase(DateTime local)
    {
        var sinZona = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        var desfase = Zona.IsInvalidTime(sinZona) ? Zona.BaseUtcOffset : Zona.GetUtcOffset(sinZona);
        return new DateTimeOffset(sinZona, desfase);
    }
}
