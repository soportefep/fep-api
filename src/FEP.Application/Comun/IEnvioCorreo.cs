namespace FEP.Application.Comun;

/// <summary>
/// Correo de texto plano que manda la FEP. <c>ResponderA</c>: a quién va la respuesta (p. ej. quien contacta). <c>Copia</c>:
/// otra dirección que lo recibe a la vista (CC), si la hay. <c>Adjunto</c>: un fichero, si lo lleva. <c>OtroAdjunto</c>: un
/// segundo fichero.
/// </summary>
public sealed record CorreoSaliente(
    string Para, string? ResponderA, string Asunto, string Texto, string? Copia = null, AdjuntoCorreo? Adjunto = null,
    AdjuntoCorreo? OtroAdjunto = null);

/// <summary>Fichero adjunto de un correo.</summary>
/// <param name="Nombre">Nombre con el que llega.</param>
/// <param name="Contenido">El fichero.</param>
/// <param name="Tipo">Tipo MIME (<c>application/pdf</c>…).</param>
public sealed record AdjuntoCorreo(string Nombre, byte[] Contenido, string Tipo);

/// <summary>
/// Envío de correos de la FEP (sección <c>Correo</c> de la configuración: relé SMTP, hoy el de Brevo como la web
/// antigua). Las credenciales solo están en la configuración del servidor, nunca en el código.
/// </summary>
public interface IEnvioCorreo
{
    /// <summary>Hay servidor y remitente configurados.</summary>
    bool Configurado { get; }

    /// <summary>Manda el correo. <c>false</c> si no se ha podido (sin configurar o el servidor lo rechaza); no lanza.</summary>
    Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct);
}
