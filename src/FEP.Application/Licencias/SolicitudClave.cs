using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Licencias;

namespace FEP.Application.Licencias;

/// <summary>Ficha de la licencia con lo que hace falta para mandar la clave (nunca sale de la API).</summary>
/// <param name="FechaNac">Fecha de nacimiento tal como está en la BD (texto dd/mm/aaaa).</param>
public sealed record FichaClaveFila(int IdFicha, string? Nombre, string? Dni, string? FechaNac, string? Email);

/// <summary>Fichas y clave personal (<c>SFEP_Fichas.ClaveMod</c>) para «Solicita tu clave».</summary>
public interface ISolicitudClaveRepository
{
    /// <summary>La ficha de esa licencia del tipo dado (J, S, T o A); <c>null</c> si no hay.</summary>
    Task<FichaClaveFila?> FichaAsync(char tipo, int licencia, CancellationToken ct);

    /// <summary>
    /// La clave personal de la ficha. Si no tiene, guarda <paramref name="nueva"/> (como el ASP, que además dejaba
    /// <c>Foto = 'N'</c>) y la devuelve.
    /// </summary>
    Task<string> ClaveAsync(int idFicha, string nueva, CancellationToken ct);
}

/// <summary>Qué ha pasado al pedir la clave (el controlador lo traduce a un código HTTP).</summary>
public enum EstadoSolicitudClave
{
    /// <summary>Enviada al email de la licencia (200).</summary>
    Enviada,

    /// <summary>Faltan datos o no son válidos (400).</summary>
    DatosIncorrectos,

    /// <summary>La licencia, el DNI o la fecha de nacimiento no coinciden (403).</summary>
    NoCoincide,

    /// <summary>La licencia no tiene email (409).</summary>
    SinEmail,

    /// <summary>Demasiados intentos fallidos o demasiados envíos para esa licencia (429).</summary>
    Bloqueado,

    /// <summary>No se ha podido mandar el correo (503).</summary>
    NoEnviada,
}

/// <summary>Resultado de pedir la clave.</summary>
public sealed record RespuestaSolicitudClave(EstadoSolicitudClave Estado, ClaveEnviadaDto? Valor = null, string? Mensaje = null, string? Motivo = null);

/// <summary>
/// Envíos de la clave por licencia: como mucho <see cref="Maximo"/> en <see cref="Ventana"/>, para que nadie llene de
/// correos el buzón de un federado. En memoria (un solo servidor).
/// </summary>
public sealed class LimiteEnviosClave(IReloj reloj)
{
    public const int Maximo = 3;

    public static readonly TimeSpan Ventana = TimeSpan.FromHours(24);

    private readonly ConcurrentDictionary<int, List<DateTimeOffset>> envios = new();

    /// <summary>Si aún se puede mandar a esa licencia.</summary>
    public bool Permitido(int licencia)
    {
        var desde = reloj.AhoraUtc - Ventana;
        var lista = envios.GetOrAdd(licencia, _ => []);
        lock (lista)
        {
            lista.RemoveAll(x => x <= desde);
            return lista.Count < Maximo;
        }
    }

    /// <summary>Apunta un envío.</summary>
    public void Enviado(int licencia)
    {
        var lista = envios.GetOrAdd(licencia, _ => []);
        lock (lista)
        {
            lista.Add(reloj.AhoraUtc);
        }
    }
}

