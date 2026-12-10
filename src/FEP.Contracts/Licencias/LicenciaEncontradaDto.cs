namespace FEP.Contracts.Licencias;

/// <summary>Licencia encontrada por el buscador público (como Licencias_Buscar: número, apellidos y nombre).</summary>
/// <param name="Licencia">Número de licencia.</param>
/// <param name="Numero">Número tal como se muestra («PS» delante en las de silla de ruedas).</param>
/// <param name="Nombre">Nombre.</param>
/// <param name="Apellido1">Primer apellido.</param>
/// <param name="Apellido2">Segundo apellido.</param>
public sealed record LicenciaEncontradaDto(int Licencia, string Numero, string? Nombre, string? Apellido1, string? Apellido2);

/// <summary>Resultado del buscador de licencias.</summary>
/// <param name="Licencias">Licencias encontradas, por apellidos y nombre (como mucho 50).</param>
/// <param name="HayMas">Si había más resultados de los que se devuelven: hay que afinar la búsqueda.</param>
public sealed record BusquedaLicenciasDto(IReadOnlyList<LicenciaEncontradaDto> Licencias, bool HayMas);
