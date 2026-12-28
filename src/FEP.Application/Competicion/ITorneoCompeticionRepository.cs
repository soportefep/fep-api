namespace FEP.Application.Competicion;

/// <summary>Torneo no borrado con lo que decide qué se publica de él.</summary>
/// <param name="VerCuadros">Flag del torneo: «N» oculta todos sus cuadros (NULL los deja ver, como Cat_Visibles).</param>
/// <param name="FechaInicio">Inicio del torneo.</param>
/// <param name="FinInscripcion"><c>FechaInscripcion</c>: en equipos, el cierre de inscribir equipos y jugadores.</param>
/// <param name="MinutosTopeAlineaciones">Equipos: minutos antes del partido en que se cierra la alineación; vacío o 0, los de siempre.</param>
/// <param name="Provincia">Provincia donde se juega: en Canarias, los horarios de los partidos van en hora local.</param>
public sealed record TorneoCompeticionFila(
    int IdPrueba, string? Visible, string? VerCuadros, string? TipoTorneo, string? ModalidadTorneo,
    DateTime? FechaInicio = null, DateTime? FinInscripcion = null, int? MinutosTopeAlineaciones = null, int? Provincia = null);

/// <summary>
/// Fila del desglose de un torneo (<c>SFEP_Torneos_Desglose</c>) con TODAS sus columnas (los flags <c>Ver…</c>,
/// <c>Consola…</c>, <c>Visible</c>, <c>Borrado</c>, <c>TextoCuadros</c>…), con los nombres sin distinguir mayúsculas.
/// </summary>
public sealed record DesgloseFila(IReadOnlyDictionary<string, object?> Columnas)
{
    /// <summary>Valor de texto de una columna, recortado (<c>null</c> si no existe, es NULL o está vacío).</summary>
    public string? Texto(string columna) =>
        Columnas.GetValueOrDefault(columna) is { } valor and not DBNull ? Comun.Texto.Limpio(Convert.ToString(valor, System.Globalization.CultureInfo.InvariantCulture)) : null;

