using Microsoft.OpenApi;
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
        })
        // Los textos que vienen de los comentarios del código llevan el salto de línea del sistema (\r\n en Windows,
        // \n en Linux). Se normalizan a \n para que el contrato salga idéntico en cualquier equipo y en la CI.
        .AddOperationTransformer((operacion, _, _) =>
        {
            operacion.Summary = Lf(operacion.Summary);
            operacion.Description = Lf(operacion.Description);
            foreach (var parametro in operacion.Parameters?.OfType<OpenApiParameter>() ?? [])
            {
                parametro.Description = Lf(parametro.Description);
            }

            foreach (var respuesta in operacion.Responses?.Values.OfType<OpenApiResponse>() ?? [])
            {
                respuesta.Description = Lf(respuesta.Description);
            }

            foreach (var contenido in operacion.RequestBody?.Content?.Where(c => c.Key == "multipart/form-data") ?? [])
            {
                UnirCampos(contenido.Value.Schema as OpenApiSchema);
            }

            return Task.CompletedTask;
        })
        .AddSchemaTransformer((esquema, _, _) =>
        {
            esquema.Description = Lf(esquema.Description);
            return Task.CompletedTask;
        }));
        return services;
    }

    /// <summary>
    /// ASP.NET describe cada campo de un formulario como un trozo (<c>allOf</c>) distinto. Se juntan en un solo objeto: es lo
    /// mismo, pero añadir un campo opcional no parece una condición nueva al comparar el contrato con el anterior (oasdiff).
    /// </summary>
    private static void UnirCampos(OpenApiSchema? formulario)
    {
        if (formulario?.AllOf is not { Count: > 0 } trozos || !trozos.All(t => t is OpenApiSchema { Properties.Count: > 0, AllOf: null or { Count: 0 } }))
        {
            return;
        }

        formulario.Properties ??= new Dictionary<string, IOpenApiSchema>();
        formulario.Required ??= new HashSet<string>();
        foreach (var trozo in trozos)
        {
            foreach (var (campo, esquema) in trozo.Properties!)
            {
                formulario.Properties[campo] = esquema;
            }

            formulario.Required.UnionWith(trozo.Required ?? new HashSet<string>());
        }

        formulario.AllOf = null;
    }

    private static string? Lf(string? texto) => texto?.Replace("\r\n", "\n", StringComparison.Ordinal);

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
