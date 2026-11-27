using System.ComponentModel.DataAnnotations;

namespace FEP.Api.Infraestructura.Cors;

/// <summary>
/// Sección <c>Cors</c> de la configuración: webs que pueden llamar a la API desde el navegador.
/// La app móvil no lo necesita (CORS solo existe en navegadores).
/// </summary>
public sealed class CorsFepOptions : IValidatableObject
{
    public const string Seccion = "Cors";

    /// <summary>Orígenes permitidos, p. ej. <c>https://www.padelfederacion.es</c>. Vacío = ninguno.</summary>
    public IList<string> OrigenesPermitidos { get; init; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var origen in OrigenesPermitidos)
        {
            var valido = Uri.TryCreate(origen, UriKind.Absolute, out var uri)
                         && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
                         && uri.AbsolutePath == "/" && !origen.EndsWith('/');

            if (!valido || origen.Contains('*', StringComparison.Ordinal))
            {
                yield return new ValidationResult(
                    $"Origen CORS no válido: '{origen}'. Debe ser https://dominio (sin barra final ni comodines); http solo para localhost.",
                    [nameof(OrigenesPermitidos)]);
            }
        }
    }
}
