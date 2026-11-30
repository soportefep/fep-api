using System.Text;
using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using FEP.Application.Asistente;
using FEP.Application.Comun;
using FEP.Contracts.Asistente;
using Microsoft.Extensions.Logging;

namespace FEP.Infrastructure.Asistente;

/// <summary>
/// Cliente de la API de Anthropic, uno para toda la aplicación (reutiliza las conexiones). <c>null</c> si no hay clave:
/// el asistente responde entonces 503 con el formulario de contacto.
/// </summary>
internal sealed class ClienteClaude(OpcionesAsistente opciones) : IDisposable
{
    private readonly Lazy<AnthropicClient?> cliente = new(() =>
    {
        var clave = string.IsNullOrWhiteSpace(opciones.ApiKey) ? Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY") : opciones.ApiKey;
        return string.IsNullOrWhiteSpace(clave) ? null : new AnthropicClient { ApiKey = clave };
    });

    public AnthropicClient? Cliente => cliente.Value;

    public void Dispose()
    {
        if (cliente.IsValueCreated)
        {
            cliente.Value?.Dispose();
        }
    }
}

/// <summary>
/// Asistente con Claude (API de Anthropic, SDK oficial) y las herramientas de <see cref="HerramientasAsistente"/>.
/// Bucle de herramientas propio y sin estado: cada petición trae su historial. Origen: web-fep-002.
/// <list type="bullet">
/// <item>Instrucciones + catálogo + herramientas forman un prefijo estable que se cachea (abarata cada pregunta).</item>
/// <item>Respaldo en el servidor ante rechazos del filtro de seguridad (<c>fallbacks: "default"</c>).</item>
/// <item>Esfuerzo bajo (<see cref="OpcionesAsistente.Esfuerzo"/>): respuestas de chat rápidas.</item>
/// <item>Los bloques de razonamiento se devuelven intactos (con su firma) en cada vuelta del bucle.</item>
/// </list>
/// </summary>
internal sealed partial class AsistenteClaude : IAsistente
{
    /// <summary>Beta del respaldo en el servidor ante rechazos.</summary>
    private const string BetaRespaldo = "server-side-fallback-2026-07-01";

    private readonly OpcionesAsistente opciones;
    private readonly ClienteClaude cliente;
    private readonly HerramientasAsistente herramientas;
    private readonly PresupuestoAsistente presupuesto;
    private readonly IReloj reloj;
    private readonly ILogger<AsistenteClaude> logger;
    private readonly string instrucciones;
    private readonly List<BetaToolUnion> definiciones;

    public AsistenteClaude(
        OpcionesAsistente opciones,
        ClienteClaude cliente,
        HerramientasAsistente herramientas,
        ICorpusNormativa corpus,
        PresupuestoAsistente presupuesto,
        IReloj reloj,
        ILogger<AsistenteClaude> logger)
    {
        this.opciones = opciones;
        this.cliente = cliente;
        this.herramientas = herramientas;
        this.presupuesto = presupuesto;
        this.reloj = reloj;
        this.logger = logger;
        instrucciones = InstruccionesAsistente.Construir(corpus.Documentos);
        definiciones = [.. herramientas.Definiciones.Select(ComoHerramienta)];
    }

