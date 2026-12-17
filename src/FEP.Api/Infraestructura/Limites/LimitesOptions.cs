using System.ComponentModel.DataAnnotations;

namespace FEP.Api.Infraestructura.Limites;

/// <summary>Sección <c>Limites</c> de la configuración: protección frente a abusos y saturación.</summary>
public sealed class LimitesOptions
{
    public const string Seccion = "Limites";

    /// <summary>
    /// Peticiones por minuto y por IP en toda la API (excepto <c>/health</c>). Generoso: en un torneo muchos
    /// móviles comparten la IP de la wifi del club.
    /// </summary>
    [Range(1, 100_000)]
    public int PeticionesPorMinuto { get; init; } = 600;

    /// <summary>Peticiones por minuto y por IP en búsquedas con datos personales (p. ej. buscador de licencias).</summary>
    [Range(1, 10_000)]
    public int BusquedasSensiblesPorMinuto { get; init; } = 30;

    /// <summary>
    /// Escrituras de «Busco pareja» (altas, cambios, bajas, contactos y pruebas de clave) por minuto y por IP. La web nueva
    /// las manda todas desde su servidor y aplica antes su propio límite por visitante.
    /// </summary>
    [Range(1, 10_000)]
    public int BuscoParejaPorMinuto { get; init; } = 60;

    /// <summary>
    /// Consultas del Portal de atención al federado/a por minuto y por IP. La web nueva las manda desde su servidor y
    /// aplica antes su propio límite por visitante; la API limita además por email y en total.
    /// </summary>
    [Range(1, 10_000)]
    public int ConsultasPorMinuto { get; init; } = 20;

    /// <summary>Tamaño máximo del cuerpo de una petición (por defecto 1 MB; las subidas de fotos lo amplían en su endpoint).</summary>
    [Range(1_024, 50 * 1_024 * 1_024)]
    public long TamanoMaximoPeticionBytes { get; init; } = 1_024 * 1_024;
}
