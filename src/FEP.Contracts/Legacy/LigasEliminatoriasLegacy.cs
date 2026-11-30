using System.Text.Json.Serialization;

namespace FEP.Contracts.Legacy;

// Respuestas de la fachada Legacy del calendario, las eliminatorias y las actas de las ligas por equipos: MISMA forma que
// la API antigua (ver docs/api-antigua/ligas.md). Clave de estado «resultado», salvo Ligas_AccesoActa («result»).

/// <summary><c>/API/Produccion/Ligas_Calendario</c> correcto (estado «100»).</summary>
public sealed record CalendarioLigaLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Liga")] string Liga,
    [property: JsonPropertyName("Grupo_Seleccionado")] int? GrupoSeleccionado,
    [property: JsonPropertyName("Jornada_Seleccionada")] int? JornadaSeleccionada,
    [property: JsonPropertyName("Grupos")] IReadOnlyList<GrupoLigaLegacy> Grupos,
    [property: JsonPropertyName("Jornadas")] IReadOnlyList<JornadaLigaLegacy> Jornadas,
    [property: JsonPropertyName("Calendario")] IReadOnlyList<PartidoCalendarioLegacy> Calendario,
    [property: JsonPropertyName("Descansa")] string Descansa);

/// <summary><c>/API/Produccion/Ligas_Calendario</c> con un error (la forma que pretendía el ASP; hoy, error 500).</summary>
public sealed record CalendarioLigaErrorLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Liga")] string Liga,
    [property: JsonPropertyName("Grupo_Seleccionado")] int? GrupoSeleccionado,
    [property: JsonPropertyName("Jornada_Seleccionada")] int? JornadaSeleccionada,
    [property: JsonPropertyName("Calendario")] IReadOnlyList<object> Calendario);

/// <summary>Jornada en <c>Ligas_Calendario</c>.</summary>
public sealed record JornadaLigaLegacy([property: JsonPropertyName("Jornada")] int? Jornada);

/// <summary>Eliminatoria en <c>Ligas_Calendario</c>.</summary>
public sealed record PartidoCalendarioLegacy(
    [property: JsonPropertyName("idPartido")] int IdPartido,
    [property: JsonPropertyName("idEquipoLocal")] int IdEquipoLocal,
    [property: JsonPropertyName("EquipoLocal")] string EquipoLocal,
    [property: JsonPropertyName("Resultado")] string Resultado,
    [property: JsonPropertyName("idEquipoVisitante")] int IdEquipoVisitante,
    [property: JsonPropertyName("EquipoVisitante")] string EquipoVisitante,
    [property: JsonPropertyName("Fecha")] string Fecha);

/// <summary><c>/API/Produccion/Ligas_DetalleEliminatoria</c> correcto.</summary>
public sealed record DetalleEliminatoriaLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Datos")] DatosEliminatoriaLegacy Datos,
    [property: JsonPropertyName("ResultadoEliminatoria")] ResultadoEliminatoriaLegacy ResultadoEliminatoria,
    [property: JsonPropertyName("Partidos")] IReadOnlyList<object> Partidos);

/// <summary>Grupo y fecha de una eliminatoria.</summary>
public sealed record DatosEliminatoriaLegacy(
    [property: JsonPropertyName("Grupo")] string Grupo,
    [property: JsonPropertyName("Fecha")] string Fecha);

/// <summary>Equipos y resultado global de una eliminatoria.</summary>
public sealed record ResultadoEliminatoriaLegacy(
    [property: JsonPropertyName("EquipoLocal")] string EquipoLocal,
    [property: JsonPropertyName("EquipoVisitante")] string EquipoVisitante,
    [property: JsonPropertyName("Resultado")] string Resultado);

/// <summary>Partido de <c>Ligas_DetalleEliminatoria</c> (todos menos el 2).</summary>
public sealed record PartidoDetalleLegacy(
    [property: JsonPropertyName("Num")] int Num,
    [property: JsonPropertyName("Pareja1_jug1")] string Pareja1Jug1,
    [property: JsonPropertyName("Pareja1_jug2")] string Pareja1Jug2,
    [property: JsonPropertyName("Pareja1")] string Pareja1,
    [property: JsonPropertyName("Pareja2_jug1")] string Pareja2Jug1,
    [property: JsonPropertyName("Pareja2_jug2")] string Pareja2Jug2,
    [property: JsonPropertyName("Pareja2")] string Pareja2,
    [property: JsonPropertyName("Resultado")] string Resultado);

/// <summary>El partido 2 de <c>Ligas_DetalleEliminatoria</c>: mismos campos en otro orden, como hoy.</summary>
public sealed record PartidoDetalle2Legacy(
    [property: JsonPropertyName("Num")] int Num,
    [property: JsonPropertyName("Pareja1_jug1")] string Pareja1Jug1,
    [property: JsonPropertyName("Pareja1_jug2")] string Pareja1Jug2,
    [property: JsonPropertyName("Pareja2_jug1")] string Pareja2Jug1,
    [property: JsonPropertyName("Pareja2_jug2")] string Pareja2Jug2,
    [property: JsonPropertyName("Pareja1")] string Pareja1,
    [property: JsonPropertyName("Pareja2")] string Pareja2,
    [property: JsonPropertyName("Resultado")] string Resultado);

