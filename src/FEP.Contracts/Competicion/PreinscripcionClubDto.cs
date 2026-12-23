namespace FEP.Contracts.Competicion;

/// <summary>Lo que hace falta para el formulario de preinscripción de un club en un torneo por equipos.</summary>
/// <param name="IdTorneo">Identificador del torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="FinPreinscripcion">Fin del plazo (hora de Madrid): el de preinscripción o, si el torneo no la tiene aparte, el de inscripción.</param>
/// <param name="Abierta">Si ahora se puede preinscribir un club.</param>
/// <param name="Motivo">Si no está abierta, por qué (<c>cerrada</c>; <c>cancelado</c>; <c>sin-preinscripcion</c> en los torneos de empresas).</param>
/// <param name="ClubLibre">Torneo abierto («Alta Club AA»): el club se busca entre todos los de la FEP escribiendo su nombre. Si es
/// <c>false</c>, cerrado («Alta Club AC»): solo los clubes de la lista del torneo o los que han renovado.</param>
/// <param name="Clubes">Clubes que se pueden preinscribir, por nombre.</param>
/// <param name="Categorias">Categorías en las que se inscriben equipos, con su cuota y el máximo de equipos por club.</param>
/// <param name="Cuenta">Cuenta de la FEP para pagar por transferencia; <c>null</c> si solo se puede con tarjeta.</param>
/// <param name="SoloRenovados">Cerrado a los clubes que han renovado su licencia de club este año.</param>
public sealed record PreinscripcionTorneoDto(
    int IdTorneo, string Torneo, DateTime? FinPreinscripcion, bool Abierta, string? Motivo, bool ClubLibre,
    IReadOnlyList<ClubPreinscribibleDto> Clubes, IReadOnlyList<CategoriaPreinscripcionDto> Categorias, string? Cuenta = null,
    bool SoloRenovados = false);

/// <summary>Un club que se puede preinscribir.</summary>
/// <param name="Id">Identificador del club (<c>IdClub</c>).</param>
/// <param name="Nombre">Nombre del club.</param>
/// <param name="Localidad">Localidad, para distinguir los clubes que se llaman igual.</param>
/// <param name="Provincia">Provincia.</param>
/// <param name="Preinscrito">Lo que el club ya tiene preinscrito en este torneo, para avisarle antes de hacer otra solicitud; <c>null</c> si nada.</param>
public sealed record ClubPreinscribibleDto(
    string Id, string Nombre, string? Localidad = null, string? Provincia = null, YaPreinscritoDto? Preinscrito = null);

/// <summary>
/// Preinscripciones que un club ya tiene en el torneo (finalizadas: pagadas, por transferencia o sin pago). Un club puede
/// hacer otra solicitud si se le olvidÃ³ algÃºn equipo; con esto se le avisa de lo que ya lleva.
/// </summary>
/// <param name="Solicitudes">CuÃ¡ntas preinscripciones tiene.</param>
/// <param name="Masculinos">Equipos masculinos entre todas.</param>
/// <param name="Femeninos">Equipos femeninos.</param>
/// <param name="Mixtos">Equipos mixtos.</param>
public sealed record YaPreinscritoDto(int Solicitudes, int Masculinos, int Femeninos, int Mixtos);

/// <summary>Una categoría del torneo en la que el club inscribe equipos.</summary>
/// <param name="Clave">Género y categoría (<c>M-ABSOLUTO</c>, <c>F-CAT40</c>…), la que se manda al preinscribirse.</param>
/// <param name="Genero">M, F o X.</param>
/// <param name="Nombre">Nombre para mostrar (Masculino, Femenino +40…).</param>
/// <param name="Cuota">Precio de cada equipo, en euros.</param>
/// <param name="MaxEquipos">Máximo de equipos por club en esta categoría.</param>
public sealed record CategoriaPreinscripcionDto(string Clave, string Genero, string Nombre, decimal Cuota, int MaxEquipos);

