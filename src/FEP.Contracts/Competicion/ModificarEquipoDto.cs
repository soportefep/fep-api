namespace FEP.Contracts.Competicion;

/// <summary>
/// Equipo inscrito con sus datos para modificarlo (antes Camp_Equipos_Equipo_Modificar.asp). Solo sale con el código del
/// equipo, porque lleva el teléfono y el email de contacto. Nunca lleva el código.
/// </summary>
/// <param name="Id">Equipo inscrito (<c>IdEquipo</c>).</param>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Nombre">Nombre del equipo, como en el listado de inscritos.</param>
/// <param name="Genero">Masculino, Femenino o Mixto.</param>
/// <param name="FinInscripcion">Hasta cuándo se puede modificar (hora de Madrid).</param>
/// <param name="CapitanEsTecnico">
/// Si el torneo pide que el capitán/a sea técnico/a (<c>TecnicoCapitan</c>): entonces su licencia es de técnico (T) y debe
/// estar en el Registro Nacional de Técnicos.
/// </param>
/// <param name="Capitan">Capitán/a: tipo de licencia (J jugador, T técnico, A árbitro), licencia y nombre.</param>
/// <param name="Telefono">Teléfono de contacto del equipo.</param>
/// <param name="Email">Email de contacto del equipo (le llega el resguardo).</param>
/// <param name="Observaciones">Observaciones del equipo.</param>
/// <param name="Tecnicos">Técnicos/as del equipo (hasta 5).</param>
/// <param name="Jugadores">Jugadores/as del equipo.</param>
/// <param name="MinJugadores">Mínimo de jugadores para participar (<c>NumJugMin</c>), si lo hay. Solo es un aviso.</param>
/// <param name="MaxJugadores">Máximo de jugadores por equipo (<c>NumJugMax</c>), si lo hay.</param>
/// <param name="Silla">Circuito de silla de ruedas: los jugadores/as van con su licencia de silla y sin categoría.</param>
/// <param name="Seleccion">Selección autonómica: cada jugador/a con su opción; <c>null</c> en el resto.</param>
/// <param name="Copa">Copa: los clubes y las categorías que se pueden elegir, con los del equipo; <c>null</c> en el resto.</param>
public sealed record EquipoEdicionDto(
    int Id, int IdTorneo, string Torneo, string Nombre, string? Genero, DateTime? FinInscripcion, bool CapitanEsTecnico,
    CapitanEquipoDto Capitan, string? Telefono, string? Email, string? Observaciones, IReadOnlyList<PersonaEquipoDto> Tecnicos,
    IReadOnlyList<JugadorEquipoEdicionDto> Jugadores, int? MinJugadores, int? MaxJugadores, bool Silla = false,
    SeleccionEquipoDto? Seleccion = null, CopaEquipoDto? Copa = null);

/// <summary>Capitán/a del equipo.</summary>
/// <param name="TipoLicencia">J (jugador), T (técnico) o A (árbitro).</param>
/// <param name="Licencia">Número de licencia.</param>
/// <param name="Nombre">Nombre.</param>
public sealed record CapitanEquipoDto(string? TipoLicencia, int? Licencia, string? Nombre);

/// <summary>Persona con licencia del equipo (técnico/a).</summary>
public sealed record PersonaEquipoDto(int Licencia, string? Nombre);

/// <summary>Jugador/a del equipo.</summary>
/// <param name="Licencia">Número de licencia.</param>
/// <param name="Nombre">Nombre y apellidos.</param>
/// <param name="Categoria">Categoría (SEN, CAT35… o la de menores).</param>
/// <param name="Puntos">Puntos con los que cuenta para el equipo.</param>
/// <param name="Opcion">Selección: su opción (Licencia_36_meses, Nacido_Comunidad o Residente).</param>
public sealed record JugadorEquipoEdicionDto(int Licencia, string Nombre, string? Categoria, decimal? Puntos, string? Opcion = null);

