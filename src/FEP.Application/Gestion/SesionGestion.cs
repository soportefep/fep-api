using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using FEP.Application.Comun;
using FEP.Application.MiPortal;
using FEP.Contracts.Gestion;

namespace FEP.Application.Gestion;

/// <summary>
/// Usuario de la gestión antigua (<c>SFEP_Usuarios</c>, activo y no borrado) con sus opciones permitidas de
/// <c>SFEP_Usuarios_Permisos</c> (<c>IdOpcion</c> con <c>Permiso = 'S'</c>, p. ej. «7-1» = Noticias).
/// </summary>
public sealed record UsuarioGestion(int IdUsuario, string Nombre, string? Email, int Federacion, IReadOnlyList<string> Opciones);

/// <summary>Acceso a los usuarios de la gestión antigua. Solo lectura.</summary>
public interface IUsuariosGestionRepository
{
    /// <summary>El usuario si existe, está activo, no está borrado y alguna de las claves coincide con la suya.</summary>
    Task<UsuarioGestion?> AccesoAsync(string usuario, IReadOnlyList<string> claves, CancellationToken ct);
}

/// <summary>
/// Paso de las opciones del SFEP (<c>SFEP_Usuarios_Permisos.IdOpcion</c>) a los permisos de la API. Solo están las que ya
/// tienen módulo en FEP.Gestion; cada módulo nuevo añade aquí las suyas.
/// </summary>
public static class PermisosSfep
{
    /// <summary>Permiso «portal» (Portal Web) de la API.</summary>
    public const string Portal = "portal";

    private static readonly IReadOnlyDictionary<string, string> Mapa = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["7-1"] = Portal, // Portal Web › Noticias
    };

    /// <summary>Permisos de la API que dan esas opciones del SFEP, sin repetir.</summary>
    public static IReadOnlyList<string> DeOpciones(IEnumerable<string> opciones) =>
        [.. opciones.Select(o => Mapa.GetValueOrDefault(o.Trim())).OfType<string>().Distinct(StringComparer.Ordinal)];
}

/// <summary>Webs de noticias por federación (<c>SFEP_Noticias.Site</c>): la FEP y las dos autonómicas que tienen la suya.</summary>
public static class WebsNoticias
{
    /// <summary>La web de noticias de esa federación, o <c>null</c> si no tiene.</summary>
    public static string? DeFederacion(int federacion) => federacion switch
    {
        0 => "FEP",
        13 => "CAN",
        8 => "GAL",
        _ => null,
    };
}

/// <summary>Qué ha pasado en un paso del inicio de sesión de gestión.</summary>
public enum EstadoSesionGestion
{
    /// <summary>Correcto (200).</summary>
    Correcto,

    /// <summary>Faltan datos (400).</summary>
    DatosIncorrectos,

    /// <summary>Usuario, clave o código que no coinciden (401).</summary>
    NoCoincide,

    /// <summary>Demasiados intentos (429).</summary>
    Bloqueado,

    /// <summary>No se puede mandar el código (503).</summary>
    NoDisponible,
}

/// <summary>Resultado del primer paso: el reto creado, a qué correo ha ido el código y cuándo caduca.</summary>
public sealed record ResultadoInicioGestion(EstadoSesionGestion Estado, RetoSesionGestionDto? Reto = null, string? Mensaje = null);

/// <summary>Resultado del segundo paso: el usuario, con sus permisos ya traducidos, si el código es bueno.</summary>
public sealed record ResultadoCodigoGestion(EstadoSesionGestion Estado, UsuarioGestion? Usuario = null, IReadOnlyList<string>? Permisos = null, string? Mensaje = null);

/// <summary>
/// Retos pendientes del inicio de sesión de gestión y fallos de clave por usuario. En memoria (una sola instancia de la API,
/// como el resto de límites): si la API se reinicia, quien estaba a mitad vuelve a empezar.
/// </summary>
public sealed class RetosGestion(IReloj reloj)
{
    /// <summary>Lo que dura un código.</summary>
    public static readonly TimeSpan Vida = TimeSpan.FromMinutes(10);

    /// <summary>Códigos equivocados que anulan un reto.</summary>
    public const int FallosCodigo = 5;

