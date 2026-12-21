namespace FEP.Contracts.Competicion;

/// <summary>La Copa para mandar el Excel de posibles clasificados.</summary>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="FinInscripcion">Cierre de la inscripción (hora de Madrid); <c>null</c> si no consta.</param>
/// <param name="Abierta">Si todavía se puede mandar (hasta el cierre de la inscripción).</param>
public sealed record ExcelCopaDto(int IdTorneo, string Torneo, DateTime? FinInscripcion, bool Abierta);

/// <summary>Excel de posibles clasificados recibido y mandado a competición.</summary>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Federacion">La federación de la clave.</param>
/// <param name="Enviado">Cuándo (hora de Madrid).</param>
/// <param name="CopiaFederacion">Si la federación ha recibido copia (tiene un email válido en su preinscripción).</param>
public sealed record ExcelCopaEnviadoDto(int IdTorneo, string Torneo, string Federacion, DateTime Enviado, bool CopiaFederacion);