/// <summary>
/// «Solicita tu clave»: manda la clave personal de la licencia a su email si quien la pide da el DNI y la fecha de
/// nacimiento del titular. Sustituye a Licencias_SolicitaClave.asp y cargaremail.asp. Como allí, si la ficha no tiene
/// clave se le crea una; aquí aleatoria (el ASP la formaba con el número de ficha y tres cifras). A diferencia del ASP,
/// el envío solo sale si los datos coinciden en la misma petición, los fallos cuentan para el bloqueo de la licencia
/// (<see cref="IntentosClave"/>) y hay un máximo de envíos por licencia (<see cref="LimiteEnviosClave"/>).
/// </summary>
public sealed class SolicitudClave(
    ISolicitudClaveRepository repositorio, IEnvioCorreo correo, IntentosClave intentos, LimiteEnviosClave envios)
{
    private const string Caracteres = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";

    /// <summary>Longitud de las claves nuevas.</summary>
    public const int LongitudClave = 8;

    public async Task<RespuestaSolicitudClave> SolicitarAsync(SolicitudClaveDto? peticion, CancellationToken ct)
    {
        var tipo = string.IsNullOrWhiteSpace(peticion?.Tipo) ? 'J' : char.ToUpperInvariant(peticion.Tipo.Trim()[0]);
        var dni = Dni(peticion?.Dni);
        if (peticion?.Licencia is not > 0 || peticion.Tipo is { Length: > 1 } || tipo is not ('J' or 'S' or 'T' or 'A')
            || dni is null || peticion.Dni!.Count(char.IsLetterOrDigit) is < 5 or > 20 || peticion.FechaNacimiento is null)
        {
            return new(EstadoSolicitudClave.DatosIncorrectos, Mensaje: "Escribe tu número de licencia, tu DNI con la letra y tu fecha de nacimiento.");
        }

        var licencia = peticion.Licencia.Value;
        if (intentos.Bloqueada(licencia))
        {
            return new(EstadoSolicitudClave.Bloqueado,
                Mensaje: $"Demasiados intentos con datos equivocados. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos.");
        }

        var ficha = await repositorio.FichaAsync(tipo, licencia, ct).ConfigureAwait(false);
        if (ficha is null || Dni(ficha.Dni) != dni || Fecha(ficha.FechaNac) != peticion.FechaNacimiento)
        {
            intentos.Fallo(licencia);
            return new(EstadoSolicitudClave.NoCoincide,
                Mensaje: "Los datos no coinciden con los de esa licencia. Revisa el número y el tipo de licencia, el DNI y la fecha de nacimiento.");
        }

        if (string.IsNullOrWhiteSpace(ficha.Email) || !ficha.Email.Contains('@', StringComparison.Ordinal))
        {
            return new(EstadoSolicitudClave.SinEmail,
                Mensaje: "Tu licencia no tiene un email al que mandar la clave. Pide a tu federación autonómica que lo añada a tu ficha.",
                Motivo: "sin-email");
        }

        intentos.Acierto(licencia);
        if (!envios.Permitido(licencia))
        {
            return new(EstadoSolicitudClave.Bloqueado,
                Mensaje: $"Ya te hemos mandado la clave {LimiteEnviosClave.Maximo} veces hoy. Mira en tu correo (también en la carpeta de correo no deseado).");
        }

        if (!correo.Configurado)
        {
            return new(EstadoSolicitudClave.NoEnviada, Mensaje: "Ahora mismo no podemos mandar correos. Vuelve a probar más tarde.");
        }

        var clave = await repositorio.ClaveAsync(ficha.IdFicha, Nueva(), ct).ConfigureAwait(false);
        var email = ficha.Email.Trim();
        var saludo = string.IsNullOrWhiteSpace(ficha.Nombre) ? "Hola:" : $"Hola, {ficha.Nombre.Trim()}:";
        var texto = $"""
            {saludo}

            Tu clave personal de la licencia nº {licencia.ToString(CultureInfo.InvariantCulture)} es:

                {clave}

            Con ella puedes firmar las autorizaciones de tus inscripciones, descargar tus certificados de participación y usar «Busco pareja» en padelfederacion.es.

            Si no la has pedido tú, no hagas nada: tu clave sigue siendo la misma y nadie más la ha visto.

            Federación Española de Pádel
            """;
        if (!await correo.EnviarAsync(new CorreoSaliente(email, null, "Tu clave personal de la FEP", texto), ct).ConfigureAwait(false))
        {
            return new(EstadoSolicitudClave.NoEnviada, Mensaje: "No hemos podido mandar el correo. Vuelve a probar más tarde.");
        }

        envios.Enviado(licencia);
        return new(EstadoSolicitudClave.Enviada, new ClaveEnviadaDto(Oculto(email)));
    }

    /// <summary>Clave nueva: <see cref="LongitudClave"/> letras y cifras sin las que se confunden (0/O, 1/l/I).</summary>
    public static string Nueva() => RandomNumberGenerator.GetString(Caracteres, LongitudClave);

    /// <summary>Email oculto en parte: las dos primeras letras y el dominio, como «ro***@example.test».</summary>
    public static string Oculto(string email)
    {
        var arroba = email.IndexOf('@', StringComparison.Ordinal);
        var usuario = email[..arroba];
        return $"{usuario[..Math.Min(2, usuario.Length)]}***{email[arroba..]}";
    }

    /// <summary>DNI sin espacios, guiones ni puntos, en mayúsculas y sin ceros a la izquierda.</summary>
    private static string? Dni(string? dni)
    {
        if (string.IsNullOrWhiteSpace(dni))
        {
            return null;
        }

        var limpio = new string([.. dni.Where(char.IsLetterOrDigit)]).ToUpperInvariant().TrimStart('0');
        return limpio.Length == 0 ? null : limpio;
    }

    /// <summary>Fecha de nacimiento de la ficha (dd/mm/aaaa, con o sin hora; o aaaa-mm-dd).</summary>
    private static DateOnly? Fecha(string? texto)
    {
        var t = texto?.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return t is not null && DateOnly.TryParseExact(t, ["d/M/yyyy", "dd/MM/yyyy", "yyyy-MM-dd", "d-M-yyyy"], CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var f) ? f : null;
    }
}
