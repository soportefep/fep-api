namespace FEP.Contracts.Licencias;

/// <summary>Acceso a la renovación de la licencia de jugador: número de licencia y clave personal (la de «Solicita tu clave»).</summary>
/// <param name="Licencia">Licencia de jugador (<c>LicenciaJugador</c>).</param>
/// <param name="Clave">Clave personal (<c>SFEP_Fichas.ClaveMod</c>); solo se compara en la BD.</param>
public sealed record AccesoLicenciaDto(int? Licencia, string? Clave);

/// <summary>La licencia de jugador y si se puede renovar aquí (antes Licencias_TuLicenciaOk.asp).</summary>
/// <param name="Licencia">Licencia de jugador.</param>
/// <param name="Nombre">Nombre y apellidos.</param>
/// <param name="Anio">Temporada que se renueva.</param>
/// <param name="UltimoAnio">Última temporada con licencia.</param>
/// <param name="Federacion">Federación de la licencia.</param>
/// <param name="Categoria">Categoría de la tarifa (<c>SFEP_TarifasLicencia.Texto</c>).</param>
/// <param name="Precio">Euros; <c>null</c> si no hay tarifa.</param>
/// <param name="Estado"><c>renovable</c>, <c>renovada</c> (tramitada o pagada este año), <c>federacion</c> (la gestiona su
/// federación territorial) o <c>sin-tarifa</c>.</param>
/// <param name="PagoConTarjeta">Se puede pagar con tarjeta (pasarela configurada).</param>
/// <param name="Cuenta">Cuenta de la FEP para la transferencia.</param>
public sealed record LicenciaRenovableDto(
    int Licencia, string Nombre, int Anio, int? UltimoAnio, string? Federacion, string? Categoria, decimal? Precio, string Estado,
    bool PagoConTarjeta, string? Cuenta);

/// <summary>Renovación de la licencia de jugador (multipart: <c>datos</c> en JSON y, con transferencia, <c>justificante</c>).</summary>
/// <param name="Licencia">Licencia de jugador.</param>
/// <param name="Clave">Clave personal.</param>
/// <param name="FormaPago"><c>P</c> (tarjeta) o <c>T</c> (transferencia con justificante).</param>
public sealed record RenovarLicenciaDto(int? Licencia, string? Clave, string? FormaPago);

/// <summary>Licencia pedida (renovación de jugador o licencia de silla), con el formulario de Redsys si se paga con tarjeta.</summary>
/// <param name="Tipo"><c>jugador</c> o <c>silla</c>.</param>
/// <param name="Licencia">Número de licencia (en silla, sin el «SR»).</param>
/// <param name="Anio">Temporada.</param>
/// <param name="Nombre">Nombre y apellidos.</param>
/// <param name="Concepto">Lo que se paga.</param>
/// <param name="Importe">Euros.</param>
/// <param name="FormaPago"><c>P</c> o <c>T</c>.</param>
/// <param name="Pago">Formulario de Redsys (solo con tarjeta).</param>
/// <param name="Nueva">Licencia nueva (alta), no renovación.</param>
public sealed record LicenciaPedidaDto(
    string Tipo, int Licencia, int Anio, string Nombre, string Concepto, decimal Importe, string FormaPago,
    FEP.Contracts.Competicion.PagoRedsysDto? Pago, bool Nueva = false);

/// <summary>Formulario de la licencia de pádel en silla (antes Licencias_Intro.asp con Tipo S).</summary>
/// <param name="Anio">Temporada.</param>
/// <param name="Disponible">Se puede pedir aquí (pasarela configurada).</param>
/// <param name="Tarifas">Tarifas de silla de la temporada.</param>
public sealed record FormularioSillaDto(int Anio, bool Disponible, IReadOnlyList<TarifaSillaDto> Tarifas);

/// <summary>Tarifa de la licencia de silla (<c>SFEP_TarifasLicencia</c>, federación 0, tipo S).</summary>
public sealed record TarifaSillaDto(string Texto, int? AnoInicial, int? AnoFinal, decimal Precio);

/// <summary>Alta o renovación de la licencia de pádel en silla, pagada con tarjeta.</summary>
/// <param name="Dni">DNI o NIE.</param>
/// <param name="Nombre">Nombre.</param>
/// <param name="Apellido1">Primer apellido.</param>
/// <param name="Apellido2">Segundo apellido.</param>
/// <param name="Genero"><c>M</c> o <c>F</c>.</param>
/// <param name="FechaNacimiento">Fecha de nacimiento.</param>
/// <param name="Comunidad">Comunidad autónoma (<c>SFEP_Comunidades.IdComunidad</c>).</param>
/// <param name="Provincia">Provincia (<c>SFEP_Provincias.IdProvincia</c>).</param>
/// <param name="Domicilio">Domicilio.</param>
/// <param name="Localidad">Localidad.</param>
/// <param name="Cp">Código postal.</param>
/// <param name="Telefono">Teléfono.</param>
/// <param name="Email">Email.</param>
/// <param name="Funcionalidad">Clase funcional, de 1 a 4.</param>
/// <param name="Nacionalidad">País (<c>SFEP_Paises.IdPais</c>; 71 es España).</param>
/// <param name="Residente">Reside en España (para los no comunitarios).</param>
/// <param name="AceptaCondiciones">Acepta las condiciones de la licencia y la política de privacidad.</param>
public sealed record LicenciaSillaDto(
    string? Dni, string? Nombre, string? Apellido1, string? Apellido2, string? Genero, DateOnly? FechaNacimiento,
    int? Nacionalidad, int? Comunidad, int? Provincia, string? Domicilio, string? Localidad, string? Cp, string? Telefono,
    string? Email, int? Funcionalidad, bool Residente, bool AceptaCondiciones);

/// <summary>Cómo ha quedado el pago de una licencia tras volver de Redsys.</summary>
public sealed record PagoLicenciaHechoDto(string Tipo, int Licencia, int Anio, string Concepto, decimal Importe, bool Pagado);
