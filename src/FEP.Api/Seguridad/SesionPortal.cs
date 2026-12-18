using System.Security.Claims;
using System.Text;
using FEP.Application.MiPortal;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FEP.Api.Seguridad;

/// <summary>
/// Configuración de la sesión de Mi Portal (sección <c>SesionPortal</c>). La clave de firma NUNCA va en el repositorio:
/// en desarrollo, user-secrets; en el servidor, variable de entorno <c>SesionPortal__Clave</c> o el
/// <c>appsettings.Production.json</c> del servidor. Sin clave, Mi Portal está apagado: el inicio de sesión responde 503 y
/// todo <c>/api/v1/me</c> sigue respondiendo 401.
/// </summary>
public sealed class SesionPortalOptions
{
    public const string Seccion = "SesionPortal";

    /// <summary>Clave de firma (HMAC-SHA256), de al menos 32 caracteres.</summary>
    public string? Clave { get; set; }

    /// <summary>Minutos que dura una sesión.</summary>
    public int Minutos { get; set; } = 60;

    /// <summary>Minutos que dura una sesión de gestión (FEP.Gestion): una jornada.</summary>
    public int MinutosGestion { get; set; } = 480;

    public const string Emisor = "fep-api";

    public const string Audiencia = "fep-mi-portal";

    /// <summary>Si hay clave válida.</summary>
    public bool Activa => Clave is { Length: >= 32 };

    public SymmetricSecurityKey ClaveFirma() => new(Encoding.UTF8.GetBytes(Clave!));
}

/// <summary>Crea los tokens de la sesión de Mi Portal con las claims que lee <see cref="UsuarioActualHttp"/>.</summary>
public sealed class EmisorSesionPortal(SesionPortalOptions opciones, TimeProvider reloj)
{
    public bool Activa => opciones.Activa;

    /// <summary>Token firmado para esa persona y cuándo caduca.</summary>
    public (string Token, DateTimeOffset Caduca) Emitir(FederadoSesion f)
    {
        var claims = new List<Claim>
        {
            new("sub", f.IdFicha.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new("name", f.Nombre),
            new("licencia", f.Licencia.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new("tipo", f.Tipo.ToString()),
            new("jti", Guid.NewGuid().ToString("N")),
        };
        void Licencia(int? numero, string tipo, string rol)
        {
            if (numero is > 0)
            {
                claims.Add(new("tipo_licencia", tipo));
                if (!claims.Any(c => c.Type == "role" && c.Value == rol))
                {
                    claims.Add(new("role", rol));
                }
            }
        }
        Licencia(f.LicenciaJugador, "J", Roles.Jugador);
        Licencia(f.LicenciaSilla, "S", Roles.Jugador);
        Licencia(f.LicenciaTecnico, "T", Roles.Tecnico);
        Licencia(f.LicenciaArbitro, "A", Roles.Arbitro);
        if (!claims.Any(c => c.Type == "role"))
        {
            // Ha entrado con una licencia: al menos el rol de esa.
            claims.Add(new("role", f.Tipo switch { 'T' => Roles.Tecnico, 'A' => Roles.Arbitro, _ => Roles.Jugador }));
        }

        return Firmar(claims);
    }

    /// <summary>
    /// Token de Mi Club: rol <c>club</c> y el código del club en la claim <c>club</c>. El <c>sub</c> lleva el prefijo
    /// «club:», así nunca se confunde con una ficha de Mi Portal.
    /// </summary>
    public (string Token, DateTimeOffset Caduca) EmitirClub(FEP.Application.MiClub.ClubSesion club) =>
        Firmar(
        [
            new("sub", "club:" + club.IdClub),
            new("name", club.Nombre),
            new("club", club.IdClub),
            new("role", Roles.Club),
            new("jti", Guid.NewGuid().ToString("N")),
        ]);

    /// <summary>
    /// Token de la gestión (FEP.Gestion), provisional hasta FEP.Identity: usuario del SFEP que ha pasado el código por
    /// correo (<c>amr = mfa</c>), su federación y sus permisos. El <c>sub</c> lleva el prefijo «usuario:», así nunca se
    /// confunde con una ficha ni con un club, y no lleva rol de jugador ni de club: no abre <c>/me</c>.
    /// </summary>
    public (string Token, DateTimeOffset Caduca) EmitirGestion(FEP.Application.Gestion.UsuarioGestion usuario, IReadOnlyList<string> permisos)
    {
        var claims = new List<Claim>
        {
            new("sub", "usuario:" + usuario.IdUsuario.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new("name", usuario.Nombre),
            new("role", usuario.Federacion == 0 ? Roles.PersonalFep : Roles.FederacionAutonomica),
            new("federacion", usuario.Federacion.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new("amr", "pwd"),
            new("amr", "mfa"),
            new("jti", Guid.NewGuid().ToString("N")),
        };
        claims.AddRange(permisos.Select(p => new Claim("permiso", p)));
        return Firmar(claims, opciones.MinutosGestion);
    }

    private (string Token, DateTimeOffset Caduca) Firmar(List<Claim> claims, int? minutos = null)
    {
        var ahora = reloj.GetUtcNow();
        var caduca = ahora.AddMinutes(Math.Clamp(minutos ?? opciones.Minutos, 5, 24 * 60));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = SesionPortalOptions.Emisor,
            Audience = SesionPortalOptions.Audiencia,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = ahora.UtcDateTime,
            NotBefore = ahora.UtcDateTime,
            Expires = caduca.UtcDateTime,
            SigningCredentials = new SigningCredentials(opciones.ClaveFirma(), SecurityAlgorithms.HmacSha256),
        };
        return (new JsonWebTokenHandler().CreateToken(descriptor), caduca);
    }
}
