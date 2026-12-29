namespace FEP.Contracts.Competicion;

/// <summary>
/// Formulario de inscripción de una pareja en un torneo (<c>GET /api/v1/competicion/inscripciones/parejas/torneos/{id}/formulario</c>).
/// Antes, los formularios de Camp_Parejas.asp, Camp_Parejas_Veteranos.asp y la web del circuito de menores.
/// </summary>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="FinInscripcion">Cierre de la inscripción (hora de Madrid).</param>
/// <param name="Abierta">Se puede inscribir ahora (plazo abierto, torneo de parejas que se inscribe aquí y pago disponible).</param>
/// <param name="Motivo">
/// Por qué no se puede, si no se puede: <c>cancelado</c> (el torneo), <c>cerrada</c> (fuera de plazo), <c>liga</c> (liga por
/// parejas: no se inscribe por la web), <c>web-actual</c> (este tipo de torneo se
/// inscribe en la web actual), <c>sin-claves</c> (Copa por parejas sin claves de federación todavía) o <c>sin-pago</c> (la pasarela de pago no está configurada en el servidor).
/// </param>
/// <param name="SoloUnJugador">Inscripción individual (<c>InscripcionSolo</c>): sin jugador/a 2.</param>
/// <param name="MaxObservaciones">Caracteres máximos de las observaciones; 0 si el torneo no las pide.</param>
/// <param name="AnioMin">Año de nacimiento más antiguo admitido; <c>null</c> sin límite.</param>
/// <param name="AnioMax">Año de nacimiento más reciente admitido; <c>null</c> sin límite.</param>
/// <param name="Informacion">«Información para la inscripción» (HTML saneado).</param>
/// <param name="Condiciones">«Condiciones de inscripción» (HTML saneado).</param>
/// <param name="Cuotas">Cuota por jugador/a de cada género del torneo; en veteranos y menores, de cada categoría de edad y género.</param>
/// <param name="Veteranos">Hay que mandar también la categoría de edad y si se acepta la reubicación.</param>
/// <param name="Menores">Hay que mandar también la categoría de edad; el DNI no hace falta.</param>
/// <param name="Federaciones">
/// Copa por parejas: inscribe una de estas federaciones, con su clave en el torneo (<c>IdFederacion</c> y <c>ClaveFederacion</c>).
/// <c>null</c> en los demás torneos.
/// </param>
/// <param name="Silla">Torneo de silla de ruedas: las licencias son las de silla y hay que mandar la clasificación funcional de cada uno.</param>
public sealed record FormularioInscripcionParejaDto(
    int IdTorneo, string Torneo, DateTime? FinInscripcion, bool Abierta, string? Motivo, bool SoloUnJugador, int MaxObservaciones,
    int? AnioMin, int? AnioMax, string? Informacion, string? Condiciones, IReadOnlyList<CuotaInscripcionParejaDto> Cuotas,
    bool Veteranos = false, bool Menores = false, IReadOnlyList<FederacionCopaDto>? Federaciones = null, bool Silla = false);

/// <summary>Cuota por jugador/a de un género.</summary>
/// <param name="Genero">M, F o X.</param>
/// <param name="Nombre">«Absoluta masculina»…</param>
/// <param name="Cuota">Euros por jugador/a.</param>
/// <param name="Categoria">Veteranos y menores: la categoría que se manda al inscribirse («Cat40»).</param>
/// <param name="AnioMin">Veteranos y menores: año de nacimiento más antiguo que admite; <c>null</c> sin límite.</param>
/// <param name="AnioMax">Veteranos y menores: año de nacimiento más reciente que admite; <c>null</c> sin límite.</param>
/// <param name="ComunidadResidencia">Comunidad autónoma en la que hay que residir; <c>null</c> si da igual.</param>
/// <param name="ComunidadClub">Comunidad autónoma de la que tiene que ser el club de la licencia; <c>null</c> si da igual.</param>
/// <param name="ProvinciaResidencia">Provincia en la que hay que residir; <c>null</c> si da igual.</param>
/// <param name="ProvinciaClub">Provincia de la que tiene que ser el club de la licencia; <c>null</c> si da igual.</param>
public sealed record CuotaInscripcionParejaDto(
    string Genero, string Nombre, decimal Cuota, string? Categoria = null, int? AnioMin = null, int? AnioMax = null,
    string? ComunidadResidencia = null, string? ComunidadClub = null, string? ProvinciaResidencia = null, string? ProvinciaClub = null);

