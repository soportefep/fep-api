namespace FEP.Contracts.Competicion;

/// <summary>Petición del capitán/a para recibir el código de su equipo en el email de su licencia.</summary>
/// <param name="LicenciaCapitan">Número de licencia del capitán/a que consta en el equipo.</param>
public sealed record EnviarCodigoEquipoDto(int? LicenciaCapitan);

/// <summary>Código enviado: a qué email, oculto en parte. El código nunca va en la respuesta.</summary>
public sealed record CodigoEquipoEnviadoDto(string Email);
