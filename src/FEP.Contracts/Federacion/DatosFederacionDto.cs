namespace FEP.Contracts.Federacion;

// Ficha y estadísticas de una federación (Datos_Federacion.asp de la web antigua; docs/web-antigua/federacion.md).

/// <summary>Ficha de una federación (<c>GET /api/v1/federacion/federaciones/{id}</c>).</summary>
/// <param name="Id">Identificador: 0 = FEP, 1–99 = autonómicas.</param>
/// <param name="Nombre">Nombre oficial.</param>
/// <param name="Abreviatura">Abreviatura (p. ej. <c>MAD</c>).</param>
/// <param name="IdComunidad">Comunidad autónoma de la federación.</param>
/// <param name="Presidente">Presidente o presidenta.</param>
/// <param name="Direccion">Dirección postal (calle y número).</param>
/// <param name="CodigoPostal">Código postal.</param>
/// <param name="Localidad">Localidad.</param>
/// <param name="Telefonos">Teléfonos de contacto (sin vacíos).</param>
/// <param name="Email">Email de contacto.</param>
/// <param name="Web">Web, con esquema.</param>
/// <param name="BanderaUrl">Bandera o escudo.</param>
public sealed record FederacionDetalleDto(
    int Id,
    string Nombre,
    string? Abreviatura,
    int? IdComunidad,
    string? Presidente,
    string? Direccion,
    string? CodigoPostal,
    string? Localidad,
    IReadOnlyList<string> Telefonos,
    string? Email,
    string? Web,
    string? BanderaUrl);

/// <summary>Estadísticas del año de una federación (<c>GET /api/v1/federacion/federaciones/{id}/estadisticas</c>).</summary>
/// <param name="Anio">Año de las licencias (el actual).</param>
/// <param name="LicenciasJugador">Licencias de jugador tramitadas.</param>
/// <param name="Puesto">Puesto entre las federaciones por licencias de jugador; <c>null</c> para la FEP (0) o sin licencias.</param>
/// <param name="LicenciasTecnico">Licencias de técnico tramitadas.</param>
/// <param name="LicenciasArbitro">Licencias de juez-árbitro tramitadas y habilitadas por la FEP.</param>
/// <param name="Clubes">Clubes federados (afiliación renovada en el año).</param>
/// <param name="Genero">Licencias de jugador por género.</param>
/// <param name="Edades">Licencias de jugador por tramo de edad (años cumplidos en el año).</param>
/// <param name="Evolucion">Licencias de jugador por año: el histórico y el año actual.</param>
public sealed record EstadisticasFederacionDto(
    int Anio,
    int LicenciasJugador,
    int? Puesto,
    int LicenciasTecnico,
    int LicenciasArbitro,
    int Clubes,
    LicenciasPorGeneroDto Genero,
    LicenciasPorEdadDto Edades,
    IReadOnlyList<LicenciasAnioDto> Evolucion);

/// <summary>Licencias de jugador por género.</summary>
/// <param name="Masculino">Género <c>M</c>.</param>
/// <param name="Femenino">Género <c>F</c>.</param>
public sealed record LicenciasPorGeneroDto(int Masculino, int Femenino);

/// <summary>Licencias de jugador por tramo de edad (año de la licencia menos año de nacimiento).</summary>
/// <param name="Menores">Hasta 18.</param>
/// <param name="Sub23">De 19 a 23.</param>
/// <param name="Senior">De 24 a 39.</param>
/// <param name="Veteranos">Más de 39.</param>
public sealed record LicenciasPorEdadDto(int Menores, int Sub23, int Senior, int Veteranos);

/// <summary>Licencias de jugador de un año.</summary>
/// <param name="Anio">Año.</param>
/// <param name="Licencias">Número de licencias.</param>
public sealed record LicenciasAnioDto(int Anio, int Licencias);
