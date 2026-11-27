namespace FEP.Api.Infraestructura.Errores;

/// <summary>
/// Errores en formato ProblemDetails (<c>application/problem+json</c>) con una extensión <c>code</c> estable que la web
/// y la app pueden traducir a un mensaje para la persona. Los casos de uso pueden poner un <c>code</c> más concreto
/// (p. ej. <c>inscripcion-plazo-cerrado</c>); si no, se pone el genérico del código HTTP.
/// </summary>
internal static class ErroresExtensions
{
    public static IServiceCollection AddFepErrores(this IServiceCollection services)
    {
        services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
        {
            var estado = ctx.ProblemDetails.Status ?? ctx.HttpContext.Response.StatusCode;
            ctx.ProblemDetails.Extensions.TryAdd("code", CodigoPorEstado(estado));
        });
        return services;
    }

    /// <summary>Código genérico por estado HTTP.</summary>
    internal static string CodigoPorEstado(int estado) => estado switch
    {
        400 => "peticion-no-valida",
        401 => "no-autenticado",
        403 => "sin-permiso",
        404 => "no-encontrado",
        405 => "metodo-no-permitido",
        409 => "conflicto",
        413 => "peticion-demasiado-grande",
        415 => "tipo-no-soportado",
        429 => "demasiadas-peticiones",
        503 => "no-disponible",
        >= 500 => "error-interno",
        _ => "error",
    };
}
