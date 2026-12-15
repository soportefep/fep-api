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
/// FEP: la tramita su federación autonómica) o <c>sin-tarifa</c>.</param>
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

/// <summary>Licencia pedida (renovación de jugador), con el formulario de Redsys si se paga con tarjeta.</summary>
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

/// <summary>Cómo ha quedado el pago de una licencia tras volver de Redsys.</summary>
public sealed record PagoLicenciaHechoDto(string Tipo, int Licencia, int Anio, string Concepto, decimal Importe, bool Pagado);
