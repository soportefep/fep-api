using System.Text.Json.Serialization;

namespace FEP.Contracts.Legacy;

// Respuestas de la fachada Legacy de ligas por equipos: MISMA forma que la API antigua (ver docs/api-antigua/ligas.md).
// La clave de estado es «resultado» en todas.

/// <summary><c>/API/Produccion/Ligas_Listado</c>: equipos de un grupo.</summary>
public sealed record EquiposGrupoLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Equipos")] IReadOnlyList<EquipoGrupoLegacy> Equipos);

/// <summary>Equipo en <c>Ligas_Listado</c>.</summary>
public sealed record EquipoGrupoLegacy(
    [property: JsonPropertyName("idequipo")] int IdEquipo,
    [property: JsonPropertyName("idclub")] string IdClub,
    [property: JsonPropertyName("nombreequipo")] string NombreEquipo,
    [property: JsonPropertyName("aceptado")] string Aceptado);

/// <summary><c>/API/Produccion/Ligas_Info</c>.</summary>
public sealed record InfoLigaLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("info")] string Info);

/// <summary><c>/API/Produccion/Ligas_Categorias</c> con un error (la clave es «Calendario», como hoy).</summary>
public sealed record GruposLigaErrorLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Calendario")] IReadOnlyList<object> Calendario);

/// <summary><c>/API/Produccion/Ligas_Categorias</c> correcto.</summary>
public sealed record GruposLigaLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Grupos")] IReadOnlyList<GrupoLigaLegacy> Grupos);