    /// <summary>Valor numérico entero de una columna (<c>null</c> si no existe o no es un número).</summary>
    public int? Entero(string columna) =>
        int.TryParse(Texto(columna), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : null;
}

/// <summary>
/// Inscripción no borrada para el listado público. SOLO nombres, federación y puntos: la consulta no lee DNI, teléfono,
/// email, fecha de nacimiento ni datos de pago.
/// </summary>
/// <param name="CategoriaLiga">Nombre de la categoría de liga (<c>SFEP_Torneos_Ligas</c>) si la inscripción tiene <c>CatLiga</c>.</param>
/// <param name="Jug2Licencia">Licencia del jugador 2 (0 o NULL = busca pareja).</param>
/// <param name="Jug1Firmado">El jugador 1 ha firmado las cláusulas de la inscripción (<c>AceptaLOPDJug1</c> = «S»).</param>
/// <param name="Jug2Firmado">El jugador 2 ha firmado las cláusulas de la inscripción (<c>AceptaLOPDJug2</c> = «S»).</param>
public sealed record InscritoPublicoFila(
    int IdInsc, string? Genero, string? Categoria, int? CatLiga, string? CategoriaLiga, decimal? PtPareja, DateTime? FechaInscripcion,
    string? Jug1Nombre, string? Jug1Apellido1, string? Jug1Apellido2, string? Jug1Fed, decimal? PtJug1,
    int? Jug2Licencia, string? Jug2Nombre, string? Jug2Apellido1, string? Jug2Apellido2, string? Jug2Fed, decimal? PtJug2,
    bool Jug1Firmado = false, bool Jug2Firmado = false);

/// <summary>
/// Coach (técnico/a) que una inscripción no borrada ha pedido acreditar (<c>SFEP_Inscripciones.Coach</c> o <c>Coach2</c>), con licencia de
/// técnico (tipo T) tramitada en el año del torneo, como el listado «Coach» de Camp_Parejas_Inscritos.asp. Solo el nombre:
/// la licencia sirve para no repetirlo y no sale de la API.
/// </summary>
/// <param name="AceptaClausulas">Ha aceptado las cláusulas (Aceptar_Coach_Clausulas.asp: <c>AceptaLOPDCoach</c> o <c>AceptaCOVIDCoach</c>).</param>
/// <param name="IdInsc">Una inscripción en la que es coach (la primera), con la que firma sus autorizaciones.</param>
/// <param name="Puesto">Si en esa inscripción es el primer coach (1) o el segundo (2).</param>
public sealed record CoachInscritoFila(int IdLicencia, string? Nombre, bool AceptaClausulas, int? IdInsc = null, int Puesto = 1);

/// <summary>Torneo, desglose, inscripciones y sus coach (una ida a la BD).</summary>
public sealed record InscritosTorneoDatos(
    TorneoCompeticionFila Torneo, IReadOnlyList<DesgloseFila> Desgloses, IReadOnlyList<InscritoPublicoFila> Inscritos,
    IReadOnlyList<CoachInscritoFila>? Coaches = null);

/// <summary>Línea de cualquier cuadro del torneo (<c>SFEP_Torneos_Cuadros</c>).</summary>
public sealed record LineaTorneoFila(
    string? Genero, string? Categoria, string? Cuadro, int? Nivel, int? Avance, int? Posicion, int? Pareja, string? Cds, string? Letra, string? Exento);

/// <summary>Jugador de una pareja de los cuadros (<c>SFEP_Torneos_Jugadores</c>), solo con su nombre.</summary>
public sealed record JugadorCuadroFila(string? Genero, string? Categoria, int NumPareja, int? OrdenPareja, string? Jugador);

/// <summary>Nombre personalizado de un cuadro (<c>SFEP_Torneos_Cuadros_Nombres</c>).</summary>
public sealed record NombreCuadroFila(string? Genero, string? Categoria, string? Cuadro, int? Nivel, string? Nombre);

/// <summary>Horario visible de un partido de cualquier cuadro del torneo.</summary>
public sealed record HorarioTorneoFila(
    string? Genero, string? Categoria, string? Cuadro, int? Nivel, int? Avance, int? Posicion, int? IdPartido, DateTime? Dia,
    string? Lugar, string? Pista, string? Obs, string? Vs);

/// <summary>Resultado de un partido de cualquier cuadro del torneo.</summary>
public sealed record ResultadoTorneoFila(
    string? Genero, string? Categoria, string? Cuadro, int? Nivel, int? Avance, int? Posicion, int? IdPartido, string? Resultado,
    string? GanaPareja1, string? GanaPareja2, string? ObsEquipo1, string? ObsEquipo2);

/// <summary>
/// Partido de una eliminatoria por equipos (<c>SFEP_Torneos_ResultadosEquipos</c>), con la misma clave que su resultado
/// (género, categoría, cuadro, nivel, avance y posición) y el número de partido. Los jugadores, solo con su nombre.
/// </summary>
/// <param name="Equipo1">Número del equipo de la columna «Equipo1», para colocar cada pareja en su lado del cruce.</param>
public sealed record PartidoEquiposFila(
    string? Genero, string? Categoria, string? Cuadro, int? Nivel, int? Avance, int? Posicion, int? Partido, int? Equipo1, int? Equipo2,
    string? Jugador1Equipo1, string? Jugador2Equipo1, string? Jugador1Equipo2, string? Jugador2Equipo2,
    int? Set1Equipo1, int? Set1Equipo2, int? Set2Equipo1, int? Set2Equipo2, int? Set3Equipo1, int? Set3Equipo2,
    string? ObsEquipo1, string? ObsEquipo2, string? GanaPareja1, string? GanaPareja2);

/// <summary>Cuadro distinto del torneo en su orden de presentación (categoría, género, orden del cuadro, nivel).</summary>
public sealed record CuadroTorneoClaveFila(string? Genero, string? Categoria, string? Cuadro, int? Nivel);

/// <summary>Todo lo que necesitan los cuadros de un torneo, leído de una vez.</summary>
/// <param name="CategoriasLiga">Nombre de cada categoría de liga (por su id) usada como categoría de algún cuadro.</param>
public sealed record CuadrosTorneoDatos(
    TorneoCompeticionFila Torneo, IReadOnlyList<DesgloseFila> Desgloses, IReadOnlyList<CuadroTorneoClaveFila> Cuadros,
    IReadOnlyList<LineaTorneoFila> Lineas, IReadOnlyList<JugadorCuadroFila> Jugadores, IReadOnlyList<EquipoFila> Equipos,
    IReadOnlyList<NombreCuadroFila> Nombres, IReadOnlyDictionary<int, string> CategoriasLiga,
    IReadOnlyList<HorarioTorneoFila> Horarios, IReadOnlyList<ResultadoTorneoFila> Resultados,
    IReadOnlyList<PartidoEquiposFila>? PartidosEquipos = null);

/// <summary>
/// Equipo inscrito (<c>SFEP_Inscripciones_Equipos</c>) con el nombre de su club o de su federación (en las ligas
/// autonómicas, <c>Equipo</c> es la federación) y la comunidad del club. Sin capitán ni contacto.
/// </summary>
/// <param name="Grupo">Grupo de menores (1/10 infantil, 2/20 cadete, 3/30 junior).</param>
/// <param name="Grupo2">Comunidad a la que representa en las copas por comunidades (código del ASP).</param>
/// <param name="PuntosInicio">Categoría (1–6) en las copas por categorías.</param>
/// <param name="Aceptado">«S» si la organización lo ha aceptado (las copas solo enseñan los aceptados).</param>
public sealed record EquipoInscritoFila(
    int IdEquipo, string? Genero, string? NombreEquipo, string? Club, decimal? Puntos, int? NumEquipo = null, int? Grupo = null,
    int? Grupo2 = null, int? PuntosInicio = null, string? Aceptado = null, string? Comunidad = null, string? Federacion = null,
    string? Capitan = null, DateTime? FechaInsc = null, bool CapitanFirmado = false);

/// <summary>
/// Jugador de un equipo inscrito (<c>SFEP_Inscripciones_Equipos_Jugadores</c>) con la federación de su licencia más
/// reciente, su licencia y su categoría por edad. Sin DNI, teléfono, email ni nacimiento.
/// </summary>
/// <param name="IdTJ">Número del jugador inscrito (el de Camp_Equipos_Firmar_Acceso.asp y Camp_Equipos_Certificado_Acceso.asp).</param>
/// <param name="Firmado">Si tiene <c>FechaAceptacion</c>: ya ha firmado las autorizaciones.</param>
public sealed record JugadorEquipoPublicoFila(
    int IdEquipo, string? Nombre, string? Apellido1, string? Apellido2, string? Federacion, decimal? Puntos, int? Licencia = null,
    string? Categoria = null, int? IdTJ = null, bool Firmado = false);

/// <summary>
/// Coach de un equipo inscrito (<c>Coach</c> a <c>Coach5</c> de <c>SFEP_Inscripciones_Equipos</c>), como lo enseñaba
/// Camp_Equipos_Integrantes.asp: el nombre de su ficha de técnico y las tres comprobaciones. Sin el número de licencia.
/// </summary>
/// <param name="Orden">De 1 a 5: la columna en la que está (Coach, Coach2…).</param>
/// <param name="LicenciaAlDia">Tiene licencia de técnico (tipo T) tramitada del año del torneo.</param>
/// <param name="RegistroTecnicos">Está en el Registro Nacional de Técnicos (<c>AutorizacionLOPDTecnico</c> de su ficha).</param>
/// <param name="Firmado">Ha firmado las autorizaciones del equipo (<c>FechaAceptacionCoach</c>, <c>FechaAceptacionCoach2</c>…).</param>
public sealed record CoachEquipoFila(int IdEquipo, int Orden, string? Nombre, bool LicenciaAlDia, bool RegistroTecnicos, bool Firmado);

/// <summary>Torneo no borrado con sus equipos inscritos y sus jugadores.</summary>
/// <param name="ClaseEquipos">Clase de la competición por equipos (<c>AUTONOMICA</c>, <c>PROVINCIAL</c>…).</param>
/// <param name="MaxJugadores">Máximo de jugadores por equipo de cada género (M, F, X), del desglose del torneo.</param>
/// <param name="Coaches">Coach de los equipos, por equipo y en su orden.</param>
public sealed record EquiposTorneoDatos(
    TorneoCompeticionFila Torneo, IReadOnlyList<EquipoInscritoFila> Equipos, IReadOnlyList<JugadorEquipoPublicoFila> Jugadores,
    string? ClaseEquipos = null, IReadOnlyDictionary<string, int>? MaxJugadores = null, IReadOnlyList<CoachEquipoFila>? Coaches = null);

/// <summary>
/// Lectura pública de la competición de un torneo (inscritos y cuadros). Origen: Inscritos, Cuadro y Enfrentamientos de
/// la API antigua (docs/api-antigua/competicion-cuadros.md) y las páginas públicas Camp_Parejas / Cuadro*.
/// </summary>
public interface ITorneoCompeticionRepository
{
    /// <summary>Torneo no borrado, su desglose y sus inscripciones no borradas; <c>null</c> si el torneo no existe.</summary>
    Task<InscritosTorneoDatos?> InscritosAsync(int idPrueba, CancellationToken ct);

    /// <summary>
    /// Torneo no borrado, su desglose y TODOS sus cuadros (líneas, jugadores, equipos, nombres, horarios VISIBLES y
    /// resultados); <c>null</c> si el torneo no existe.
    /// </summary>
    Task<CuadrosTorneoDatos?> CuadrosAsync(int idPrueba, CancellationToken ct);

    /// <summary>Torneo no borrado, sus equipos inscritos no borrados y sus jugadores no borrados; <c>null</c> si el torneo no existe.</summary>
    Task<EquiposTorneoDatos?> EquiposAsync(int idPrueba, CancellationToken ct);
}
