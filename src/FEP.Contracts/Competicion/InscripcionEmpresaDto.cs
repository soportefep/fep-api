namespace FEP.Contracts.Competicion;

/// <summary>
/// Formulario de inscripción de una empresa en un torneo de empresas (antes Empr_Equipos.asp): el torneo, si está abierto y
/// las dos modalidades (masculina por equipos de jugadores sueltos, femenina por parejas) con sus precios.
/// </summary>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Cierre">Fin de la inscripción (<c>FechaInscripcion</c>).</param>
/// <param name="Abierta">Si se puede inscribir ahora.</param>
/// <param name="PagoConTarjeta">Si se puede pagar con tarjeta (si no, solo transferencia con justificante).</param>
/// <param name="Iva">IVA que se suma al precio (0,21).</param>
/// <param name="Modalidades">Masculina (<c>M</c>) y femenina (<c>F</c>).</param>
/// <param name="Cuenta">Cuenta de la FEP para la transferencia (texto que se enseña).</param>
public sealed record FormularioEmpresaDto(
    int IdTorneo, string Torneo, DateTime? Cierre, bool Abierta, bool PagoConTarjeta, decimal Iva,
    IReadOnlyList<ModalidadEmpresaDto> Modalidades, string? Cuenta);

/// <summary>Modalidad de un torneo de empresas.</summary>
/// <param name="Genero"><c>M</c> (equipo de jugadores) o <c>F</c> (parejas).</param>
/// <param name="Nombre">«Masculina (equipos)» o «Femenina (parejas)».</param>
/// <param name="PorParejas">Si se inscribe por parejas.</param>
/// <param name="Minimo">Mínimo de jugadores (masculina) o de parejas (femenina).</param>
/// <param name="Maximo">Máximo de jugadores (masculina) o de parejas (femenina).</param>
/// <param name="PrecioBase">Precio fijo por equipo, sin IVA (150 € en masculina, 0 en femenina).</param>
/// <param name="PrecioPorUnidad">Precio por jugador (25 €) o por pareja (100 €), sin IVA.</param>
public sealed record ModalidadEmpresaDto(string Genero, string Nombre, bool PorParejas, int Minimo, int Maximo, decimal PrecioBase, decimal PrecioPorUnidad);

/// <summary>Inscripción de una empresa (antes Empr_Equipos_IntroPrevia, _IntroJug / Empr_Parejas_IntroJug e _Intro).</summary>
/// <param name="Empresa">Nombre de la empresa (será el nombre del equipo).</param>
/// <param name="Cif">CIF de la empresa.</param>
/// <param name="Domicilio">Domicilio de la empresa.</param>
/// <param name="Cp">Código postal.</param>
/// <param name="Localidad">Localidad.</param>
/// <param name="Responsable">Responsable o capitán.</param>
/// <param name="Email">Email del responsable: ahí llega el resguardo con el número de inscripción.</param>
/// <param name="Telefono">Teléfono del responsable.</param>
/// <param name="Genero"><c>M</c> o <c>F</c>.</param>
/// <param name="FormaPago"><c>P</c> tarjeta o <c>T</c> transferencia (con justificante).</param>
/// <param name="AceptaCondiciones">Que los jugadores son mayores de edad y acepta las condiciones y la privacidad.</param>
/// <param name="Jugadores">Los jugadores; en femenina, por parejas (<c>Pareja</c> 1, 2…, dos jugadoras cada una).</param>
public sealed record InscribirEmpresaDto(
    string? Empresa, string? Cif, string? Domicilio, string? Cp, string? Localidad, string? Responsable, string? Email,
    string? Telefono, string? Genero, string? FormaPago, bool AceptaCondiciones, IReadOnlyList<JugadorEmpresaDto>? Jugadores);

/// <summary>Jugador o jugadora de la empresa: con su número de licencia o, si no tiene, con sus datos.</summary>
/// <param name="Licencia">Número de licencia de jugador (si tiene); entonces el resto sale de su ficha.</param>
/// <param name="Dni">DNI o NIE (sin licencia).</param>
/// <param name="Nombre">Nombre (sin licencia).</param>
/// <param name="Apellido1">Primer apellido (sin licencia).</param>
/// <param name="Apellido2">Segundo apellido (sin licencia).</param>
/// <param name="FechaNacimiento">Fecha de nacimiento (sin licencia).</param>
/// <param name="Telefono">Teléfono (sin licencia).</param>
/// <param name="Email">Email (sin licencia).</param>
/// <param name="Talla">Talla de camiseta: S, M, L, XL o XXL.</param>
/// <param name="Vinculado">Si tiene vinculación laboral con la empresa.</param>
/// <param name="Publicidad">Si acepta recibir publicidad.</param>
/// <param name="Pareja">Solo femenina: número de pareja (1, 2…).</param>
/// <param name="Domicilio">Domicilio (sin licencia, opcional).</param>
/// <param name="Cp">Código postal (sin licencia, opcional).</param>
/// <param name="Localidad">Localidad (sin licencia, opcional).</param>
public sealed record JugadorEmpresaDto(
    int? Licencia, string? Dni, string? Nombre, string? Apellido1, string? Apellido2, DateOnly? FechaNacimiento,
    string? Telefono, string? Email, string? Talla, bool Vinculado, bool Publicidad, int? Pareja = null,
    string? Domicilio = null, string? Cp = null, string? Localidad = null);

/// <summary>Inscripción hecha.</summary>
/// <param name="IdEquipo">Equipo creado (<c>SFEP_Inscripciones_Equipos.IdEquipo</c>).</param>
/// <param name="IdAcceso">Acceso de la empresa (<c>SFEP_TorneosEquipos_Acesso.IdAcceso</c>), con el que se paga.</param>
/// <param name="Codigo">Número de inscripción, para modificar el equipo hasta el cierre.</param>
/// <param name="Empresa">Nombre del equipo.</param>
/// <param name="Jugadores">Cuántos jugadores (o parejas en femenina).</param>
/// <param name="Precio">Precio sin IVA.</param>
/// <param name="Importe">Importe con IVA.</param>
/// <param name="FormaPago"><c>P</c> o <c>T</c>.</param>
/// <param name="UrlPago">Dónde pagar con tarjeta (si es <c>P</c>).</param>
/// <param name="EmailEnviado">Si se ha mandado el resguardo por email.</param>
public sealed record InscripcionEmpresaHechaDto(
    int IdEquipo, int IdAcceso, string Codigo, string Empresa, int Jugadores, decimal Precio, decimal Importe, string FormaPago,
    string? UrlPago, bool EmailEnviado);
