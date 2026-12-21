namespace FEP.Contracts.Competicion;

/// <summary>
/// Lo que hace falta para el formulario de crear un equipo, con la clave del club (antes Camp_Equipos_Nuevo.asp +
/// Camp_Equipos_Equipo.asp).
/// </summary>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Club">Nombre del club (o federación) de la clave: el equipo se crea a su nombre.</param>
/// <param name="FinInscripcion">Hasta cuándo se pueden crear y cambiar equipos (hora de Madrid).</param>
/// <param name="CapitanEsTecnico">Si el capitán/a tiene que ser técnico/a.</param>
/// <param name="Generos">Géneros que admite el torneo.</param>
/// <param name="Silla">Circuito de silla de ruedas: los jugadores/as van con su licencia de silla y sin categoría.</param>
/// <param name="Seleccion">Selección autonómica: cada jugador/a con su opción; <c>null</c> en el resto.</param>
/// <param name="Copa">Copa: la federación elige club, categoría y nombre del equipo; <c>null</c> en el resto.</param>
public sealed record FormularioEquipoNuevoDto(
    int IdTorneo, string Torneo, string Club, DateTime? FinInscripcion, bool CapitanEsTecnico, IReadOnlyList<GeneroEquipoNuevoDto> Generos,
    bool Silla = false, SeleccionEquipoDto? Seleccion = null, CopaEquipoDto? Copa = null);

/// <summary>Un género en el que se pueden crear equipos.</summary>
/// <param name="Genero">M, F o X.</param>
/// <param name="Nombre">Masculino, Femenino o Mixto.</param>
/// <param name="MinJugadores">Mínimo de jugadores para participar, si lo hay. Solo es un aviso.</param>
/// <param name="MaxJugadores">Máximo de jugadores por equipo, si lo hay.</param>
/// <param name="Preinscritos">Cuántos equipos de este género preinscribió el club; <c>null</c> si no consta (sin límite).</param>
/// <param name="Creados">Cuántos tiene ya creados; <c>null</c> si no hay límite.</param>
public sealed record GeneroEquipoNuevoDto(
    string Genero, string Nombre, int? MinJugadores, int? MaxJugadores, int? Preinscritos = null, int? Creados = null);

/// <summary>Equipo nuevo de un club, con la clave de su preinscripción.</summary>
/// <param name="Clave">Clave del club para este torneo.</param>
/// <param name="Genero">M, F o X: uno de los del formulario.</param>
/// <param name="TipoLicenciaCapitan">J, T o A (si el torneo pide capitán técnico, siempre T).</param>
/// <param name="LicenciaCapitan">Licencia del capitán/a.</param>
/// <param name="Telefono">Teléfono de contacto.</param>
/// <param name="Email">Email de contacto: le llega el resguardo con el código del equipo.</param>
/// <param name="Observaciones">Observaciones.</param>
/// <param name="Tecnicos">Licencias de técnico (hasta 5).</param>
/// <param name="Jugadores">Licencias de los jugadores/as, en orden.</param>
/// <param name="SoloComprobar">Comprueba todo y devuelve el resultado sin crear el equipo.</param>
/// <param name="Opciones">Selección: la opción de cada jugador/a, en el orden de <paramref name="Jugadores"/> (Licencia_36_meses, Nacido_Comunidad o Residente).</param>
/// <param name="CategoriasJuego">Selección de menores: la categoría en la que juega cada uno (JUN, CAD, INF o ALE), en el mismo orden.</param>
/// <param name="ClubCopa">Copa: el club del equipo (<c>IdClub</c>), uno de los de <see cref="CopaEquipoDto.Clubes"/>.</param>
/// <param name="CategoriaCopa">Copa: la categoría del equipo, de 1 a 6.</param>
/// <param name="NombreEquipo">Copa: el nombre del equipo.</param>
public sealed record CrearEquipoDto(
    string? Clave, string? Genero, string? TipoLicenciaCapitan, int? LicenciaCapitan, string? Telefono, string? Email,
    string? Observaciones, IReadOnlyList<int>? Tecnicos, IReadOnlyList<int>? Jugadores, bool SoloComprobar = false,
    IReadOnlyList<string?>? Opciones = null, IReadOnlyList<string?>? CategoriasJuego = null, string? ClubCopa = null, int? CategoriaCopa = null, string? NombreEquipo = null);

/// <summary>Resultado de comprobar (y, si todo está bien, crear) un equipo.</summary>
/// <param name="Id">El equipo creado (<c>IdEquipo</c>); <c>null</c> si no se ha creado.</param>
/// <param name="Nombre">Nombre del equipo creado.</param>
/// <param name="Codigo">
/// Código del equipo creado, para modificarlo, eliminarlo y poner las alineaciones. Solo sale aquí y en el resguardo.
/// </param>
/// <param name="Comprobacion">Cada licencia comprobada, los errores y los avisos.</param>
/// <param name="Cuota">Cuota del equipo, en euros, si se puede pagar con tarjeta.</param>
public sealed record ResultadoCreacionEquipoDto(
    int? Id, string? Nombre, string? Codigo, ResultadoModificacionEquipoDto Comprobacion, decimal? Cuota = null);

/// <summary>
/// Selección autonómica (Camp_Equipos_Selecciones.asp): cada jugador/a va con su opción, que se guarda en
/// <c>ObsSelecciones</c>: licencia por la federación los tres últimos años, nacido/a en la comunidad o residente en ella. Con
/// las dos últimas hay que mandar a la FEP una copia del DNI o el certificado de empadronamiento.
/// </summary>
/// <param name="Anios">Los tres años de licencia que se miran («26-25-24»).</param>
/// <param name="ConCategoriaJuego">Menores: también la categoría en la que juega cada uno (JUN, CAD, INF o ALE).</param>
public sealed record SeleccionEquipoDto(string Anios, bool ConCategoriaJuego);

/// <summary>
/// Copa (Camp_Equipos_Copa_Nuevo.asp): la federación de la clave crea el equipo de uno de los clubes renovados de su
/// comunidad, con su categoría (1ª a 6ª, en <c>PuntosInicio</c>) y su nombre. El equipo va a nombre de la federación
/// (<c>Grupo2</c>).
/// </summary>
/// <param name="Clubes">Los clubes que se pueden elegir.</param>
/// <param name="Categorias">Los nombres de las categorías, de la 1 a la 6.</param>
/// <param name="Club">Al modificar: el club del equipo.</param>
/// <param name="Categoria">Al modificar: su categoría.</param>
/// <param name="NombreEquipo">Al modificar: su nombre.</param>
public sealed record CopaEquipoDto(
    IReadOnlyList<ClubCopaDto> Clubes, IReadOnlyList<string> Categorias, string? Club = null, int? Categoria = null, string? NombreEquipo = null);

/// <summary>Un club que se puede elegir para un equipo de la Copa.</summary>
/// <param name="Id">El club (<c>IdClub</c>).</param>
/// <param name="Nombre">Su nombre.</param>
public sealed record ClubCopaDto(string Id, string Nombre);
