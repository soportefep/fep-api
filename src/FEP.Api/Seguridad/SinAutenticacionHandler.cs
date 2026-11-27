using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace FEP.Api.Seguridad;

/// <summary>
/// Esquema de autenticación PROVISIONAL que nunca autentica a nadie. Mientras no existan FEP.Identity (paso 15) y la
/// validación de Org_id/Secret_Key (paso 19), todo endpoint protegido responde 401 en lugar de fallar con un 500 por
/// falta de esquema. Así ninguna superficie privada puede quedar abierta por error.
/// </summary>
internal sealed class SinAutenticacionHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> opciones,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(opciones, logger, encoder)
{
    public const string Esquema = "Pendiente";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(AuthenticateResult.NoResult());
}