/// <summary>De quién es una licencia, al escribirla en el formulario.</summary>
/// <param name="Renovada">Hay una licencia con ese número del año del torneo.</param>
/// <param name="Nombre">
/// Nombre y apellidos; en menores, solo el nombre. <c>null</c> si no la hay o si el técnico/a no está en el Registro Nacional de Técnicos.
/// </param>
/// <param name="Genero">«M» o «F», solo en veteranos: con el de los dos se sabe qué categorías pueden elegir.</param>
/// <param name="Anio">Si no está renovada, el año de la licencia que hace falta: el del torneo.</param>
public sealed record NombreLicenciaDto(bool Renovada, string? Nombre, string? Genero = null, int? Anio = null);

/// <summary>Jugador/a que se inscribe: licencia y, para comprobar que es quien dice, DNI y fecha de nacimiento.</summary>
/// <param name="Licencia">Número de licencia FEP; en silla, el de la licencia de silla (sin «PS»).</param>
/// <param name="Dni">DNI o NIE (tiene que ser el de su ficha); en menores no hace falta.</param>
/// <param name="FechaNacimiento">Fecha de nacimiento (tiene que ser la de su ficha).</param>
/// <param name="Movil">Móvil de contacto (opcional).</param>
/// <param name="Email">Email de contacto, adonde llega el resguardo: obligatorio para los dos.</param>
/// <param name="ClasificacionFuncional">Silla: clasificación funcional, de 1 a 4 (obligatoria).</param>
public sealed record JugadorAltaDto(
    int? Licencia, string? Dni, DateOnly? FechaNacimiento, string? Movil, string? Email, int? ClasificacionFuncional = null);

/// <summary>Inscribir una pareja (<c>POST /api/v1/competicion/inscripciones/parejas/torneos/{id}</c>).</summary>
/// <param name="Jugador1">Jugador/a 1.</param>
/// <param name="Jugador2">Jugador/a 2: obligatorio salvo en torneos de inscripción individual.</param>
/// <param name="LicenciaCoach">Licencia de técnico del coach (opcional).</param>
/// <param name="Observaciones">Observaciones, si el torneo las pide.</param>
/// <param name="AceptaPrivacidad">Acepta la política de privacidad.</param>
/// <param name="Categoria">Veteranos y menores: categoría de edad, una de las del formulario. El género sale de las fichas.</param>
/// <param name="AceptaReubicacion">Veteranos: si aceptan cambiar de categoría cuando en la suya no hay mínimo.</param>
/// <param name="IdFederacion">Copa por parejas: la federación que inscribe, una de las del formulario.</param>
/// <param name="ClaveFederacion">Copa por parejas: la clave de esa federación en el torneo.</param>
public sealed record InscribirParejaDto(
    JugadorAltaDto? Jugador1, JugadorAltaDto? Jugador2, int? LicenciaCoach, string? Observaciones, bool AceptaPrivacidad,
    string? Categoria = null, bool? AceptaReubicacion = null, int? IdFederacion = null, string? ClaveFederacion = null);

/// <summary>Pagar una inscripción que hizo la federación (<c>POST /api/v1/competicion/inscripciones/parejas/torneos/{id}/pago</c>).</summary>
/// <param name="Codigo">Número de inscripción de la pareja, el del email.</param>
public sealed record PagarInscripcionParejaDto(string? Codigo);

/// <summary>
/// Inscripción guardada, pendiente de pago: no cuenta (no sale en los inscritos) hasta que Redsys confirma el pago. En silla
/// no se cobra (ni con cuota), ni en las categorías de 0 €, y ya cuenta: viene sin <c>Pago</c> y con el <c>Codigo</c>.
/// </summary>
/// <param name="IdInscripcion">Inscripción (<c>IdInsc</c>).</param>
/// <param name="IdTorneo">Torneo.</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Categoria">«Absoluta masculina»…</param>
/// <param name="Jugadores">Nombres de los jugadores según su ficha.</param>
/// <param name="Importe">Euros (cuota × jugadores).</param>
/// <param name="Pago">Lo que hay que mandar por POST a Redsys para pagar; <c>null</c> si no hay nada que pagar y ya cuenta.</param>
/// <param name="AvisoPago">Copa por parejas: se ha mandado a los jugadores el email con el enlace para pagar.</param>
/// <param name="Resguardo">Sin pago: se ha mandado el resguardo por email. Con pago va después, al confirmarlo.</param>
public sealed record InscripcionParejaCreadaDto(
    int IdInscripcion, int IdTorneo, string Torneo, string Categoria, IReadOnlyList<string> Jugadores, decimal Importe, PagoRedsysDto? Pago,
    bool AvisoPago = false, bool Resguardo = false);

