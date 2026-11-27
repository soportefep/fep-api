using Scalar.AspNetCore;

namespace FEP.Api.Infraestructura.Documentacion;

/// <summary>
/// Documento OpenAPI (<c>/openapi/v1.json</c>) y documentación navegable (<c>/docs</c>, con Scalar).
/// En desarrollo se publican siempre; en el resto de entornos solo si <c>Documentacion:Publicar</c> es <c>true</c>
/// (p. ej. en preproducción para los integradores).
/// </summary>
internal static class DocumentacionExtensions
{
    public const string RutaDocs = "/docs";

    public static IServiceCollection AddFepDocumentacion(this IServiceCollection services)
    {
        services.AddOpenApi(o => o.AddDocumentTransformer((documento, _, _) =>
        {
            documento.Info.Title = "API de la Federación Española de Pádel";
            documento.Info.Version = "v1";
            documento.Info.Description =
                "API única de la FEP para la web, la app móvil y los integradores. " +
                "Superficies: pública (/api/v1), personal (/api/v1/me), gestión (/api/v1/gestion), " +
                "integradores (/api/partners/v1) y webhooks (/api/v1/webhooks). " +
                "Los errores siguen ProblemDetails (RFC 9457) con una extensión `code` estable.";
            return Task.CompletedTask;
        }));
        return services;
    }

    public static WebApplication MapFepDocumentacion(this WebApplication app)
    {
        if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Documentacion:Publicar"))
        {
            app.MapOpenApi();
            // Sin barra de desarrollador (incluye publicidad de Scalar), sin telemetría, sin agente de IA y sin
            // fuentes externas: la página solo muestra la documentación de la FEP.
            app.MapScalarApiReference(RutaDocs, o => o
                .WithTitle("API FEP")
                .HideDeveloperTools()
                .DisableTelemetry()
                .DisableAgent()
                .WithDotNetFlag(false)
                .DisableDefaultFonts());
        }

        return app;
    }
}