    public async Task<RespuestaChatDto> ResponderAsync(PeticionChatDto peticion, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(peticion);
        if (cliente.Cliente is null)
        {
            throw new AsistenteNoDisponibleException("Falta la clave de la API de Anthropic (Asistente:ApiKey).");
        }

        if (!presupuesto.HayPresupuesto())
        {
            throw new AsistenteNoDisponibleException("Se ha agotado el presupuesto diario del asistente.");
        }

        var idioma = peticion.Idioma?.ToLowerInvariant() ?? "es";
        var mensajes = Conversacion(peticion.Mensajes!);
        var sistema = new List<BetaTextBlockParam>
        {
            new() { Text = instrucciones, CacheControl = new BetaCacheControlEphemeral() },
            new() { Text = InstruccionesAsistente.Contexto(reloj.HoyMadrid, idioma) },
        };

        var fuentes = new List<FuenteChatDto>();
        for (var vuelta = 0; vuelta < opciones.IteracionesMaximas; vuelta++)
        {
            var respuesta = await LlamarAsync(cliente.Cliente, sistema, mensajes, ct).ConfigureAwait(false);

            if (respuesta.StopReason == "refusal")
            {
                return Derivada(fuentes, idioma == "en"
                    ? "Sorry, I can't help with that request. If you need anything from the FEP, please use the contact form."
                    : "Lo siento, no puedo ayudarte con esa petición. Si necesitas algo de la FEP, escríbenos desde el formulario de contacto.");
            }

            var (eco, llamadas, texto) = Desglosar(respuesta);
            if (llamadas.Count == 0)
            {
                return Final(texto, fuentes);
            }

            // Ejecuta las herramientas pedidas (en paralelo) y devuelve todos los resultados en un único mensaje.
            var resultados = await Task.WhenAll(llamadas.Select(l => EjecutarAsync(l.Name, l.Input, ct))).ConfigureAwait(false);
            var bloques = new List<BetaContentBlockParam>();
            for (var i = 0; i < llamadas.Count; i++)
            {
                fuentes.AddRange(resultados[i].Fuentes);
                bloques.Add(new BetaToolResultBlockParam
                {
                    ToolUseID = llamadas[i].ID,
                    Content = resultados[i].Contenido,
                    IsError = resultados[i].EsError,
                });
            }

            mensajes.Add(new BetaAssistantMessageParam { Content = eco });
            mensajes.Add(new BetaUserMessageParam { Content = bloques });
        }

        VueltasAgotadas(logger, opciones.IteracionesMaximas);
        return Derivada(fuentes, idioma == "en"
            ? "I couldn't find a reliable answer to your question. Please contact the FEP through the contact form."
            : "No he encontrado una respuesta fiable a tu pregunta. Puedes consultarlo a la FEP desde el formulario de contacto.");
    }

