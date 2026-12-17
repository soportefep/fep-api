using FEP.Contracts.Competicion;

namespace FEP.Contracts.Licencias;

/// <summary>Formulario de alta y renovación de los clubes de La Rioja.</summary>
/// <param name="Anio">Temporada.</param>
/// <param name="Disponible">Se puede pedir y pagar ya aquí.</param>
/// <param name="Precio">Euros por club y temporada, igual para el alta y la renovación.</param>
/// <param name="Clubes">Clubes de La Rioja que constan en la federación.</param>
public sealed record FormularioClubDto(int Anio, bool Disponible, decimal Precio, IReadOnlyList<ClubAfiliadoDto> Clubes);

/// <summary>Club de La Rioja.</summary>
/// <param name="IdClub">Código del club.</param>
/// <param name="Nombre">Nombre.</param>
/// <param name="Localidad">Localidad.</param>
/// <param name="AlDia">Ya está pagado o renovado esta temporada.</param>
public sealed record ClubAfiliadoDto(string IdClub, string Nombre, string? Localidad, bool AlDia);

/// <summary>Renovación de un club. No cambia los datos del club: el contacto es para la FEP.</summary>
/// <param name="IdClub">Código del club.</param>
/// <param name="Contacto">Quién lo pide.</param>
/// <param name="Telefono">Su teléfono.</param>
/// <param name="Email">Su email.</param>
/// <param name="AceptaCondiciones">Acepta las condiciones.</param>
public sealed record RenovarClubDto(string? IdClub, string? Contacto, string? Telefono, string? Email, bool AceptaCondiciones);

/// <summary>Alta de un club que no consta en la federación.</summary>
/// <param name="Nombre">Nombre del club.</param>
/// <param name="Cif">CIF o NIF.</param>
/// <param name="Presidente">Presidente/a o responsable legal.</param>
/// <param name="Contacto">Persona de contacto.</param>
/// <param name="Direccion">Dirección.</param>
/// <param name="Localidad">Localidad.</param>
/// <param name="Cp">Código postal de La Rioja.</param>
/// <param name="Telefono">Teléfono.</param>
/// <param name="Email">Email.</param>
/// <param name="Web">Web, si tiene.</param>
/// <param name="CristalCubiertas">Pistas de cristal cubiertas.</param>
/// <param name="CristalDescubiertas">Pistas de cristal descubiertas.</param>
/// <param name="MuroCubiertas">Pistas de muro cubiertas.</param>
/// <param name="MuroDescubiertas">Pistas de muro descubiertas.</param>
/// <param name="Individuales">Pistas individuales.</param>
/// <param name="AceptaCondiciones">Acepta las condiciones.</param>
public sealed record AltaClubDto(
    string? Nombre, string? Cif, string? Presidente, string? Contacto, string? Direccion, string? Localidad, string? Cp, string? Telefono,
    string? Email, string? Web, int? CristalCubiertas, int? CristalDescubiertas, int? MuroCubiertas, int? MuroDescubiertas, int? Individuales,
    bool AceptaCondiciones);

/// <summary>Alta o renovación guardada, pendiente de pago.</summary>
/// <param name="IdClub">Código del club.</param>
/// <param name="Anio">Temporada.</param>
/// <param name="Nombre">Nombre del club.</param>
/// <param name="Importe">Euros.</param>
/// <param name="Nuevo">Es un alta.</param>
/// <param name="Pago">Formulario de Redsys.</param>
public sealed record ClubPedidoDto(string IdClub, int Anio, string Nombre, decimal Importe, bool Nuevo, PagoRedsysDto Pago);
