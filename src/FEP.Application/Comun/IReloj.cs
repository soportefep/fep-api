namespace FEP.Application.Comun;

/// <summary>
/// Hora actual. Las reglas de negocio (plazos de inscripción, temporada en curso, caducidad de pagos) se
/// calculan en hora peninsular española. Se inyecta para poder probar los plazos sin depender del reloj del
/// servidor, que puede estar en UTC.
/// </summary>
public interface IReloj
{
    /// <summary>Instante actual en UTC.</summary>
    DateTimeOffset AhoraUtc { get; }

    /// <summary>Instante actual en hora de Madrid (con su desfase, +01:00 o +02:00 según el horario de verano).</summary>
    DateTimeOffset AhoraMadrid { get; }

    /// <summary>Fecha de hoy en Madrid.</summary>
    DateOnly HoyMadrid { get; }
}
