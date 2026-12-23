namespace FEP.Contracts.Federacion;

/// <summary>
/// Consulta del «Portal de atención al federado/a» (antes Portal-del-Federado): la FEP la recibe por correo y responde a
/// quien la manda, al email que da.
/// </summary>
/// <param name="Nombre">Nombre y apellidos de quien escribe.</param>
/// <param name="Telefono">Teléfono de contacto (opcional).</param>
/// <param name="Email">Email al que se le responde.</param>
/// <param name="Asunto">Asunto de la consulta.</param>
/// <param name="Consulta">Consulta, propuesta o proyecto.</param>
/// <param name="AceptaPrivacidad">Acepta la política de privacidad (sin ella no se envía, como en la web antigua).</param>
/// <param name="Destino"><c>menores</c> para el contacto del circuito de menores; <c>null</c>, el portal del federado/a.</param>
public sealed record ConsultaFederadoDto(
    string? Nombre, string? Telefono, string? Email, string? Asunto, string? Consulta, bool AceptaPrivacidad,
    string? Destino = null);