    private async Task<ResultadoHerramienta> EjecutarAsync(string nombre, IReadOnlyDictionary<string, JsonElement> entrada, CancellationToken ct)
    {
        try
        {
            return await herramientas.EjecutarAsync(nombre, entrada, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // Un fallo de datos (BD caída…) se le explica al modelo: el chat no debe caerse.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            HerramientaFallida(logger, ex, nombre);
            return ResultadoHerramienta.Fallo(
                "Los datos no están disponibles en este momento. Indica al usuario que puede consultarlos en la web o " +
                "volver a intentarlo más tarde.");
        }
    }

    private async Task<BetaMessage> LlamarAsync(
        AnthropicClient anthropic, List<BetaTextBlockParam> sistema, List<BetaMessageParam> mensajes, CancellationToken ct)
    {
        var parametros = new MessageCreateParams
        {
            Model = opciones.Modelo,
            MaxTokens = opciones.MaxTokens,
            Betas = [BetaRespaldo],
            Fallbacks = new Default(),
            System = sistema,
            Tools = definiciones,
            OutputConfig = new BetaOutputConfig { Effort = Esfuerzo(opciones.Esfuerzo) },
            Messages = [.. mensajes],
        };

        try
        {
            var respuesta = await anthropic.Beta.Messages.Create(parametros, ct).ConfigureAwait(false);
            var u = respuesta.Usage;
            presupuesto.Registrar(u.InputTokens + u.OutputTokens + (u.CacheCreationInputTokens ?? 0) + (u.CacheReadInputTokens ?? 0));
            Consumo(logger, respuesta.StopReason?.ToString(), u.InputTokens, u.OutputTokens, u.CacheReadInputTokens, u.CacheCreationInputTokens);
            return respuesta;
        }
        catch (AnthropicRateLimitException ex)
        {
            throw new AsistenteNoDisponibleException("Límite de peticiones de la API de Anthropic.", ex);
        }
        catch (Anthropic5xxException ex)
        {
            throw new AsistenteNoDisponibleException("La API de Anthropic no responde.", ex);
        }
        catch (AnthropicApiException ex)
        {
            // 400/401/403/404: error de configuración (clave, modelo) o de la petición. Se registra con detalle.
            ErrorApi(logger, ex);
            throw new AsistenteNoDisponibleException("Error de la API de Anthropic.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new AsistenteNoDisponibleException("Sin conexión con la API de Anthropic.", ex);
        }
    }

    /// <summary>Historial del chat → mensajes de la API (las respuestas previas largas se recortan).</summary>
    private static List<BetaMessageParam> Conversacion(IReadOnlyList<MensajeChatDto> historial)
    {
        var mensajes = new List<BetaMessageParam>();
        foreach (var m in historial)
        {
            var texto = m.Texto!.Trim();
            if (m.Rol == ReglasChat.RolAsistente)
            {
                if (texto.Length > ReglasChat.LongitudMaximaRespuestaPrevia)
                {
                    texto = texto[..ReglasChat.LongitudMaximaRespuestaPrevia];
                }

                mensajes.Add(new BetaAssistantMessageParam { Content = texto });
            }
            else
            {
                mensajes.Add(new BetaUserMessageParam { Content = texto });
            }
        }

        return mensajes;
    }

    /// <summary>
    /// Separa la respuesta en: el eco para el siguiente turno (todos los bloques, con el razonamiento intacto y su
    /// firma), las llamadas a herramientas y el texto visible.
    /// </summary>
    private static (List<BetaContentBlockParam> Eco, List<BetaToolUseBlock> Llamadas, string Texto) Desglosar(BetaMessage respuesta)
    {
        var eco = new List<BetaContentBlockParam>();
        var llamadas = new List<BetaToolUseBlock>();
        var texto = new StringBuilder();
        foreach (var bloque in respuesta.Content)
        {
            if (bloque.TryPickText(out var t))
            {
                eco.Add(new BetaTextBlockParam { Text = t.Text });
                texto.Append(t.Text);
            }
            else if (bloque.TryPickThinking(out var th))
            {
                eco.Add(new BetaThinkingBlockParam { Thinking = th.Thinking, Signature = th.Signature });
            }
            else if (bloque.TryPickRedactedThinking(out var r))
            {
                eco.Add(new BetaRedactedThinkingBlockParam { Data = r.Data });
            }
            else if (bloque.TryPickToolUse(out var tu))
            {
                eco.Add(new BetaToolUseBlockParam { ID = tu.ID, Name = tu.Name, Input = tu.Input });
                llamadas.Add(tu);
            }
        }

        return (eco, llamadas, texto.ToString());
    }

    private RespuestaChatDto Final(string texto, List<FuenteChatDto> fuentes)
    {
        var derivar = texto.Contains(InstruccionesAsistente.MarcaDerivar, StringComparison.Ordinal);
        texto = texto.Replace(InstruccionesAsistente.MarcaDerivar, string.Empty, StringComparison.Ordinal).Trim();
        return new RespuestaChatDto(texto, Unicas(fuentes), derivar, opciones.UrlContacto);
    }

    private RespuestaChatDto Derivada(List<FuenteChatDto> fuentes, string texto) => new(texto, Unicas(fuentes), true, opciones.UrlContacto);

    /// <summary>Fuentes sin repetir (la misma búsqueda puede devolver el mismo documento varias veces), como mucho 8.</summary>
    internal static IReadOnlyList<FuenteChatDto> Unicas(List<FuenteChatDto> fuentes) =>
        fuentes
            .GroupBy(f => (f.Tipo, f.Titulo))
            .Select(g => g.First() with
            {
                Detalle = string.Join("; ", g.Select(f => f.Detalle).OfType<string>().Distinct(StringComparer.Ordinal)) is { Length: > 0 } d ? d : null,
            })
            .Take(8)
            .ToArray();

    private static BetaToolUnion ComoHerramienta(DefinicionHerramienta d)
    {
        var propiedades = d.Esquema.GetProperty("properties").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());
        var requeridas = d.Esquema.TryGetProperty("required", out var r) ? r.EnumerateArray().Select(x => x.GetString()!).ToList() : [];
        return new BetaTool
        {
            Name = d.Nombre,
            Description = d.Descripcion,
            InputSchema = new() { Properties = propiedades, Required = requeridas },
        };
    }

    private static Effort Esfuerzo(string valor) => valor.ToLowerInvariant() switch
    {
        "medium" => Effort.Medium,
        "high" => Effort.High,
        _ => Effort.Low,
    };

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Asistente: stop={Stop} entrada={Entrada} salida={Salida} cache_leida={CacheLeida} cache_creada={CacheCreada}")]
    private static partial void Consumo(ILogger logger, string? stop, long entrada, long salida, long? cacheLeida, long? cacheCreada);

    [LoggerMessage(Level = LogLevel.Warning, Message = "El asistente agotó las {Vueltas} vueltas de herramientas sin responder")]
    private static partial void VueltasAgotadas(ILogger logger, int vueltas);

    [LoggerMessage(Level = LogLevel.Warning, Message = "La herramienta {Herramienta} del asistente ha fallado")]
    private static partial void HerramientaFallida(ILogger logger, Exception ex, string herramienta);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error de la API de Anthropic en el asistente")]
    private static partial void ErrorApi(ILogger logger, Exception ex);
}
