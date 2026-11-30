using System.Text.Json.Serialization;

namespace FEP.Contracts.Legacy;

// Respuestas de la fachada Legacy de licencias (lectura): MISMA forma que la API antigua (ver
// docs/api-antigua/licencias.md). Clave de estado «result», salvo el error de API_NumFEP_Cat («resultado»).

/// <summary>Objeto JSON vacío (<c>{}</c>) que la API antigua envía en algunos errores.</summary>
public sealed record ObjetoVacioLegacy;

/// <summary><c>/API/Produccion/Datos_Ficha</c> con un error («002», «001», «007»).</summary>
public sealed record FichaErrorLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("data")] IReadOnlyList<object> Data);

/// <summary><c>/API/Produccion/Datos_Ficha</c> correcto («100»).</summary>
public sealed record FichaLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("data")] FichaDatosLegacy Data);

/// <summary>
/// Ficha completa de una licencia, como hoy (decisión del 30/11/2026): CON DNI, fecha de nacimiento, domicilio, móvil,
/// email, nacionalidad, licencia de silla, tarjeta sanitaria (federación 14) y cuenta bancaria.
/// </summary>
public sealed record FichaDatosLegacy(
    [property: JsonPropertyName("licjugador")] int LicJugador,
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("apellido1")] string Apellido1,
    [property: JsonPropertyName("apellido2")] string Apellido2,
    [property: JsonPropertyName("tipolicencia")] string TipoLicencia,
    [property: JsonPropertyName("renovadojug")] string RenovadoJug,
    [property: JsonPropertyName("renovadorecreativa")] string RenovadoRecreativa,
    [property: JsonPropertyName("idclublicencia")] string IdClubLicencia,
    [property: JsonPropertyName("clublicencia")] string ClubLicencia,
    [property: JsonPropertyName("idclubnacional")] string IdClubNacional,
    [property: JsonPropertyName("clubnacional")] string ClubNacional,
    [property: JsonPropertyName("modificaclub")] string ModificaClub,
    [property: JsonPropertyName("federacion")] int? Federacion,
    [property: JsonPropertyName("dni")] string Dni,
    [property: JsonPropertyName("fechanac")] string FechaNac,
    [property: JsonPropertyName("genero")] string Genero,
    [property: JsonPropertyName("domicilio")] string Domicilio,
    [property: JsonPropertyName("localidad")] string Localidad,
    [property: JsonPropertyName("CP")] string CP,
    [property: JsonPropertyName("Provincia")] int? Provincia,
    [property: JsonPropertyName("Importe")] double? Importe,
    [property: JsonPropertyName("NumSIP"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NumSip,
    [property: JsonPropertyName("Ranking")] IReadOnlyList<RankingFichaLegacy> Ranking,
    [property: JsonPropertyName("NivelJuego")] double NivelJuego,
    [property: JsonPropertyName("Nacionalidad")] int? Nacionalidad,
    [property: JsonPropertyName("DobleNacionalidad")] int? DobleNacionalidad,
    [property: JsonPropertyName("LicenciaSilla")] bool LicenciaSilla,
    [property: JsonPropertyName("DatosPago")] DatosPagoLegacy DatosPago,
    [property: JsonPropertyName("Movil")] string Movil,
    [property: JsonPropertyName("Imagen")] string Imagen,
    [property: JsonPropertyName("Email")] string Email);

/// <summary>Ranking en la ficha.</summary>
public sealed record RankingFichaLegacy(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("posicion")] double? Posicion,
    [property: JsonPropertyName("puntos")] double? Puntos);

/// <summary>Cuenta bancaria de la ficha, como hoy (dato sensible: decisión del 30/11/2026).</summary>
public sealed record DatosPagoLegacy(
    [property: JsonPropertyName("Iban")] string Iban,
    [property: JsonPropertyName("Banco")] string Banco,
    [property: JsonPropertyName("Oficina")] string Oficina,
    [property: JsonPropertyName("DC")] string DC,
    [property: JsonPropertyName("NumeroCuenta")] string NumeroCuenta);

/// <summary><c>/API/Produccion/Info_Jugador</c> con un error (<c>"jugador": {}</c>).</summary>
public sealed record InfoJugadorErrorLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("jugador")] ObjetoVacioLegacy Jugador);

/// <summary><c>/API/Produccion/Info_Jugador</c> correcto («OK»).</summary>
public sealed record InfoJugadorLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("jugador")] JugadorInfoLegacy Jugador);

