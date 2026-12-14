using FEP.Contracts.Competicion;

namespace FEP.Contracts.Licencias;

/// <summary>Opción de una lista del formulario de certificados.</summary>
/// <param name="Clave">Valor que se manda (el que guardaba la web antigua en SFEP_Certificados).</param>
/// <param name="Texto">Texto para la persona.</param>
public sealed record OpcionCertificadoDto(string Clave, string Texto);

/// <summary>
/// Formulario de solicitud de certificados (antes Certificados.asp): tipos de certificado y de solicitante, años que se
/// pueden pedir y precios (<c>GET /api/v1/licencias/certificados/formulario</c>).
/// </summary>
/// <param name="Tipos">Licencia, Resultados, Ranking, Sancion u Otros.</param>
/// <param name="Solicitantes">Federado (jugador/a), Silla, Tecnico o Club.</param>
/// <param name="Anios">Años sueltos que se pueden marcar en el de resultados (del actual hacia atrás).</param>
/// <param name="ImporteFederado">Con licencia (o club renovado) de este año.</param>
/// <param name="ImporteNoFederado">Sin licencia de este año.</param>
/// <param name="Disponible">Si se puede pedir y pagar aquí (pasarela configurada).</param>
public sealed record FormularioCertificadosDto(
    IReadOnlyList<OpcionCertificadoDto> Tipos, IReadOnlyList<OpcionCertificadoDto> Solicitantes, IReadOnlyList<int> Anios,
    decimal ImporteFederado, decimal ImporteNoFederado, bool Disponible);

/// <summary>Solicitud de un certificado (<c>POST /api/v1/licencias/certificados</c>).</summary>
/// <param name="TipoCertificado">Clave de <see cref="FormularioCertificadosDto.Tipos"/>.</param>
/// <param name="Anios">Años del certificado de resultados.</param>
/// <param name="HistorialCompleto">Todo el historial (certificado de resultados).</param>
/// <param name="FechaRanking">Fecha del ranking (certificado de ranking; si falta, hoy).</param>
/// <param name="Detalles">Descripción detallada de lo que se pide.</param>
/// <param name="TipoSolicitante">Clave de <see cref="FormularioCertificadosDto.Solicitantes"/>.</param>
/// <param name="Licencia">Número de licencia (jugador/a, silla o técnico/a).</param>
/// <param name="IdClub">Código del club (solicitante club).</param>
/// <param name="DniTutor">DNI del padre, madre o tutor/a (obligatorio si la persona es menor).</param>
/// <param name="Tutor">Nombre del padre, madre o tutor/a (obligatorio si la persona es menor).</param>
/// <param name="Movil">Móvil de contacto.</param>
/// <param name="Email">Email al que se manda el justificante.</param>
public sealed record SolicitarCertificadoDto(
    string? TipoCertificado, IReadOnlyList<int>? Anios, bool HistorialCompleto, DateOnly? FechaRanking, string? Detalles,
    string? TipoSolicitante, int? Licencia, string? IdClub, string? DniTutor, string? Tutor, string? Movil, string? Email);

/// <summary>Solicitud guardada, pendiente de pago, con lo que hay que mandar a Redsys.</summary>
/// <param name="Id">Solicitud (SFEP_Certificados.Id).</param>
/// <param name="Solicitante">Nombre de la persona o del club, para que se compruebe antes de pagar.</param>
/// <param name="Importe">Euros.</param>
/// <param name="Federado">Si se cobra el precio de federado.</param>
/// <param name="Pago">Formulario de Redsys.</param>
public sealed record CertificadoSolicitadoDto(int Id, string Solicitante, decimal Importe, bool Federado, PagoRedsysDto Pago);

/// <summary>Resultado del pago de una solicitud de certificado.</summary>
/// <param name="Id">Solicitud.</param>
/// <param name="Pagado">Pago autorizado por su importe.</param>
/// <param name="TipoCertificado">Texto del tipo de certificado.</param>
/// <param name="Solicitante">Nombre de la persona o del club.</param>
/// <param name="Importe">Euros.</param>
public sealed record PagoCertificadoDto(int Id, bool Pagado, string TipoCertificado, string Solicitante, decimal Importe);
