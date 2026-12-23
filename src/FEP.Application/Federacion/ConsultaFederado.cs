using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using FEP.Application.Comun;
using FEP.Contracts.Federacion;

namespace FEP.Application.Federacion;

/// <summary>Sección <c>PortalFederado</c> de la configuración.</summary>
public sealed class OpcionesPortalFederado
{
    public const string Seccion = "PortalFederado";

    /// <summary>Quién recibe las consultas (en la web antigua, la vicepresidencia social).</summary>
    public string EmailDestino { get; set; } = "vicepresidente.social@padelfederacion.es";

    /// <summary>Quién recibe lo del circuito de menores (antes, el Contacto.asp de su web).</summary>
    public string EmailMenores { get; set; } = "competicion@padelfederacion.es";
}

/// <summary>Qué ha pasado con la consulta (el controlador lo traduce a un código HTTP).</summary>
public enum EstadoConsultaFederado
{
    /// <summary>Enviada a la FEP (202).</summary>
    Enviada,

    /// <summary>Faltan datos o no son válidos (400): <see cref="RespuestaConsultaFederado.Campo"/> dice cuál.</summary>
    DatosIncorrectos,

    /// <summary>Demasiadas consultas desde ese email o en total (429).</summary>
    Bloqueado,

    /// <summary>No se ha podido mandar el correo (503).</summary>
    NoEnviada,
}

/// <summary>Resultado de mandar la consulta.</summary>
public sealed record RespuestaConsultaFederado(EstadoConsultaFederado Estado, string? Mensaje = null, string? Campo = null);

/// <summary>
/// Consultas enviadas, en memoria (un solo servidor): como mucho <see cref="PorEmail"/> por email y
/// <see cref="EnTotal"/> en total en <see cref="Ventana"/>, para que nadie llene de correos el buzón de la FEP.
/// </summary>
public sealed class LimiteConsultasFederado(IReloj reloj)
{
    public const int PorEmail = 5;

    public const int EnTotal = 200;

    public static readonly TimeSpan Ventana = TimeSpan.FromHours(24);

    private readonly ConcurrentDictionary<string, List<DateTimeOffset>> envios = new(StringComparer.OrdinalIgnoreCase);

    private readonly List<DateTimeOffset> todos = [];

    /// <summary>Si aún se puede mandar una consulta desde ese email.</summary>
    public bool Permitido(string email)
    {
        var desde = reloj.AhoraUtc - Ventana;
        lock (todos)
        {
            todos.RemoveAll(x => x <= desde);
            if (todos.Count >= EnTotal)
            {
                return false;
            }
        }

        var lista = envios.GetOrAdd(email, _ => []);
        lock (lista)
        {
            lista.RemoveAll(x => x <= desde);
            return lista.Count < PorEmail;
        }
    }

    /// <summary>Apunta un envío.</summary>
    public void Enviada(string email)
    {
        var ahora = reloj.AhoraUtc;
        lock (todos)
        {
            todos.Add(ahora);
        }

        var lista = envios.GetOrAdd(email, _ => []);
        lock (lista)
        {
            lista.Add(ahora);
        }
    }
}

/// <summary>
/// «Portal de atención al federado/a» (antes Portal-del-Federado): manda a la FEP por correo la consulta, propuesta o
/// proyecto de quien escribe, que la recibe con el email de esa persona como dirección de respuesta. Como el ASP, pide
/// nombre, email, asunto, consulta y la aceptación de la privacidad (el teléfono es opcional) y no guarda nada en la BD.
/// A diferencia del ASP, el correo va en texto plano (nada de lo escrito se interpreta como HTML) y hay un máximo de
/// consultas por email y en total (<see cref="LimiteConsultasFederado"/>).
/// </summary>
public sealed partial class ConsultaFederado(IEnvioCorreo correo, OpcionesPortalFederado opciones, LimiteConsultasFederado limite)
{
    /// <summary><see cref="ConsultaFederadoDto.Destino"/> del contacto del circuito de menores.</summary>
    public const string Menores = "menores";

