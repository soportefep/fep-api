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

    /// <summary>Si la provincia es canaria (Las Palmas, 35, o Santa Cruz de Tenerife, 38): allí los horarios de los partidos van en hora local.</summary>
    public static bool EsCanarias(int? provincia) => provincia is 35 or 38;

    /// <summary>La hora que marca ahora el reloj en la provincia: la de Madrid o, en Canarias, una menos (todo el año).</summary>
    public static DateTime AhoraEn(int? provincia, DateTimeOffset ahoraMadrid) =>
        EsCanarias(provincia) ? ahoraMadrid.DateTime.AddHours(-1) : ahoraMadrid.DateTime;

    /// <summary>La hora local de la provincia, tal cual, con su desfase (en Canarias, una hora menos que el de Madrid).</summary>
    public static DateTimeOffset ConDesfase(DateTime local, int? provincia)
    {
        var madrid = ConDesfase(local);
        return EsCanarias(provincia) ? new DateTimeOffset(madrid.DateTime, madrid.Offset - TimeSpan.FromHours(1)) : madrid;
    }
}
