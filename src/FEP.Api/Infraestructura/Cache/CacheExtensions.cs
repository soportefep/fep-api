namespace FEP.Api.Infraestructura.Cache;

/// <summary>Políticas de caché de salida (<c>[OutputCache(PolicyName = ...)]</c>).</summary>
public static class PoliticasCache
{
    /// <summary>Contenido público: se guarda en el servidor y se marca cacheable para navegadores y proxies.</summary>
    public const string Publico = "publico";

    /// <summary>Duración de la caché del contenido público, en segundos.</summary>
    public const int SegundosPublico = 300;

    /// <summary>Etiqueta de los inscritos de los torneos: al eliminar una inscripción se borran de la caché.</summary>
    public const string Inscritos = "inscritos";

    /// <summary>Etiqueta de los clubes preinscritos: se borran de la caché al preinscribirse un club y al confirmarse su pago.</summary>
    public const string Preinscritos = "preinscritos";
}

/// <summary>
/// Caché de salida en el servidor: la respuesta de un GET público se guarda <see cref="PoliticasCache.SegundosPublico"/>
/// segundos y se reutiliza para la misma URL (incluidos los parámetros de la query), sin volver a la BD. Nunca se
/// guardan respuestas de peticiones autenticadas ni distintas de 200.
/// </summary>
internal static class CacheExtensions
{
    public static IServiceCollection AddFepCache(this IServiceCollection services)
    {
        services.AddOutputCache(o => o.AddPolicy(PoliticasCache.Publico, p => p
            .Expire(TimeSpan.FromSeconds(PoliticasCache.SegundosPublico))
            .SetVaryByQuery("*")
            .Tag(PoliticasCache.Publico)));
        return services;
    }
}