/// <summary>
/// Grupo en <c>Ligas_Categorias</c>. <c>Fase</c> y <c>TipoLiga</c> solo salen para el integrador configurado en
/// <c>Legacy:OrgIdGruposConFase</c> (en el ASP, un <c>Org_id</c> escrito en el código).
/// </summary>
public sealed record GrupoLigaLegacy(
    [property: JsonPropertyName("Fase"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Fase,
    [property: JsonPropertyName("TipoLiga"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TipoLiga,
    [property: JsonPropertyName("Genero")] string Genero,
    [property: JsonPropertyName("Idgrupo")] int IdGrupo,
    [property: JsonPropertyName("Grupo")] string Grupo);

/// <summary><c>/API/Produccion/Ligas_Clasificacion</c>.</summary>
public sealed record ClasificacionLigaLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Liga")] string Liga,
    [property: JsonPropertyName("Clasificacion")] IReadOnlyList<PuestoLigaLegacy> Clasificacion);

/// <summary>Puesto en <c>Ligas_Clasificacion</c>. <c>JornadasJugadas</c> = ganadas + perdidas (sin empates, como hoy).</summary>
public sealed record PuestoLigaLegacy(
    [property: JsonPropertyName("Posicion")] int? Posicion,
    [property: JsonPropertyName("idEquipo")] int? IdEquipo,
    [property: JsonPropertyName("Equipo")] string Equipo,
    [property: JsonPropertyName("JornadasJugadas")] double? JornadasJugadas,
    [property: JsonPropertyName("Puntos")] double? Puntos,
    [property: JsonPropertyName("JornadasGanadas")] double? JornadasGanadas,
    [property: JsonPropertyName("JornadasPerdidas")] double? JornadasPerdidas,
    [property: JsonPropertyName("PartidosGanados")] double? PartidosGanados,
    [property: JsonPropertyName("PartidosPerdidos")] double? PartidosPerdidos,
    [property: JsonPropertyName("SetsGanados")] double? SetsGanados,
    [property: JsonPropertyName("SetsPerdidos")] double? SetsPerdidos,
    [property: JsonPropertyName("JuegosGanados")] double? JuegosGanados,
    [property: JsonPropertyName("JuegosPerdidos")] double? JuegosPerdidos);

/// <summary><c>/API/Produccion/Ligas_DetalleEquipo</c> con un error.</summary>
public sealed record EquipoLigaErrorLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Equipo")] IReadOnlyList<object> Equipo);

/// <summary><c>/API/Produccion/Ligas_DetalleEquipo</c> correcto.</summary>
public sealed record DetalleEquipoLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Datos")] DatosEquipoPublicoLegacy Datos,
    [property: JsonPropertyName("Equipo")] IReadOnlyList<JugadorEquipoLegacy> Equipo);

/// <summary>Datos públicos de un equipo.</summary>
public sealed record DatosEquipoPublicoLegacy(
    [property: JsonPropertyName("NombreEquipo")] string NombreEquipo,
    [property: JsonPropertyName("Grupo")] string Grupo,
    [property: JsonPropertyName("Capitan")] string Capitan);

/// <summary>Jugador de un equipo (<c>Puntos</c> es texto, como hoy).</summary>
public sealed record JugadorEquipoLegacy(
    [property: JsonPropertyName("Num")] int Num,
    [property: JsonPropertyName("Licencia")] int? Licencia,
    [property: JsonPropertyName("Nombre")] string Nombre,
    [property: JsonPropertyName("Apellido1")] string Apellido1,
    [property: JsonPropertyName("Apellido2")] string Apellido2,
    [property: JsonPropertyName("Puntos")] string Puntos);

/// <summary><c>/API/Produccion/Ligas_Documentos</c>.</summary>
public sealed record DocumentosLigaLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Documentos")] IReadOnlyList<DocumentoLigaLegacy> Documentos);

/// <summary>Documento de una liga.</summary>
public sealed record DocumentoLigaLegacy(
    [property: JsonPropertyName("icono")] string Icono,
    [property: JsonPropertyName("LinkArchivo")] string LinkArchivo,
    [property: JsonPropertyName("Descripcion")] string Descripcion);

/// <summary><c>/API/Produccion/Equipos_Listado</c> correcto.</summary>
public sealed record EquiposTorneoLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Equipos")] IReadOnlyList<EquipoTorneoLegacy> Equipos);

/// <summary>
/// Equipo en <c>Equipos_Listado</c> CON el teléfono y el email del capitán, como hoy (decisión pendiente).
/// <c>Fechainscripcion</c> es el <c>IdEquipo</c> leído como fecha (error del ASP que se reproduce).
/// </summary>
public sealed record EquipoTorneoLegacy(
    [property: JsonPropertyName("Genero")] string Genero,
    [property: JsonPropertyName("Fechainscripcion")] string FechaInscripcion,
    [property: JsonPropertyName("idequipo")] int IdEquipo,
    [property: JsonPropertyName("NombreEquipo")] string NombreEquipo,
    [property: JsonPropertyName("Capitan")] string Capitan,
    [property: JsonPropertyName("Telefono")] string Telefono,
    [property: JsonPropertyName("Email")] string Email,
    [property: JsonPropertyName("Puntos")] double? Puntos,
    [property: JsonPropertyName("Jugadores")] IReadOnlyList<JugadorContactoLegacy> Jugadores);

/// <summary>Jugador en <c>Equipos_Listado</c> CON DNI, teléfono y email, como hoy (decisión pendiente).</summary>
public sealed record JugadorContactoLegacy(
    [property: JsonPropertyName("Num")] int Num,
    [property: JsonPropertyName("Licencia")] int? Licencia,
    [property: JsonPropertyName("Nombre")] string Nombre,
    [property: JsonPropertyName("Apellido1")] string Apellido1,
    [property: JsonPropertyName("Apellido2")] string Apellido2,
    [property: JsonPropertyName("DNI")] string Dni,
    [property: JsonPropertyName("Telefono_Jug")] string TelefonoJug,
    [property: JsonPropertyName("Email_Jug")] string EmailJug,
    [property: JsonPropertyName("Puntos_Jug")] double? PuntosJug);

/// <summary><c>/API/Produccion/Ligas_DatosEquipo</c> correcto.</summary>
public sealed record DatosEquipoLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Datos")] DatosEquipoPrivadoLegacy Datos,
    [property: JsonPropertyName("Equipo")] IReadOnlyList<JugadorEquipoCategoriaLegacy> Equipo);

/// <summary>
/// Ficha completa de un equipo CON el teléfono y el email del capitán y la CLAVE del equipo, como hoy (decisión del
/// 30/11/2026: se mantiene en la fachada; la cara nueva no la devuelve nunca).
/// </summary>
public sealed record DatosEquipoPrivadoLegacy(
    [property: JsonPropertyName("NombreEquipo")] string NombreEquipo,
    [property: JsonPropertyName("Grupo")] string Grupo,
    [property: JsonPropertyName("Capitan")] string Capitan,
    [property: JsonPropertyName("Telefono")] string Telefono,
    [property: JsonPropertyName("Email")] string Email,
    [property: JsonPropertyName("Clave")] string Clave,
    [property: JsonPropertyName("Obs")] string Obs,
    [property: JsonPropertyName("NumJugMin")] int? NumJugMin,
    [property: JsonPropertyName("NumJugMax")] int? NumJugMax,
    [property: JsonPropertyName("NumJugInscritos")] int NumJugInscritos);

/// <summary>Jugador en <c>Ligas_DatosEquipo</c> (con su categoría; <c>Puntos</c> es texto).</summary>
public sealed record JugadorEquipoCategoriaLegacy(
    [property: JsonPropertyName("Num")] int Num,
    [property: JsonPropertyName("Licencia")] int? Licencia,
    [property: JsonPropertyName("Nombre")] string Nombre,
    [property: JsonPropertyName("Apellido1")] string Apellido1,
    [property: JsonPropertyName("Apellido2")] string Apellido2,
    [property: JsonPropertyName("Categoria")] string Categoria,
    [property: JsonPropertyName("Puntos")] string Puntos);