/// <summary>
/// Pareja que está en la lista y aún no ha pagado, así que todavía no cuenta como inscrita: la de un torneo «especial» de
/// menores (los TyC Premium) o la que ha inscrito su federación en la Copa por parejas.
/// </summary>
/// <param name="IdInscripcion">Inscripción (<c>IdInsc</c>).</param>
/// <param name="Categoria">«Alevín masculina»…</param>
/// <param name="Jugadores">Nombres de los jugadores.</param>
/// <param name="Plaza">Por dónde tiene la plaza: una federación o «TYC».</param>
/// <param name="Importe">Euros de la pareja.</param>
/// <param name="Llamar">No se paga por la web: hay que llamar a la FEP.</param>
/// <param name="Federacion">Copa por parejas: la federación que la ha inscrito; <c>null</c> en los de menores.</param>
public sealed record InscripcionPendienteDto(
    int IdInscripcion, string Categoria, IReadOnlyList<string> Jugadores, string? Plaza, decimal Importe, bool Llamar, string? Federacion = null);

/// <summary>
/// Formulario de pago de Redsys: se manda por POST a <c>Url</c> con los campos <c>Ds_SignatureVersion</c>,
/// <c>Ds_MerchantParameters</c> y <c>Ds_Signature</c>.
/// </summary>
/// <param name="Url">Página de pago de Redsys.</param>
/// <param name="VersionFirma">Ds_SignatureVersion.</param>
/// <param name="Parametros">Ds_MerchantParameters.</param>
/// <param name="Firma">Ds_Signature.</param>
public sealed record PagoRedsysDto(string Url, string VersionFirma, string Parametros, string Firma);

/// <summary>
/// Respuesta firmada de Redsys que llega a la página de vuelta del pago (los <c>Ds_*</c> de la URL), para confirmarla
/// (<c>POST /api/v1/competicion/inscripciones/parejas/pago/confirmacion</c>).
/// </summary>
/// <param name="VersionFirma">Ds_SignatureVersion.</param>
/// <param name="Parametros">Ds_MerchantParameters.</param>
/// <param name="Firma">Ds_Signature.</param>
public sealed record ConfirmarPagoInscripcionDto(string? VersionFirma, string? Parametros, string? Firma);

/// <summary>Estado del pago de una inscripción tras volver de Redsys.</summary>
/// <param name="IdInscripcion">Inscripción (<c>IdInsc</c>).</param>
/// <param name="IdTorneo">Torneo.</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Pagada">Redsys ha autorizado el pago: la inscripción ya cuenta.</param>
/// <param name="Codigo">Código de inscripción (para eliminarla hasta el cierre); solo si está pagada.</param>
/// <param name="Jugadores">Nombres de los jugadores.</param>
/// <param name="Categoria">«Absoluta masculina»…</param>
/// <param name="Importe">Euros de la inscripción.</param>
/// <param name="ConEmail">Hay algún email al que mandar el resguardo.</param>
/// <param name="CobradaSinContar">El banco ha cobrado, pero no el importe de la inscripción: no cuenta y lo tiene que mirar la FEP.</param>
/// <param name="PorPagar">Sin pagar, pero la pareja ya está en la lista de pendientes (Copa por parejas y torneos especiales de menores): se paga
/// desde ella, sin inscribirla otra vez.</param>
public sealed record PagoInscripcionParejaDto(
    int IdInscripcion, int IdTorneo, string Torneo, bool Pagada, string? Codigo, IReadOnlyList<string> Jugadores, string? Categoria,
    decimal? Importe, bool ConEmail = true, bool CobradaSinContar = false, bool PorPagar = false);
