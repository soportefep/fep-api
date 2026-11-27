namespace FEP.Api.Infraestructura.Cabeceras;

/// <summary>
/// Cabeceras de seguridad estándar en todas las respuestas. La API solo devuelve JSON, así que se puede ser estricto:
/// nada se interpreta como otro tipo de contenido, nada se muestra dentro de un iframe y no se envía la URL de origen.
/// </summary>
internal static class CabecerasSeguridadExtensions
{
    public static IApplicationBuilder UseFepCabecerasSeguridad(this IApplicationBuilder app) =>
        app.Use(async (contexto, siguiente) =>
        {
            contexto.Response.OnStarting(() =>
            {
                var cabeceras = contexto.Response.Headers;
                cabeceras.XContentTypeOptions = "nosniff";
                cabeceras.XFrameOptions = "DENY";
                cabeceras["Referrer-Policy"] = "no-referrer";
                // La página de documentación (/docs) necesita cargar sus scripts y estilos; el resto, nada.
                if (!contexto.Request.Path.StartsWithSegments("/docs"))
                {
                    cabeceras.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
                }
                return Task.CompletedTask;
            });
            await siguiente(contexto).ConfigureAwait(false);
        });
}