/// <summary>Datos básicos de una licencia: CON DNI, fecha de nacimiento y email, como hoy.</summary>
public sealed record JugadorInfoLegacy(
    [property: JsonPropertyName("numlicencia")] int NumLicencia,
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("apellido1")] string Apellido1,
    [property: JsonPropertyName("apellido2")] string Apellido2,
    [property: JsonPropertyName("DNI")] string Dni,
    [property: JsonPropertyName("Fechanac")] string FechaNac,
    [property: JsonPropertyName("Email")] string Email,
    [property: JsonPropertyName("Genero")] string Genero,
    [property: JsonPropertyName("Federacion")] string Federacion);

/// <summary><c>/API/Produccion/Jugadores</c> con un error («001», «002», «003»; <c>"Jugadores": {}</c>).</summary>
public sealed record JugadoresErrorLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Jugadores")] ObjetoVacioLegacy Jugadores);

/// <summary><c>/API/Produccion/Jugadores</c> correcto («100»).</summary>
public sealed record JugadoresLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("recordsTotal")] int RecordsTotal,
    [property: JsonPropertyName("Jugadores")] IReadOnlyList<JugadorListadoLegacy> Jugadores);

/// <summary>Persona del listado, como hoy: CON DNI, fecha de nacimiento, domicilio y email (pasados por <c>limpiar</c>).</summary>
public sealed record JugadorListadoLegacy(
    [property: JsonPropertyName("licjugador")] int LicJugador,
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("apellido1")] string Apellido1,
    [property: JsonPropertyName("apellido2")] string Apellido2,
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("renovadojug")] bool RenovadoJug,
    [property: JsonPropertyName("clubid")] string ClubId,
    [property: JsonPropertyName("federacion")] int? Federacion,
    [property: JsonPropertyName("dni")] string Dni,
    [property: JsonPropertyName("fechanac")] string FechaNac,
    [property: JsonPropertyName("genero")] string Genero,
    [property: JsonPropertyName("domicilio")] string Domicilio,
    [property: JsonPropertyName("localidad")] string Localidad,
    [property: JsonPropertyName("cp")] string CP,
    [property: JsonPropertyName("provincia")] string Provincia);

/// <summary><c>/API/Produccion/Precios_Licencias</c> (clave del importe: «Precio»).</summary>
public sealed record PreciosLicenciasLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Tarifas")] IReadOnlyList<TarifaPrecioLegacy> Tarifas);

/// <summary>Tarifa en <c>Precios_Licencias</c>.</summary>
public sealed record TarifaPrecioLegacy(
    [property: JsonPropertyName("Descripcion")] string Descripcion,
    [property: JsonPropertyName("Tipo")] string Tipo,
    [property: JsonPropertyName("AnoIni")] int? AnoIni,
    [property: JsonPropertyName("AnoFin")] int? AnoFin,
    [property: JsonPropertyName("Precio")] double? Precio);

/// <summary><c>/API/Produccion/Tarifas</c> (clave del importe: «Importe»).</summary>
public sealed record TarifasLicenciaLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Tarifas")] IReadOnlyList<TarifaImporteLegacy> Tarifas);

/// <summary>Tarifa en <c>Tarifas</c>.</summary>
public sealed record TarifaImporteLegacy(
    [property: JsonPropertyName("Descripcion")] string Descripcion,
    [property: JsonPropertyName("Tipo")] string Tipo,
    [property: JsonPropertyName("AnoIni")] int? AnoIni,
    [property: JsonPropertyName("AnoFin")] int? AnoFin,
    [property: JsonPropertyName("Importe")] double? Importe);

/// <summary><c>/API/Produccion/API_NumFEP_Cat</c> con credenciales malas (clave «resultado»).</summary>
public sealed record NumerosFepErrorLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("data")] IReadOnlyList<object> Data);

/// <summary>Elemento del array (sin estado) de <c>API_NumFEP_Cat</c>.</summary>
public sealed record NumeroFepLegacy(
    [property: JsonPropertyName("numCat")] long? NumCat,
    [property: JsonPropertyName("numFEP")] int NumFep,
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("apellido1")] string Apellido1,
    [property: JsonPropertyName("apellido2")] string Apellido2);

/// <summary><c>/API/Produccion/usuarioRegistrado</c>: <c>exists</c> es TEXTO («true»/«false»), como hoy.</summary>
public sealed record UsuarioRegistradoLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("exists")] string Exists);
