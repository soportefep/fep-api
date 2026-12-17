using System.Net;
using System.Net.Mail;
using System.Text;
using FEP.Application.Comun;
using Microsoft.Extensions.Logging;

namespace FEP.Infrastructure.Correo;

/// <summary>
/// Sección <c>Correo</c> de la configuración: relé SMTP por el que salen los correos de la FEP. Hoy, el de Brevo
/// (smtp-relay.brevo.com:587 con STARTTLS), como la web antigua. Usuario y clave van solo en la configuración del
/// servidor (variables de entorno o user-secrets), nunca en appsettings.json ni en el código.
/// </summary>
public sealed class OpcionesCorreo
{
    public const string Seccion = "Correo";

    /// <summary>Servidor SMTP (p. ej. smtp-relay.brevo.com). Sin él no se envía nada.</summary>
    public string? Servidor { get; init; }

    /// <summary>Puerto (587 con STARTTLS).</summary>
    public int Puerto { get; init; } = 587;

    /// <summary>Cifrar la conexión (STARTTLS). Solo se desactiva en pruebas locales.</summary>
    public bool Ssl { get; init; } = true;

    public string? Usuario { get; init; }

    public string? Clave { get; init; }

    /// <summary>Dirección que envía (p. ej. confirmaciones@padelfederacion.es).</summary>
    public string? Remitente { get; init; }

    public string NombreRemitente { get; init; } = "Federación Española de Pádel";

    /// <summary>Segundos máximos por envío.</summary>
    public int TiempoMaximoSegundos { get; init; } = 20;
}

/// <summary>Envío de correos de texto plano por SMTP (<see cref="OpcionesCorreo"/>). Nunca lanza: devuelve si se ha enviado.</summary>
internal sealed partial class CorreoSmtp(OpcionesCorreo opciones, ILogger<CorreoSmtp> logger) : IEnvioCorreo
{
    public bool Configurado => !string.IsNullOrWhiteSpace(opciones.Servidor) && MailAddress.TryCreate(opciones.Remitente, out _);

    public async Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(correo);
        if (!Configurado)
        {
            SinConfigurar(logger);
            return false;
        }

        if (!MailAddress.TryCreate(correo.Para, out var para))
        {
            return false;
        }

        try
        {
            using var mensaje = new MailMessage
            {
                From = new MailAddress(opciones.Remitente!, opciones.NombreRemitente, Encoding.UTF8),
                Subject = correo.Asunto.Replace('\r', ' ').Replace('\n', ' '),
                SubjectEncoding = Encoding.UTF8,
                Body = correo.Texto,
                BodyEncoding = Encoding.UTF8,
                IsBodyHtml = false,
            };
            mensaje.To.Add(para);
            if (MailAddress.TryCreate(correo.Copia, out var copia) && !string.Equals(copia.Address, para.Address, StringComparison.OrdinalIgnoreCase))
            {
                mensaje.CC.Add(copia);
            }

            if (MailAddress.TryCreate(correo.ResponderA, out var responder))
            {
                mensaje.ReplyToList.Add(responder);
            }

            foreach (var adjunto in new[] { correo.Adjunto, correo.OtroAdjunto }.OfType<AdjuntoCorreo>())
            {
                // Lo cierra el mensaje al liberarse.
                mensaje.Attachments.Add(new Attachment(new MemoryStream(adjunto.Contenido, writable: false), adjunto.Nombre, adjunto.Tipo));
            }

            using var smtp = new SmtpClient(opciones.Servidor, opciones.Puerto)
            {
                EnableSsl = opciones.Ssl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                Timeout = opciones.TiempoMaximoSegundos * 1000,
            };
            if (!string.IsNullOrWhiteSpace(opciones.Usuario))
            {
                smtp.Credentials = new NetworkCredential(opciones.Usuario, opciones.Clave);
            }

            using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limite.CancelAfter(TimeSpan.FromSeconds(opciones.TiempoMaximoSegundos));
            await smtp.SendMailAsync(mensaje, limite.Token).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or IOException or FormatException
                                       or OperationCanceledException && !ct.IsCancellationRequested)
        {
            NoEnviado(logger, ex);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Correo: no hay servidor SMTP o remitente configurados (sección Correo)")]
    private static partial void SinConfigurar(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Correo: el servidor SMTP no ha aceptado el envío")]
    private static partial void NoEnviado(ILogger logger, Exception ex);
}
