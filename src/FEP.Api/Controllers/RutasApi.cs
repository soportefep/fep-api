namespace FEP.Api.Controllers;

/// <summary>
/// Prefijos de ruta de cada superficie de la API. Los controladores componen su ruta a partir de aquí
/// (p. ej. <c>[Route(RutasApi.Publico + "/clubes")]</c>) para que el prefijo no se escriba a mano.
/// </summary>
/// <remarks>
/// El módulo interno no tiene por qué coincidir con el primer segmento de la ruta: las rutas ya publicadas por la
/// API de web-fep-002 se mantienen (p. ej. el módulo Rankings responde en <c>/api/v1/competicion/rankings</c>).
/// </remarks>
public static class RutasApi
{
    /// <summary>Contenido público, sin sesión: web y app.</summary>
    public const string Publico = "api/v1";

    /// <summary>Datos de la persona con sesión. La persona sale del token, nunca de la URL.</summary>
    public const string Me = "api/v1/me";

    /// <summary>Gestión de la FEP y de las federaciones autonómicas (2FA, permisos y filtro por federación).</summary>
    public const string Gestion = "api/v1/gestion";

    /// <summary>Integradores externos (sustituye a la API antigua con Org_id/Secret_Key).</summary>
    public const string Partners = "api/partners/v1";

    /// <summary>Llamadas servidor a servidor de terceros (notificación de Redsys, seguimiento de correo…).</summary>
    public const string Webhooks = "api/v1/webhooks";

    /// <summary>
    /// Fachada temporal con las rutas exactas de la API antigua (<c>/API/Produccion/&lt;Operacion&gt;</c>) mientras
    /// los integradores migran a <see cref="Partners"/>. Se retira al cerrar la API antigua.
    /// </summary>
    public const string Legacy = "API/Produccion";

    /// <summary>Prefijos que un controlador público no puede usar aunque empiecen por <see cref="Publico"/>.</summary>
    public static readonly IReadOnlyList<string> Reservados = [Me, Gestion, Webhooks];
}
