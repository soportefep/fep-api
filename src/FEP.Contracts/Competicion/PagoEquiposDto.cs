namespace FEP.Contracts.Competicion;

/// <summary>
/// Pago con tarjeta de un torneo por equipos, listo para mandar a Redsys: la preinscripción del club o la cuota de un equipo.
/// </summary>
/// <param name="Tipo"><c>preinscripcion</c>, <c>equipo</c> o <c>copa</c> (varios equipos de una federación).</param>
/// <param name="Id">La preinscripción (<c>IdAcceso</c>) o el equipo (<c>IdEquipo</c>).</param>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Concepto">Qué se paga: «Preinscripción de {club}» o «Cuota del equipo {nombre}».</param>
/// <param name="Importe">Euros.</param>
/// <param name="Pago">Formulario de Redsys.</param>
public sealed record PagoEquiposDto(string Tipo, int Id, int IdTorneo, string Torneo, string Concepto, decimal Importe, PagoRedsysDto Pago);

/// <summary>Cómo ha quedado el pago tras volver de Redsys.</summary>
/// <param name="Tipo"><c>preinscripcion</c>, <c>equipo</c> o <c>copa</c> (varios equipos de una federación).</param>
/// <param name="Id">La preinscripción (<c>IdAcceso</c>) o el equipo (<c>IdEquipo</c>).</param>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Concepto">Qué se ha pagado.</param>
/// <param name="Importe">Euros.</param>
/// <param name="Pagado">Si consta pagado (Redsys lo ha autorizado por ese importe, ahora o antes).</param>
/// <param name="Motivo">Si no está pagado, por qué no, dicho para quien paga, con el código de Redsys.</param>
/// <param name="IdFederacion">En la Copa, la federación de los equipos (para volver a su página de pago); si no, <c>null</c>.</param>
/// <param name="Eliminados">En la Copa, si el pago con tarjeta no se ha completado: los equipos que han quedado eliminados por
/// eso (norma de la FEP del 22/12/2026); <c>null</c> si ninguno.</param>
public sealed record PagoEquiposHechoDto(
    string Tipo, int Id, int IdTorneo, string Torneo, string Concepto, decimal Importe, bool Pagado, string? Motivo = null,
    int? IdFederacion = null, IReadOnlyList<string>? Eliminados = null);

/// <summary>La preinscripción del club en la zona del club: lo que costó y si ya está pagada.</summary>
/// <param name="Id">Preinscripción (<c>IdAcceso</c>).</param>
/// <param name="Importe">Euros (<c>Precio</c>); <c>null</c> si no consta.</param>
/// <param name="Pagada">Pagada con tarjeta (o por transferencia, si la FEP la ha anotado).</param>
/// <param name="SePuedePagar">Si se puede pagar con tarjeta desde la web (sin pagar, con importe y torneo de la FEP).</param>
public sealed record PreinscripcionPagoDto(int Id, decimal? Importe, bool Pagada, bool SePuedePagar);

/// <summary>
/// Pago de varios equipos de una federación en la Copa (antes Copa_AbonoFed.asp): federaciones con equipos aceptados y, si se
/// ha elegido una y se ha entrado con su clave, sus equipos (si están pagados solo lo ve cada federación).
/// </summary>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Federaciones">Federaciones con equipos aceptados, por abreviatura.</param>
/// <param name="Federacion">La elegida (<c>null</c> si no se ha elegido ninguna o no es de la lista).</param>
/// <param name="Equipos">Los equipos aceptados de la federación elegida, por género y categoría. Vacío si no se ha entrado con la
/// clave de la federación.</param>
/// <param name="Disponible">Si se puede pagar desde la web de alguna forma (torneo de la FEP).</param>
/// <param name="ConTarjeta">Si se puede pagar con tarjeta (pasarela configurada).</param>
/// <param name="Cuenta">Cuenta de la FEP para la transferencia; <c>null</c> si no se puede.</param>
/// <param name="Eliminados">Con la clave: los equipos de la federación eliminados porque el pago con tarjeta no se completó, que
/// puede volver a inscribir con una solicitud nueva mientras siga abierto el plazo.</param>
/// <param name="InscripcionAbierta">Si sigue abierto el plazo para crear equipos (<c>FechaInscripcion</c>).</param>
public sealed record PagoCopaDto(
    int IdTorneo, string Torneo, IReadOnlyList<FederacionCopaDto> Federaciones, FederacionCopaDto? Federacion,
    IReadOnlyList<EquipoCopaDto> Equipos, bool Disponible, bool ConTarjeta = true, string? Cuenta = null,
    IReadOnlyList<EquipoCopaDto>? Eliminados = null, bool InscripcionAbierta = false);

/// <summary>Federación autonómica en la Copa.</summary>
/// <param name="Id">Federación (<c>IdFederacion</c>, el <c>Grupo2</c> de sus equipos).</param>
/// <param name="Nombre">Nombre (o abreviatura) de la federación.</param>
public sealed record FederacionCopaDto(int Id, string Nombre);

/// <summary>Equipo de una federación en la Copa.</summary>
/// <param name="Id">Equipo (<c>IdEquipo</c>).</param>
/// <param name="Nombre">Nombre del equipo.</param>
/// <param name="Genero">Masculino, Femenino o Mixto.</param>
/// <param name="Categoria">Categoría de la Copa (Primera…Sexta); <c>null</c> si no tiene.</param>
/// <param name="Cuota">Cuota del equipo en euros; <c>null</c> si no tiene.</param>
/// <param name="Pagado">Pagado con tarjeta o con justificante de transferencia.</param>
/// <param name="SePuedePagar">Si se puede marcar para pagarlo.</param>
public sealed record EquipoCopaDto(int Id, string Nombre, string Genero, string? Categoria, decimal? Cuota, bool Pagado, bool SePuedePagar);

/// <summary>Los equipos de una federación que se pagan juntos con tarjeta en la Copa.</summary>
/// <param name="IdFederacion">Federación.</param>
/// <param name="Equipos">Equipos marcados (<c>IdEquipo</c>).</param>
/// <param name="Clave">Clave de la federación en el torneo (<c>CodigoAcceso</c> de su acceso).</param>
public sealed record PagarCopaDto(int IdFederacion, IReadOnlyList<int>? Equipos, string? Clave = null);

/// <summary>Entrar con la clave de la federación para ver sus equipos de la Copa y si están pagados.</summary>
/// <param name="IdFederacion">Federación.</param>
/// <param name="Clave">Clave de la federación en el torneo.</param>
public sealed record AccesoCopaDto(int IdFederacion, string? Clave);
