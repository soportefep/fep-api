namespace FEP.Application.Integraciones;

/// <summary>
/// Credenciales de la API antigua (<c>Org_id</c> + <c>Secret_Key</c> de <c>SFEP_Federaciones</c>), solo para la fachada
/// Legacy. Se comparan como hoy (sin distinguir mayúsculas, por la intercalación de la BD) para no dejar fuera a ningún
/// integrador; la superficie nueva de integradores usa OAuth.
/// </summary>
public interface ICredencialesLegacy
{
    /// <summary>Federación a la que pertenecen las credenciales, o <c>null</c> si no son válidas o faltan.</summary>
    Task<int?> ValidarAsync(string? orgId, string? secretKey, CancellationToken ct);
}
