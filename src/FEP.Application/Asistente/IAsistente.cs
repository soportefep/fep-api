using FEP.Contracts.Asistente;

namespace FEP.Application.Asistente;

/// <summary>Responde a una conversación del chat de la web (lo implementa FEP.Infrastructure con Claude).</summary>
public interface IAsistente
{
    /// <summary>Respuesta a la última pregunta de <paramref name="peticion"/> (ya validada).</summary>
    /// <exception cref="AsistenteNoDisponibleException">Sin clave configurada, sin presupuesto o el servicio no responde.</exception>
    Task<RespuestaChatDto> ResponderAsync(PeticionChatDto peticion, CancellationToken ct);
}

/// <summary>El asistente no puede responder ahora (el chat muestra el formulario de contacto).</summary>
public sealed class AsistenteNoDisponibleException : Exception
{
    public AsistenteNoDisponibleException()
    {
    }

    public AsistenteNoDisponibleException(string motivo)
        : base(motivo)
    {
    }

    public AsistenteNoDisponibleException(string motivo, Exception? interna)
        : base(motivo, interna)
    {
    }
}

/// <summary>
/// Configuración del asistente (sección <c>Asistente</c>). La clave de la API de Anthropic <b>nunca</b> va en
/// <c>appsettings*.json</c>: en desarrollo, <c>dotnet user-secrets set "Asistente:ApiKey" "..."</c>; en servidores, la
/// variable de entorno <c>Asistente__ApiKey</c> (o <c>ANTHROPIC_API_KEY</c>).
/// </summary>
public sealed record OpcionesAsistente
{
    /// <summary>Clave de la API de Anthropic. Vacía = asistente no disponible (503 con el formulario de contacto).</summary>
    public string? ApiKey { get; init; }

    /// <summary>Modelo de Claude.</summary>
    public string Modelo { get; init; } = "claude-opus-5-5";

    /// <summary>Esfuerzo (<c>low</c>, <c>medium</c>, <c>high</c>): <c>low</c> basta para preguntas de chat y es lo más rápido.</summary>
    public string Esfuerzo { get; init; } = "low";

    /// <summary>Tokens máximos de cada respuesta del modelo (incluye el razonamiento interno).</summary>
    public int MaxTokens { get; init; } = 8000;

    /// <summary>Vueltas máximas de herramientas por pregunta (cada búsqueda o consulta es una vuelta).</summary>
    public int IteracionesMaximas { get; init; } = 6;

    /// <summary>Preguntas por minuto y dirección IP (protege de abusos y de bots).</summary>
    public int PreguntasPorMinuto { get; init; } = 6;

    /// <summary>Preguntas por hora y dirección IP.</summary>
    public int PreguntasPorHora { get; init; } = 60;

    /// <summary>
    /// Presupuesto diario de tokens (entrada + salida) de todo el asistente, como red de seguridad ante un ataque o un
    /// error. Se reinicia a medianoche (hora de Madrid). 0 = sin límite.
    /// </summary>
    public long TokensDiarios { get; init; } = 20_000_000;

    /// <summary>Formulario de contacto al que se deriva lo que el asistente no puede responder.</summary>
    public string UrlContacto { get; init; } = "https://www.padelfederacion.es/Contacto";

    /// <summary>Carpeta del corpus (<c>documentos.json</c> y <c>corpus.json</c>), relativa a la de la aplicación.</summary>
    public string CarpetaCorpus { get; init; } = "Contenidos/asistente";
}
