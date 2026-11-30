namespace FEP.Contracts.Clubes;

/// <summary>Club en los listados (<c>GET /api/v1/clubes</c>).</summary>
/// <param name="IdClub">Código del club (con ceros a la izquierda).</param>
/// <param name="Nombre">Nombre del club.</param>
/// <param name="IdProvincia">Provincia.</param>
/// <param name="Provincia">Nombre de la provincia.</param>
/// <param name="Localidad">Localidad.</param>
/// <param name="Direccion">Dirección.</param>
/// <param name="CodigoPostal">Código postal.</param>
/// <param name="Telefono">Teléfono de contacto.</param>
/// <param name="Email">Email de contacto.</param>
/// <param name="Web">Web del club.</param>
/// <param name="Latitud">Latitud (grados decimales).</param>
/// <param name="Longitud">Longitud (grados decimales).</param>
/// <param name="Renovado">Tiene renovada la afiliación del año en curso.</param>
public sealed record ClubResumenDto(
    string IdClub, string Nombre, int? IdProvincia, string? Provincia, string? Localidad, string? Direccion,
    string? CodigoPostal, string? Telefono, string? Email, string? Web, decimal? Latitud, decimal? Longitud, bool Renovado);

/// <summary>Club cercano a un punto (<c>GET /api/v1/clubes/cercanos</c>).</summary>
/// <param name="Club">Datos del club.</param>
/// <param name="DistanciaKm">Distancia al punto, en km con un decimal.</param>
public sealed record ClubCercanoDto(ClubResumenDto Club, decimal DistanciaKm);

/// <summary>Tipo de pista y número de pistas de ese tipo.</summary>
/// <param name="Tipo">Tipo de pista.</param>
/// <param name="Pistas">Número de pistas.</param>
public sealed record InstalacionDto(string Tipo, int Pistas);

/// <summary>Servicios que ofrece el club.</summary>
public sealed record ServiciosClubDto(bool Escuela, bool Tpv, bool ReservaWeb, bool ReservaSms, bool ReservaTelefono, bool OrganizaPartidos);

/// <summary>Ficha de un club (<c>GET /api/v1/clubes/{id}</c>).</summary>
/// <param name="IdClub">Código del club.</param>
/// <param name="Nombre">Nombre.</param>
/// <param name="IdProvincia">Provincia.</param>
/// <param name="Provincia">Nombre de la provincia.</param>
/// <param name="Localidad">Localidad.</param>
/// <param name="Direccion">Dirección.</param>
/// <param name="CodigoPostal">Código postal.</param>
/// <param name="Telefonos">Teléfonos de contacto.</param>
/// <param name="Emails">Emails de contacto (el general y, si es distinto, el de facturación).</param>
/// <param name="Web">Web.</param>
/// <param name="Latitud">Latitud.</param>
/// <param name="Longitud">Longitud.</param>
/// <param name="Instalaciones">Pistas por tipo (solo los tipos con alguna pista).</param>
/// <param name="Servicios">Servicios del club.</param>
/// <param name="Imagenes">URLs de las fotos del club.</param>
/// <param name="LogoUrl">URL del logotipo, si tiene.</param>
public sealed record ClubDetalleDto(
    string IdClub, string Nombre, int? IdProvincia, string? Provincia, string? Localidad, string? Direccion,
    string? CodigoPostal, IReadOnlyList<string> Telefonos, IReadOnlyList<string> Emails, string? Web,
    decimal? Latitud, decimal? Longitud, IReadOnlyList<InstalacionDto> Instalaciones, ServiciosClubDto Servicios,
    IReadOnlyList<string> Imagenes, string? LogoUrl);
