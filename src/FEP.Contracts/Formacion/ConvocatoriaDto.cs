namespace FEP.Contracts.Formacion;

/// <summary>
/// Acción formativa con inscripción abierta. Respuesta de <c>GET /api/v1/formacion/convocatorias</c>; misma forma que
/// la API de web-fep-002 (la consumen la portada de la web y su mock <c>formacion-convocatorias.json</c>).
/// </summary>
/// <param name="Categoria">Grupo: <c>monitor</c>, <c>foco</c> o <c>juez</c>.</param>
/// <param name="TipoCurso">Tipo original del curso (p. ej. <c>EntrenadorN2</c>).</param>
/// <param name="Titulo">Nombre del curso.</param>
/// <param name="FechaInicio">Primer día.</param>
/// <param name="FechaFin">Último día.</param>
/// <param name="Lugar">Instalación o sede.</param>
/// <param name="Localidad">Localidad.</param>
/// <param name="FechaLimiteInscripcion">Tope de inscripción, en fecha y hora de España (sin zona, como en la API actual).</param>
public sealed record ConvocatoriaDto(
    string Categoria,
    string TipoCurso,
    string Titulo,
    DateOnly? FechaInicio,
    DateOnly? FechaFin,
    string? Lugar,
    string? Localidad,
    DateTime FechaLimiteInscripcion);
