namespace FEP.Contracts.Federacion;

/// <summary>Federación (<c>GET /api/v1/federacion/federaciones</c>): 0 = FEP, 1–22 = autonómicas.</summary>
/// <param name="Id">Identificador de la federación.</param>
/// <param name="Nombre">Nombre oficial.</param>
/// <param name="Abreviatura">Abreviatura (p. ej. <c>MAD</c>).</param>
/// <param name="IdComunidad">Comunidad autónoma de la federación.</param>
/// <param name="Web">Web de la federación, con esquema; <c>null</c> si no tiene.</param>
/// <param name="BanderaUrl">Bandera o escudo (la misma que en su ficha).</param>
public sealed record FederacionDto(int Id, string Nombre, string? Abreviatura, int? IdComunidad, string? Web, string BanderaUrl);