/// <summary><c>/API/Produccion/Ligas_EquiposEliminatoria</c> correcto. Sin equipo (hoy, JSON roto): número <c>null</c>.</summary>
public sealed record EquiposEliminatoriaLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Local")] EquipoLocalLegacy Local,
    [property: JsonPropertyName("Visitante")] EquipoVisitanteLegacy Visitante);

/// <summary>Equipo local de una eliminatoria.</summary>
public sealed record EquipoLocalLegacy(
    [property: JsonPropertyName("NumLocal")] int? NumLocal,
    [property: JsonPropertyName("EquipoLocal")] string EquipoLocal);

/// <summary>Equipo visitante de una eliminatoria.</summary>
public sealed record EquipoVisitanteLegacy(
    [property: JsonPropertyName("NumVisitante")] int? NumVisitante,
    [property: JsonPropertyName("EquipoVisitante")] string EquipoVisitante);

/// <summary><c>/API/Produccion/Ligas_ActaEliminatoria</c> con un error.</summary>
public sealed record ActaEliminatoriaErrorLegacy([property: JsonPropertyName("resultado")] string Resultado);

/// <summary><c>/API/Produccion/Ligas_ActaEliminatoria</c> correcto.</summary>
public sealed record ActaEliminatoriaLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Liga")] string Liga,
    [property: JsonPropertyName("Grupo")] string Grupo,
    [property: JsonPropertyName("Jornada")] int Jornada,
    [property: JsonPropertyName("Enfrentamiento")] string Enfrentamiento,
    [property: JsonPropertyName("NumPartidosEliminatoria")] int? NumPartidosEliminatoria,
    [property: JsonPropertyName("Plantilla")] string Plantilla,
    [property: JsonPropertyName("EstadoActa")] string EstadoActa,
    [property: JsonPropertyName("Eliminatoria")] EliminatoriaActaLegacy Eliminatoria,
    [property: JsonPropertyName("Partidos")] IReadOnlyList<PartidoActaLegacy> Partidos);

/// <summary>Resultado global en el acta. <c>WOLocal</c>/<c>WOVisitante</c> son siempre «N», como hoy.</summary>
public sealed record EliminatoriaActaLegacy(
    [property: JsonPropertyName("EquipoLocal")] string EquipoLocal,
    [property: JsonPropertyName("VictoriasLocal")] string VictoriasLocal,
    [property: JsonPropertyName("WOLocal")] string WOLocal,
    [property: JsonPropertyName("GanaLocal")] string GanaLocal,
    [property: JsonPropertyName("EquipoVisitante")] string EquipoVisitante,
    [property: JsonPropertyName("VictoriasVisitante")] string VictoriasVisitante,
    [property: JsonPropertyName("WOVisitante")] string WOVisitante,
    [property: JsonPropertyName("GanaVisitante")] string GanaVisitante);

/// <summary>
/// Partido del acta. Como hoy, el primer jugador visitante se llama <c>Jug1Visitante</c> en el partido 1 y
/// <c>JugVisitante</c> en los partidos 2 a 6: solo una de las dos sale.
/// </summary>
public sealed record PartidoActaLegacy(
    [property: JsonPropertyName("NumPartido")] int NumPartido,
    [property: JsonPropertyName("Jug1Local")] string Jug1Local,
    [property: JsonPropertyName("Jug2Local")] string Jug2Local,
    [property: JsonPropertyName("Set1Local")] int? Set1Local,
    [property: JsonPropertyName("Set2Local")] int? Set2Local,
    [property: JsonPropertyName("Set3Local")] int? Set3Local,
    [property: JsonPropertyName("ObsLocal")] string ObsLocal,
    [property: JsonPropertyName("GanaLocal")] string GanaLocal,
    [property: JsonPropertyName("Jug1Visitante"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Jug1Visitante,
    [property: JsonPropertyName("JugVisitante"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? JugVisitante,
    [property: JsonPropertyName("Jug2Visitante")] string Jug2Visitante,
    [property: JsonPropertyName("Set1Visitante")] int? Set1Visitante,
    [property: JsonPropertyName("Set2Visitante")] int? Set2Visitante,
    [property: JsonPropertyName("Set3Visitante")] int? Set3Visitante,
    [property: JsonPropertyName("ObsVisitante")] string ObsVisitante,
    [property: JsonPropertyName("GanaVisitante")] string GanaVisitante);

/// <summary>
/// <c>/API/Produccion/Ligas_AccesoActa</c> (clave «result», no «resultado»). Pese al nombre no comprueba ningún acceso:
/// da los dos equipos de una eliminatoria. Sin equipo (hoy, JSON roto): número <c>null</c>.
/// </summary>
public sealed record AccesoActaLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("enfrentamiento")] string Enfrentamiento,
    [property: JsonPropertyName("idLocal")] int? IdLocal,
    [property: JsonPropertyName("EquipoLocal")] string EquipoLocal,
    [property: JsonPropertyName("idVisitante")] int? IdVisitante,
    [property: JsonPropertyName("EquipoVisitante")] string EquipoVisitante);