    /// <summary>Claves equivocadas seguidas que bloquean a un usuario durante <see cref="Bloqueo"/>.</summary>
    public const int FallosClave = 5;

    /// <summary>Bloqueo tras <see cref="FallosClave"/> claves equivocadas.</summary>
    public static readonly TimeSpan Bloqueo = TimeSpan.FromMinutes(30);

    private sealed record Reto(UsuarioGestion Usuario, byte[] Huella, DateTimeOffset Caduca, int Fallos);

    private readonly ConcurrentDictionary<string, Reto> retos = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, (int Fallos, DateTimeOffset Desde)> claves = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Si ese usuario está bloqueado por claves equivocadas.</summary>
    public bool Bloqueado(string usuario) =>
        claves.TryGetValue(usuario, out var f) && f.Fallos >= FallosClave && reloj.AhoraUtc - f.Desde < Bloqueo;

    /// <summary>Apunta una clave equivocada de ese usuario.</summary>
    public void FalloClave(string usuario) => claves.AddOrUpdate(usuario,
        _ => (1, reloj.AhoraUtc),
        (_, f) => reloj.AhoraUtc - f.Desde >= Bloqueo ? (1, reloj.AhoraUtc) : (f.Fallos + 1, f.Desde));

    /// <summary>Clave buena: se olvidan sus fallos.</summary>
    public void AciertoClave(string usuario) => claves.TryRemove(usuario, out _);

    /// <summary>Crea un reto para ese usuario con un código nuevo de 6 cifras. Anula los retos anteriores del mismo usuario.</summary>
    public (string Reto, string Codigo, DateTimeOffset Caduca) Crear(UsuarioGestion usuario)
    {
        Limpiar();
        foreach (var r in retos.Where(r => r.Value.Usuario.IdUsuario == usuario.IdUsuario).Select(r => r.Key).ToList())
        {
            retos.TryRemove(r, out _);
        }

        var id = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var codigo = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
        var caduca = reloj.AhoraUtc.Add(Vida);
        retos[id] = new Reto(usuario, Huella(id, codigo), caduca, 0);
        return (id, codigo, caduca);
    }

    /// <summary>
    /// Comprueba el código. Bien: devuelve el usuario y gasta el reto. Mal: suma un fallo y, al quinto, anula el reto.
    /// </summary>
    public (EstadoSesionGestion Estado, UsuarioGestion? Usuario) Comprobar(string reto, string codigo)
    {
        if (!retos.TryGetValue(reto, out var r) || r.Caduca <= reloj.AhoraUtc)
        {
            retos.TryRemove(reto, out _);
            return (EstadoSesionGestion.NoCoincide, null);
        }

        if (CryptographicOperations.FixedTimeEquals(r.Huella, Huella(reto, codigo)))
        {
            return retos.TryRemove(reto, out _) ? (EstadoSesionGestion.Correcto, r.Usuario) : (EstadoSesionGestion.NoCoincide, null);
        }

        var fallos = r.Fallos + 1;
        if (fallos >= FallosCodigo)
        {
            retos.TryRemove(reto, out _);
            return (EstadoSesionGestion.Bloqueado, null);
        }
        retos.TryUpdate(reto, r with { Fallos = fallos }, r);
        return (EstadoSesionGestion.NoCoincide, null);
    }

    private void Limpiar()
    {
        var ahora = reloj.AhoraUtc;
        foreach (var r in retos.Where(r => r.Value.Caduca <= ahora).Select(r => r.Key).ToList())
        {
            retos.TryRemove(r, out _);
        }
    }

    private static byte[] Huella(string reto, string codigo) => SHA256.HashData(Encoding.UTF8.GetBytes(reto + ":" + codigo));
}

/// <summary>
/// Inicio de sesión de la gestión, provisional hasta FEP.Identity: usuario y clave del SFEP (<c>SFEP_Usuarios</c>, como
/// ControlAcceso.asp pero con parámetros) y, como segundo factor, un código de 6 cifras que llega al correo del usuario.
/// Solo entra quien tenga algún permiso de un módulo que ya exista en FEP.Gestion.
/// </summary>
public sealed class SesionGestion(IUsuariosGestionRepository usuarios, RetosGestion retos, IEnvioCorreo correo)
{
    private const string NoCoincide = "El usuario o la clave no son correctos.";

