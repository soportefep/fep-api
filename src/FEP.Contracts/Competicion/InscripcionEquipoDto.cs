namespace FEP.Contracts.Competicion;

/// <summary>
/// Equipo inscrito en un torneo por equipos, para eliminarlo con su código (antes Camp_Equipos_ModificarEquipo.asp). Nunca
/// lleva el código, ni el teléfono o el email del capitán/a.
/// </summary>
/// <param name="Id">Equipo inscrito (<c>IdEquipo</c>).</param>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="FechaInicio">Primer día del torneo.</param>
/// <param name="FinInscripcion">Cierre de la inscripción (hora de Madrid).</param>
/// <param name="Abierta">Si aún se puede eliminar (antes del cierre de la inscripción).</param>
/// <param name="Nombre">Nombre del equipo, como en el listado de inscritos (club o federación y «Equipo N»).</param>
/// <param name="Genero">Masculino, Femenino o Mixto.</param>
/// <param name="Capitan">Nombre del capitán/a.</param>
/// <param name="Jugadores">Nombre de cada jugador/a; vacío si <paramref name="JugadoresOcultos"/>.</param>
/// <param name="SePuedeEliminar">
/// <c>false</c> en la Copa, que tiene su propio proceso (en la web actual tampoco se elimina desde la web).
/// </param>
/// <param name="JugadoresOcultos">
/// Con la inscripción abierta no se dicen los jugadores sin el código del equipo, para que los demás clubes no los vean.
/// </param>
public sealed record InscripcionEquipoDto(
    int Id, int IdTorneo, string Torneo, DateOnly? FechaInicio, DateTime? FinInscripcion, bool Abierta, string Nombre,
    string? Genero, string? Capitan, IReadOnlyList<string> Jugadores, bool SePuedeEliminar, bool JugadoresOcultos = false);

/// <summary>Clubes (o federaciones) preinscritos en un torneo por equipos (antes Camp_Equipos_Clubes.asp).</summary>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Modalidad">Modalidad del torneo (ABSOLUTO, MENORES, VETERANOS…).</param>
/// <param name="PorFederacion">Si los preinscritos son federaciones autonómicas y no clubes.</param>
/// <param name="Clubes">Preinscritos, por comunidad y nombre.</param>
public sealed record ClubesPreinscritosDto(int IdTorneo, string Torneo, string? Modalidad, bool PorFederacion, IReadOnlyList<ClubPreinscritoDto> Clubes);

/// <summary>
/// Un club (o federación) preinscrito: solo nombre, comunidad, fecha, número de equipos y si la FEP ya le ha mandado el
/// código para crear los equipos y, si le falta el pago, el número con el que seguir. Nunca los datos del responsable, el
/// importe ni los documentos.
/// </summary>
/// <param name="Nombre">Club o federación.</param>
/// <param name="Comunidad">Comunidad autónoma del club (o la federación).</param>
/// <param name="Fecha">Fecha de la preinscripción.</param>
/// <param name="EquiposMasculinos">Equipos de la primera columna (masculinos; en menores, según la categoría).</param>
/// <param name="EquiposFemeninos">Equipos de la segunda columna (femeninos; en menores, según la categoría).</param>
/// <param name="EquiposMixtos">Equipos de la tercera columna (mixtos; en menores, según la categoría).</param>
/// <param name="CodigoEnviado">Si la FEP ya le ha mandado por email el código para crear los equipos.</param>

/// <param name="Estado">
/// <c>codigo-enviado</c>; <c>en-verificacion</c> (la FEP la está revisando) o <c>sin-finalizar</c> (el club no llegó a pagar:
/// está en la base de datos con <c>Borrado = 'S'</c> y solo se enseña; para participar tiene que hacer otra).
/// </param>
public sealed record ClubPreinscritoDto(
    string Nombre, string? Comunidad, DateOnly? Fecha, int EquiposMasculinos, int EquiposFemeninos, int EquiposMixtos, bool CodigoEnviado,
    string Estado = "en-verificacion");

/// <summary>Para entrar en la zona del club de un torneo por equipos: la clave que se le mandó al preinscribirse.</summary>
/// <param name="Clave">Clave del club para este torneo (sin distinguir mayúsculas).</param>
public sealed record AccesoClubDto(string? Clave);

/// <summary>Los equipos inscritos de un club en un torneo por equipos (solo los suyos).</summary>
/// <param name="IdTorneo">Identificador del torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Club">Nombre del club (o federación) preinscrito.</param>
/// <param name="FinInscripcion">Fin del plazo para inscribir y cambiar equipos (hora de Madrid).</param>
/// <param name="Abierta">Si aún se pueden crear, modificar y eliminar equipos.</param>
/// <param name="Equipos">Sus equipos, por número de equipo.</param>
/// <param name="Preinscripcion">Lo que costó la preinscripción y si está pagada (<c>null</c> si no se sabe).</param>
public sealed record EquiposClubDto(
    int IdTorneo, string Torneo, string Club, DateTime? FinInscripcion, bool Abierta, IReadOnlyList<EquipoClubDto> Equipos,
    PreinscripcionPagoDto? Preinscripcion = null);

/// <summary>Un equipo del club.</summary>
/// <param name="Id">Equipo inscrito (<c>IdEquipo</c>).</param>
/// <param name="Nombre">Nombre del equipo.</param>
/// <param name="Genero">Masculino, Femenino o Mixto.</param>
/// <param name="Capitan">Nombre del capitán/a.</param>
/// <param name="Jugadores">Nombres de sus jugadores/as.</param>
/// <param name="SePuedeCambiar">Si aún se puede modificar o eliminar (con el código del equipo).</param>
/// <param name="Cuota">Cuota del equipo (la de su categoría), en euros; <c>null</c> si no tiene.</param>
/// <param name="Pagado">Cuota pagada con tarjeta o con justificante de transferencia.</param>
/// <param name="SePuedePagar">Si se puede pagar la cuota con tarjeta desde la web.</param>
public sealed record EquipoClubDto(
    int Id, string Nombre, string? Genero, string? Capitan, IReadOnlyList<string> Jugadores, bool SePuedeCambiar,
    decimal? Cuota = null, bool Pagado = false, bool SePuedePagar = false);
