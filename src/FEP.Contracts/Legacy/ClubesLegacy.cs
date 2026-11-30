using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace FEP.Contracts.Legacy;

// Respuestas de la fachada Legacy de clubes: MISMA forma que la API antigua (ver docs/api-antigua/clubes.md).

/// <summary><c>/API/Produccion/Clubes_Fed</c>. <c>recordsTotal</c> (texto) solo aparece con el estado 100.</summary>
public sealed record ClubesFedLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("recordsTotal"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RecordsTotal,
    [property: JsonPropertyName("Clubes")] IReadOnlyList<ClubFedLegacy> Clubes);

/// <summary>Club en <c>Clubes_Fed</c> (todo texto).</summary>
public sealed record ClubFedLegacy(
    [property: JsonPropertyName("Idclub")] string Idclub,
    [property: JsonPropertyName("Nombre")] string Nombre,
    [property: JsonPropertyName("Provincia")] string Provincia,
    [property: JsonPropertyName("Localidad")] string Localidad,
    [property: JsonPropertyName("Direccion")] string Direccion,
    [property: JsonPropertyName("Email")] string Email,
    [property: JsonPropertyName("CP")] string CP,
    [property: JsonPropertyName("Latitud")] string Latitud,
    [property: JsonPropertyName("Longitud")] string Longitud,
    [property: JsonPropertyName("Telefono")] string Telefono,
    [property: JsonPropertyName("Web")] string Web,
    [property: JsonPropertyName("Renovado")] string Renovado);

/// <summary><c>/API/Produccion/Clubes_Listado</c> (con éxito, <c>resultado</c> va vacío, como hoy).</summary>
public sealed record ClubesListadoLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Clubes")] IReadOnlyList<ClubListadoLegacy> Clubes);

/// <summary>Club en <c>Clubes_Listado</c> (<c>Provincia</c> es el número de provincia, en texto).</summary>
public sealed record ClubListadoLegacy(
    [property: JsonPropertyName("Idclub")] string Idclub,
    [property: JsonPropertyName("Nombre")] string Nombre,
    [property: JsonPropertyName("Provincia")] string Provincia,
    [property: JsonPropertyName("Localidad")] string Localidad,
    [property: JsonPropertyName("Direccion")] string Direccion,
    [property: JsonPropertyName("Email")] string Email,
    [property: JsonPropertyName("CP")] string CP,
    [property: JsonPropertyName("Telefono")] string Telefono,
    [property: JsonPropertyName("Web")] string Web,
    [property: JsonPropertyName("Renovado")] string Renovado);

/// <summary><c>/API/Produccion/Clubes_Cercanos</c>.</summary>
public sealed record ClubesCercanosLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("data")] IReadOnlyList<ClubCercanoLegacy> Data);

/// <summary>Club en <c>Clubes_Cercanos</c>; <c>Distancia</c> es un número con un decimal.</summary>
public sealed record ClubCercanoLegacy(
    [property: JsonPropertyName("Idclub")] string Idclub,
    [property: JsonPropertyName("Nombre")] string Nombre,
    [property: JsonPropertyName("Provincia")] string Provincia,
    [property: JsonPropertyName("Localidad")] string Localidad,
    [property: JsonPropertyName("CP")] string CP,
    [property: JsonPropertyName("Latitud")] string Latitud,
    [property: JsonPropertyName("Longitud")] string Longitud,
    [property: JsonPropertyName("Distancia")] decimal Distancia,
    [property: JsonPropertyName("Direccion")] string Direccion,
    [property: JsonPropertyName("Telefono")] string Telefono,
    [property: JsonPropertyName("Web")] string Web);

/// <summary><c>/API/Produccion/Clubes_Localidades</c>.</summary>
public sealed record LocalidadesLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Localidades")] IReadOnlyList<LocalidadLegacy> Localidades);

/// <summary>Localidad en <c>Clubes_Localidades</c>.</summary>
public sealed record LocalidadLegacy([property: JsonPropertyName("localidad")] string Localidad);

/// <summary>
/// <c>/API/Produccion/Datos_Club</c>. <c>Club</c> es un objeto (<see cref="ClubDatosLegacy"/>) con el estado 100 y un
/// array vacío en los demás, como en la API antigua.
/// </summary>
public sealed record DatosClubLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Club")] object Club);

/// <summary>Ficha del club en <c>Datos_Club</c>. Latitud y longitud son números (el texto de la BD tal cual).</summary>
public sealed record ClubDatosLegacy(
    [property: JsonPropertyName("Idclub")] string Idclub,
    [property: JsonPropertyName("Nombre")] string Nombre,
    [property: JsonPropertyName("Direccion")] string Direccion,
    [property: JsonPropertyName("Provincia")] string Provincia,
    [property: JsonPropertyName("Localidad")] string Localidad,
    [property: JsonPropertyName("CP")] string CP,
    [property: JsonPropertyName("Longitud")] JsonNode Longitud,
    [property: JsonPropertyName("Latitud")] JsonNode Latitud,
    [property: JsonPropertyName("Telefono1")] string Telefono1,
    [property: JsonPropertyName("Telefono2")] string Telefono2,
    [property: JsonPropertyName("Web")] string Web,
    [property: JsonPropertyName("Email1")] string Email1,
    [property: JsonPropertyName("Email2")] string Email2,
    [property: JsonPropertyName("Instalaciones")] IReadOnlyList<InstalacionLegacy> Instalaciones,
    [property: JsonPropertyName("Escuela")] bool Escuela,
    [property: JsonPropertyName("TPV")] bool Tpv,
    [property: JsonPropertyName("ReservaWeb")] bool ReservaWeb,
    [property: JsonPropertyName("ReservaSMS")] bool ReservaSms,
    [property: JsonPropertyName("ReservaTelefono")] bool ReservaTelefono,
    [property: JsonPropertyName("OrganizanPartidos")] bool OrganizanPartidos,
    [property: JsonPropertyName("Imagenes")] IReadOnlyList<string> Imagenes,
    [property: JsonPropertyName("Logo")] string Logo);

/// <summary>Instalación en <c>Datos_Club</c>.</summary>
public sealed record InstalacionLegacy(
    [property: JsonPropertyName("titulo")] string Titulo,
    [property: JsonPropertyName("cantidad")] int? Cantidad);
