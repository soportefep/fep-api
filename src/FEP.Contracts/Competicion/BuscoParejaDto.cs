namespace FEP.Contracts.Competicion;

/// <summary>
/// «Busco pareja» de un torneo de menores (antes <c>Busco-Pareja</c> de la web de menores): quién busca pareja y las
/// opciones del formulario de alta.
/// </summary>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Abierto">Se admiten altas y contactos: torneo de menores con la inscripción abierta.</param>
/// <param name="Jugadores">Jugadores disponibles (los que no se han inscrito ni dado de baja; vacío si no está abierto), del alta más antigua a la más nueva.</param>
/// <param name="Categorias">Categorías de juego que se pueden elegir.</param>
/// <param name="Lados">Lados de juego que se pueden elegir.</param>
/// <param name="Provincias">Provincias de residencia que se pueden elegir.</param>
public sealed record BuscoParejaTorneoDto(
    int IdTorneo, string Torneo, bool Abierto, IReadOnlyList<JugadorBuscoParejaDto> Jugadores,
    IReadOnlyList<string> Categorias, IReadOnlyList<string> Lados, IReadOnlyList<string> Provincias);

/// <summary>
/// Jugador disponible en «Busco pareja», con lo mismo que publicaba la web de menores (nombre completo y licencia,
/// decisión de la FEP del 04/12/2026). Nunca el email: el contacto se hace por correo desde la FEP.
/// </summary>
/// <param name="Id">Identificador del alta (para contactar o modificar).</param>
/// <param name="Genero">M o F (de la ficha).</param>
/// <param name="Categoria">BENJAMIN, ALEVIN, INFANTIL, CADETE o JUNIOR.</param>
/// <param name="Licencia">Número de licencia.</param>
/// <param name="Jugador">Nombre y apellidos (de la ficha, en mayúsculas).</param>
/// <param name="Lado">DRIVE, REVES o AMBOS.</param>
/// <param name="Provincia">Provincia de residencia.</param>
/// <param name="Observaciones">Texto público que escribió el jugador (texto plano).</param>
/// <param name="Fecha">Cuándo se dio de alta, en hora de Madrid (sin zona).</param>
public sealed record JugadorBuscoParejaDto(
    int Id, string? Genero, string? Categoria, int Licencia, string Jugador, string? Lado, string? Provincia,
    string? Observaciones, DateTime? Fecha);

/// <summary>Alta en «Busco pareja». La clave es la clave personal de la licencia (la de «Solicita tu clave»).</summary>
public sealed record AltaBuscoParejaDto(
    int Licencia, string? Clave, string? Categoria, string? Lado, string? Provincia, string? Email, string? Observaciones);

/// <summary>Cambio de los datos de un alta (con la clave personal de esa licencia).</summary>
public sealed record ModificarBuscoParejaDto(
    string? Clave, string? Categoria, string? Lado, string? Provincia, string? Email, string? Observaciones);

/// <summary>Clave personal de la licencia de un alta, para ver sus datos o darla de baja.</summary>
public sealed record ClaveBuscoParejaDto(string? Clave);

/// <summary>Datos de un alta para modificarla (solo con la clave correcta: incluye el email).</summary>
public sealed record AltaBuscoParejaDatosDto(
    int Id, int IdTorneo, int Licencia, string Jugador, string? Categoria, string? Lado, string? Provincia, string? Email,
    string? Observaciones);

/// <summary>
/// «Contactar» con un jugador de la lista: la FEP le manda un correo con estos datos (sin publicar ninguno). <c>Clave</c> es la clave
/// personal de la licencia de quien contacta, para que nadie escriba en nombre de otra persona, y no se manda. <c>Web</c> es
/// un campo trampa para robots: el formulario lo oculta y una persona lo deja vacío.
/// </summary>
public sealed record ContactoBuscoParejaDto(int Licencia, string? Email, string? Mensaje, string? Web = null, string? Clave = null);
