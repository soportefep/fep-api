namespace FEP.Contracts.Competicion;

/// <summary>
/// Pago con tarjeta de un torneo por equipos, listo para mandar a Redsys: la preinscripción del club o la cuota de un equipo.
/// </summary>
/// <param name="Tipo"><c>preinscripcion</c> o <c>equipo</c>.</param>
/// <param name="Id">La preinscripción (<c>IdAcceso</c>) o el equipo (<c>IdEquipo</c>).</param>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Concepto">Qué se paga: «Preinscripción de {club}» o «Cuota del equipo {nombre}».</param>
/// <param name="Importe">Euros.</param>
/// <param name="Pago">Formulario de Redsys.</param>
public sealed record PagoEquiposDto(string Tipo, int Id, int IdTorneo, string Torneo, string Concepto, decimal Importe, PagoRedsysDto Pago);

/// <summary>Cómo ha quedado el pago tras volver de Redsys.</summary>
/// <param name="Tipo"><c>preinscripcion</c> o <c>equipo</c>.</param>
/// <param name="Id">La preinscripción (<c>IdAcceso</c>) o el equipo (<c>IdEquipo</c>).</param>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Concepto">Qué se ha pagado.</param>
/// <param name="Importe">Euros.</param>
/// <param name="Pagado">Si consta pagado (Redsys lo ha autorizado por ese importe, ahora o antes).</param>
public sealed record PagoEquiposHechoDto(string Tipo, int Id, int IdTorneo, string Torneo, string Concepto, decimal Importe, bool Pagado);

/// <summary>La preinscripción del club en la zona del club: lo que costó y si ya está pagada.</summary>
/// <param name="Id">Preinscripción (<c>IdAcceso</c>).</param>
/// <param name="Importe">Euros (<c>Precio</c>); <c>null</c> si no consta.</param>
/// <param name="Pagada">Pagada con tarjeta (o por transferencia, si la FEP la ha anotado).</param>
/// <param name="SePuedePagar">Si se puede pagar con tarjeta desde la web (sin pagar, con importe y torneo de la FEP).</param>
public sealed record PreinscripcionPagoDto(int Id, decimal? Importe, bool Pagada, bool SePuedePagar);