/// <summary>
/// Preinscripción de un club (sin el PDF, que va aparte en el mismo formulario <c>multipart/form-data</c>).
/// </summary>
/// <param name="IdClub">Club de la lista o, en un torneo abierto, <c>0099999</c> si no está en ella: competición recibe un email para comprobarlo.</param>
/// <param name="NombreClub">Nombre del club si no está en la lista (<c>IdClub</c> <c>0099999</c>); si no, no se mira.</param>
/// <param name="Nombre">Nombre del responsable autorizado por el club.</param>
/// <param name="Apellidos">Apellidos del responsable.</param>
/// <param name="Dni">DNI o NIE del responsable.</param>
/// <param name="Telefono">Teléfono del responsable.</param>
/// <param name="Email">Email del responsable: ahí le llegan los avisos y la clave del club.</param>
/// <param name="Equipos">Número de equipos por categoría (<see cref="CategoriaPreinscripcionDto.Clave"/>).</param>
/// <param name="AceptaPrivacidad">Acepta la política de privacidad.</param>
/// <param name="FormaPago"><c>P</c> (o vacío) con tarjeta; <c>T</c> por transferencia, con el justificante en el mismo envío.</param>
/// <param name="Iniciada">
/// Cuándo se empezó a enviar el formulario (lo pone la web al recibirlo). Si fue antes de la hora de cierre, se admite aunque
/// los ficheros terminen de subir después, hasta 5 minutos más tarde.
/// </param>
public sealed record PreinscribirClubDto(
    string? IdClub, string? NombreClub, string? Nombre, string? Apellidos, string? Dni, string? Telefono, string? Email,
    IReadOnlyDictionary<string, int>? Equipos, bool AceptaPrivacidad, string? FormaPago = null, DateTimeOffset? Iniciada = null);

/// <summary>Preinscripción hecha.</summary>
/// <param name="Id">Número de la preinscripción (<c>IdAcceso</c>).</param>
/// <param name="Club">Nombre del club.</param>
/// <param name="Equipos">Total de equipos.</param>
/// <param name="Importe">Importe total, en euros enteros: lo que se cobra. Con 0 no hay nada que pagar.</param>
/// <param name="UrlPago">Dónde se paga con tarjeta.</param>
/// <param name="EmailEnviado">Si se ha mandado el email de confirmación al responsable.</param>
/// <param name="FormaPago"><c>P</c>: falta pagar con tarjeta (hasta entonces queda sin finalizar). <c>T</c>: por transferencia, con el justificante ya recibido.</param>
public sealed record PreinscripcionHechaDto(
    int Id, string Club, int Equipos, decimal Importe, string UrlPago, bool EmailEnviado, string FormaPago = "P");

/// <summary>Cómo está el pago de una preinscripción o de la cuota de un equipo. Sin datos del responsable.</summary>
/// <param name="Id">Preinscripción (<c>IdAcceso</c>) o equipo (<c>IdEquipo</c>).</param>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Nombre">Nombre del club o del equipo.</param>
/// <param name="Importe">Euros.</param>
/// <param name="Estado"><c>pendiente</c>, <c>en-verificacion</c> (ya hay justificante), <c>pagada</c> o
/// <c>fuera-de-plazo</c> (preinscripción sin pagar 5 minutos después del cierre: ya no se puede pagar) o <c>cancelado</c> (torneo cancelado, sin pagar).</param>
/// <param name="Cuenta">Cuenta de la FEP; <c>null</c> si no se puede pagar por transferencia.</param>
/// <param name="ConTarjeta">Si se puede pagar con tarjeta.</param>
public sealed record PagoPendienteDto(
    int Id, int IdTorneo, string Torneo, string Nombre, decimal Importe, string Estado, string? Cuenta, bool ConTarjeta);

/// <summary>Justificante de transferencia recibido.</summary>
/// <param name="Id">Preinscripción (<c>IdAcceso</c>), equipo (<c>IdEquipo</c>) o, en la Copa, federación.</param>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Nombre">Nombre del club, del equipo o de la federación (con cuántos equipos).</param>
/// <param name="Importe">Euros.</param>
/// <param name="EmailEnviado">Si se ha mandado un email a quien paga.</param>
public sealed record TransferenciaHechaDto(int Id, int IdTorneo, string Torneo, string Nombre, decimal Importe, bool EmailEnviado);