    /// <summary>Primer paso: comprueba usuario y clave y manda el código.</summary>
    public async Task<ResultadoInicioGestion> IniciarAsync(InicioSesionGestionDto peticion, CancellationToken ct)
    {
        var usuario = peticion.Usuario?.Trim() ?? "";
        var clave = peticion.Clave?.Trim() ?? "";
        if (usuario.Length is 0 or > 50 || clave.Length is 0 or > 50)
        {
            return new(EstadoSesionGestion.DatosIncorrectos, Mensaje: "Escribe tu usuario y tu clave del SFEP.");
        }
        if (!correo.Configurado)
        {
            return new(EstadoSesionGestion.NoDisponible, Mensaje: "Ahora mismo no se puede mandar el código de acceso. Avisa a informática.");
        }
        if (retos.Bloqueado(usuario))
        {
            return new(EstadoSesionGestion.Bloqueado, Mensaje: "Demasiados intentos fallidos. Prueba de nuevo dentro de media hora.");
        }

        var u = await usuarios.AccesoAsync(usuario, ClaveWebAntigua.Candidatas(clave), ct).ConfigureAwait(false);
        if (u is null)
        {
            retos.FalloClave(usuario);
            return new(EstadoSesionGestion.NoCoincide, Mensaje: NoCoincide);
        }
        retos.AciertoClave(usuario);

        // Sin correo o sin ningún módulo que abrir: mismo mensaje que una clave equivocada, para no dar pistas.
        if (string.IsNullOrWhiteSpace(u.Email) || !u.Email.Contains('@', StringComparison.Ordinal) || PermisosSfep.DeOpciones(u.Opciones).Count == 0)
        {
            return new(EstadoSesionGestion.NoCoincide, Mensaje: "Tu usuario no puede entrar todavía en la gestión nueva. Avisa a informática.");
        }

        var (reto, codigo, caduca) = retos.Crear(u);
        var enviado = await correo.EnviarAsync(new CorreoSaliente(
            u.Email.Trim(), null, "Código para entrar en la gestión de la FEP",
            $"""
            Hola, {u.Nombre}:

            Tu código para entrar en la gestión de la Federación Española de Pádel es:

                {codigo}

            Caduca en {(int)RetosGestion.Vida.TotalMinutes} minutos. Si no has sido tú, no lo uses y avisa a informática: alguien conoce tu clave.
            """), ct).ConfigureAwait(false);
        if (!enviado)
        {
            return new(EstadoSesionGestion.NoDisponible, Mensaje: "No se ha podido mandar el código de acceso. Prueba de nuevo en un momento.");
        }

        return new(EstadoSesionGestion.Correcto, new RetoSesionGestionDto(reto, Ocultar(u.Email.Trim()), caduca));
    }

    /// <summary>Segundo paso: comprueba el código y devuelve el usuario con sus permisos.</summary>
    public ResultadoCodigoGestion Confirmar(CodigoSesionGestionDto peticion)
    {
        var reto = peticion.Reto?.Trim() ?? "";
        var codigo = new string((peticion.Codigo ?? "").Where(char.IsAsciiDigit).ToArray());
        if (reto.Length is 0 or > 100 || codigo.Length != 6)
        {
            return new(EstadoSesionGestion.DatosIncorrectos, Mensaje: "Escribe el código de 6 cifras que te ha llegado por correo.");
        }

        var (estado, u) = retos.Comprobar(reto, codigo);
        return estado switch
        {
            EstadoSesionGestion.Correcto when u is not null => new(estado, u, PermisosSfep.DeOpciones(u.Opciones)),
            EstadoSesionGestion.Bloqueado => new(estado, Mensaje: "Demasiados códigos equivocados. Vuelve a escribir tu usuario y tu clave."),
            _ => new(EstadoSesionGestion.NoCoincide, Mensaje: "El código no es correcto o ha caducado."),
        };
    }

    /// <summary>«ana.perez@padelfederacion.es» → «a***@padelfederacion.es».</summary>
    public static string Ocultar(string email)
    {
        var arroba = email.IndexOf('@', StringComparison.Ordinal);
        return arroba <= 0 ? "***" : email[0] + "***" + email[arroba..];
    }
}