    public const int MaximoNombre = 100;
    public const int MaximoTelefono = 20;
    public const int MaximoEmail = 100;
    public const int MaximoAsunto = 150;
    public const int MaximoConsulta = 4000;

    public async Task<RespuestaConsultaFederado> EnviarAsync(ConsultaFederadoDto? consulta, CancellationToken ct)
    {
        var nombre = Linea(consulta?.Nombre);
        var telefono = Linea(consulta?.Telefono);
        var email = Linea(consulta?.Email);
        var asunto = Linea(consulta?.Asunto);
        var texto = consulta?.Consulta?.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();

        if (nombre is null || nombre.Length > MaximoNombre)
        {
            return Mal("nombre", "Escribe tu nombre.");
        }
        if (email is null || email.Length > MaximoEmail || !EmailValido().IsMatch(email))
        {
            return Mal("email", "Escribe un email válido para poder responderte.");
        }
        if (telefono is { Length: > MaximoTelefono } || (telefono is not null && !TelefonoValido().IsMatch(telefono)))
        {
            return Mal("telefono", "Escribe un teléfono válido o déjalo en blanco.");
        }
        if (asunto is null || asunto.Length > MaximoAsunto)
        {
            return Mal("asunto", "Escribe el asunto de tu consulta.");
        }
        if (string.IsNullOrWhiteSpace(texto) || texto.Length > MaximoConsulta)
        {
            return Mal("consulta", $"Escribe tu consulta (como mucho {MaximoConsulta} caracteres).");
        }
        if (consulta?.AceptaPrivacidad != true)
        {
            return Mal("aceptaPrivacidad", "Para enviarnos la consulta tienes que aceptar la política de privacidad.");
        }

        var menores = string.Equals(consulta.Destino, Menores, StringComparison.OrdinalIgnoreCase);
        if (!menores && !string.IsNullOrWhiteSpace(consulta.Destino))
        {
            return Mal("destino", "Valores admitidos: menores.");
        }

        var destino = menores ? opciones.EmailMenores : opciones.EmailDestino;
        if (!limite.Permitido(email))
        {
            return new(EstadoConsultaFederado.Bloqueado,
                "Has enviado muchas consultas hoy. Te responderemos lo antes posible; si es urgente, llámanos por teléfono.");
        }

        if (!correo.Configurado || string.IsNullOrWhiteSpace(destino))
        {
            return new(EstadoConsultaFederado.NoEnviada, "Ahora mismo no podemos recibir consultas. Vuelve a probar más tarde.");
        }

        var cuerpo = $"""
            Consulta enviada desde {(menores ? "el contacto del circuito de menores" : "el Portal de atención al federado/a")} de padelfederacion.es.

            Nombre: {nombre}
            Email: {email}
            Teléfono: {telefono ?? "(no lo ha dado)"}
            Asunto: {asunto}

            Consulta:
            {texto}

            Para responder, contesta a este correo: la respuesta irá a {email}.
            """;
        var enviado = await correo.EnviarAsync(
            new CorreoSaliente(destino.Trim(), email, $"{(menores ? "Circuito de menores" : "Portal del federado/a")}: {asunto}", cuerpo), ct).ConfigureAwait(false);
        if (!enviado)
        {
            return new(EstadoConsultaFederado.NoEnviada, "No hemos podido enviar tu consulta. Vuelve a probar más tarde.");
        }

        limite.Enviada(email);
        return new(EstadoConsultaFederado.Enviada);
    }

    private static RespuestaConsultaFederado Mal(string campo, string mensaje) => new(EstadoConsultaFederado.DatosIncorrectos, mensaje, campo);

    /// <summary>Texto de una línea: sin saltos ni caracteres de control (así no se cuelan en el asunto del correo).</summary>
    private static string? Linea(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return null;
        }

        var limpio = string.Join(' ', texto.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        limpio = new string([.. limpio.Where(c => !char.IsControl(c))]).Trim();
        return limpio.Length == 0 ? null : limpio;
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailValido();

    [GeneratedRegex(@"^\+?[0-9 ().-]{6,20}$", RegexOptions.CultureInvariant)]
    private static partial Regex TelefonoValido();
}
