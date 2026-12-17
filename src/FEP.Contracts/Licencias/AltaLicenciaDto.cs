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
/// <param name="Estado"><c>renovable</c>, <c>renovada</c> (tramitada o pagada este año), <c>federacion</c> (no la lleva la
/// FEP: la tramita su federación autonómica), <c>sin-tarifa</c> o <c>precio-pendiente</c> (aún no hay precio oficial).</param>
/// <param name="PagoConTarjeta">Se puede pagar con tarjeta (pasarela configurada).</param>
/// <param name="Cuenta">Cuenta de la FEP para la transferencia.</param>
/// <param name="Mensaje">Con <c>federacion</c>, quién tramita la licencia.</param>
public sealed record LicenciaRenovableDto(
    int Licencia, string Nombre, int Anio, int? UltimoAnio, string? Federacion, string? Categoria, decimal? Precio, string Estado,
    bool PagoConTarjeta, string? Cuenta, string? Mensaje = null);

/// <summary>Renovación de la licencia de jugador (multipart: <c>datos</c> en JSON y, con transferencia, <c>justificante</c>).</summary>
/// <param name="Licencia">Licencia de jugador.</param>
/// <param name="Clave">Clave personal.</param>
/// <param name="FormaPago"><c>P</c> (tarjeta) o <c>T</c> (transferencia con justificante).</param>
public sealed record RenovarLicenciaDto(int? Licencia, string? Clave, string? FormaPago);

/// <summary>Licencia pedida (alta o renovación de jugador), con el formulario de Redsys si se paga con tarjeta.</summary>
/// <param name="Tipo"><c>jugador</c>.</param>
/// <param name="Licencia">Número de licencia.</param>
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

/// <summary>Formulario de alta de la licencia de jugador de La Rioja.</summary>
/// <param name="Anio">Temporada.</param>
/// <param name="Disponible">Se puede pedir ya aquí: ha empezado el plazo, hay tarifas, clubes y cómo pagar.</param>
/// <param name="PagoConTarjeta">Se puede pagar con tarjeta (pasarela configurada).</param>
/// <param name="Cuenta">Cuenta de la FEP para la transferencia; <c>null</c> si no se puede pagar así.</param>
/// <param name="Tarifas">Tarifas por año de nacimiento.</param>
/// <param name="Clubes">Clubes renovados en los que se puede sacar.</param>
/// <param name="PrecioPendiente">Aún no hay precio oficial: las tarifas van vacías y no se puede pedir.</param>
public sealed record FormularioAltaLicenciaDto(
    int Anio, bool Disponible, bool PagoConTarjeta, string? Cuenta, IReadOnlyList<TarifaAltaDto> Tarifas, IReadOnlyList<ClubAltaDto> Clubes,
    bool PrecioPendiente);

/// <summary>Tarifa de la licencia por año de nacimiento (<c>SFEP_TarifasLicencia</c>).</summary>
public sealed record TarifaAltaDto(string Texto, int? AnoInicial, int? AnoFinal, decimal Precio);

/// <summary>Club del alta de una licencia.</summary>
public sealed record ClubAltaDto(string IdClub, string Nombre, string? Localidad);

/// <summary>Alta de la licencia de jugador (multipart: <c>datos</c> en JSON y, con transferencia, <c>justificante</c>).</summary>
/// <param name="Dni">DNI, NIE o pasaporte; puede faltar en menores de 14 años.</param>
/// <param name="Nombre">Nombre.</param>
/// <param name="Apellido1">Primer apellido.</param>
/// <param name="Apellido2">Segundo apellido.</param>
/// <param name="Genero"><c>M</c> o <c>F</c>.</param>
/// <param name="FechaNacimiento">Fecha de nacimiento.</param>
/// <param name="Nacionalidad">País (<c>SFEP_Paises.IdPais</c>; 71 es España).</param>
/// <param name="SegundaNacionalidad">Otra nacionalidad, si la tiene.</param>
/// <param name="Residente">Reside en España (solo si no es español/a).</param>
/// <param name="ResidenciaPermanente">Tiene la residencia permanente (solo si no es español/a).</param>
/// <param name="IdClub">Club de la licencia, de los del formulario.</param>
/// <param name="Domicilio">Domicilio, en La Rioja.</param>
/// <param name="Localidad">Localidad.</param>
/// <param name="Cp">Código postal de La Rioja.</param>
/// <param name="Telefono">Teléfono.</param>
/// <param name="Email">Email.</param>
/// <param name="Tutor">Menores: nombre y apellidos del padre, la madre o el tutor/a legal.</param>
/// <param name="DniTutor">Menores: su DNI.</param>
/// <param name="AutorizaTutor">Menores: autoriza la licencia y el tratamiento de los datos.</param>
/// <param name="FormaPago"><c>P</c> (tarjeta) o <c>T</c> (transferencia con justificante).</param>
/// <param name="AceptaCondiciones">Acepta las condiciones de la licencia y la política de privacidad.</param>
public sealed record AltaLicenciaJugadorDto(
    string? Dni, string? Nombre, string? Apellido1, string? Apellido2, string? Genero, DateOnly? FechaNacimiento, int? Nacionalidad,
    int? SegundaNacionalidad, bool Residente, bool ResidenciaPermanente, string? IdClub, string? Domicilio, string? Localidad, string? Cp,
    string? Telefono, string? Email, string? Tutor, string? DniTutor, bool AutorizaTutor, string? FormaPago, bool AceptaCondiciones);

/// <summary>Cómo ha quedado el pago de una licencia (<c>jugador</c> o <c>silla</c>) o de un <c>club</c> tras volver de Redsys.</summary>
public sealed record PagoLicenciaHechoDto(string Tipo, int Licencia, int Anio, string Concepto, decimal Importe, bool Pagado);