/// <summary>
/// Cambios de un equipo inscrito, con su código (antes el formulario de Camp_Equipos_Equipo_Modificar.asp). Se mandan todos
/// los datos: los jugadores que ya no estén se dan de baja y los nuevos se dan de alta; los que siguen no se tocan (conservan
/// sus puntos y sus autorizaciones firmadas).
/// </summary>
/// <param name="Codigo">Código del equipo que se mandó por email.</param>
/// <param name="TipoLicenciaCapitan">J, T o A (si el torneo pide capitán técnico, siempre T).</param>
/// <param name="LicenciaCapitan">Licencia del capitán/a.</param>
/// <param name="Telefono">Teléfono de contacto.</param>
/// <param name="Email">Email de contacto.</param>
/// <param name="Observaciones">Observaciones.</param>
/// <param name="Tecnicos">Licencias de técnico (hasta 5).</param>
/// <param name="Jugadores">Licencias de los jugadores/as, en orden.</param>
/// <param name="SoloComprobar">Comprueba todo y devuelve el resultado sin guardar.</param>
/// <param name="Opciones">Selección: la opción de cada jugador/a, en el orden de <paramref name="Jugadores"/>.</param>
/// <param name="CategoriasJuego">Selección de menores: la categoría en la que juega cada uno, en el mismo orden.</param>
/// <param name="ClubCopa">Copa: el club del equipo.</param>
/// <param name="CategoriaCopa">Copa: la categoría del equipo, de 1 a 6.</param>
/// <param name="NombreEquipo">Copa: el nombre del equipo.</param>
public sealed record ModificarEquipoDto(
    string? Codigo, string? TipoLicenciaCapitan, int? LicenciaCapitan, string? Telefono, string? Email, string? Observaciones,
    IReadOnlyList<int>? Tecnicos, IReadOnlyList<int>? Jugadores, bool SoloComprobar = false,
    IReadOnlyList<string?>? Opciones = null, IReadOnlyList<string?>? CategoriasJuego = null, string? ClubCopa = null, int? CategoriaCopa = null, string? NombreEquipo = null);

/// <summary>Resultado de comprobar (y, si todo está bien, guardar) los cambios de un equipo.</summary>
/// <param name="Guardado">Si se han guardado los cambios.</param>
/// <param name="Valido">Si todo está bien (sin ningún error).</param>
/// <param name="Capitan">El capitán/a con su nombre o el error.</param>
/// <param name="Tecnicos">Cada técnico/a con su nombre o el error.</param>
/// <param name="Jugadores">Cada jugador/a con su nombre, categoría, puntos o el error.</param>
/// <param name="Errores">Errores generales (teléfono, email, número de jugadores…).</param>
/// <param name="Avisos">Avisos que no impiden guardar (p. ej. no llega al mínimo de jugadores).</param>
/// <param name="CorreoEnviado">Si se ha mandado el resguardo por email.</param>
public sealed record ResultadoModificacionEquipoDto(
    bool Guardado, bool Valido, ComprobacionPersonaDto Capitan, IReadOnlyList<ComprobacionPersonaDto> Tecnicos,
    IReadOnlyList<ComprobacionJugadorDto> Jugadores, IReadOnlyList<string> Errores, IReadOnlyList<string> Avisos, bool CorreoEnviado);

/// <summary>Una licencia comprobada (capitán/a o técnico/a).</summary>
/// <param name="Licencia">Número de licencia.</param>
/// <param name="Nombre">Nombre, si existe.</param>
/// <param name="Error">Por qué no vale; <c>null</c> si vale.</param>
public sealed record ComprobacionPersonaDto(int? Licencia, string? Nombre, string? Error);

/// <summary>Un jugador/a comprobado.</summary>
/// <param name="Licencia">Número de licencia.</param>
/// <param name="Nombre">Nombre y apellidos, si existe.</param>
/// <param name="Categoria">Categoría (SEN, CAT35… o la de menores).</param>
/// <param name="Puntos">Puntos con los que cuenta para el equipo.</param>
/// <param name="Error">Por qué no puede jugar en este equipo; <c>null</c> si puede.</param>
/// <param name="Nuevo">Si se da de alta ahora (no estaba en el equipo).</param>
public sealed record ComprobacionJugadorDto(int Licencia, string? Nombre, string? Categoria, decimal? Puntos, string? Error, bool Nuevo);
