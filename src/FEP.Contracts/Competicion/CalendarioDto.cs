namespace FEP.Contracts.Competicion;

// Calendario de competiciones de la web (Calendario.asp; docs/web-antigua/competicion.md, lote 1).

/// <summary>Calendario de una federación y un año (<c>GET /api/v1/competicion/calendario</c>).</summary>
/// <param name="Federacion">Federación (0 = FEP, 1–99 autonómicas).</param>
/// <param name="Anio">Año del calendario.</param>
/// <param name="Documentos">Ficheros del calendario de la FEP (solo en la federación 0).</param>
/// <param name="SolicitudOrganizacionAbierta">Si está abierto el plazo para pedir la organización de torneos de la FEP.</param>
/// <param name="Pruebas">Pruebas visibles con fecha de inicio, por fecha.</param>
public sealed record CalendarioDto(
    int Federacion, int Anio, DocumentosCalendarioDto? Documentos, bool SolicitudOrganizacionAbierta, IReadOnlyList<PruebaCalendarioDto> Pruebas);

/// <summary>Ficheros del calendario de la FEP que sube la gestión.</summary>
/// <param name="CalendarioUrl">Calendario en PDF.</param>
/// <param name="Actualizado">Fecha en la que se subió el calendario.</param>
/// <param name="LicitacionUrl">Documento de la licitación de torneos (la web antigua lo enlaza como «Descarga del Calendario»).</param>
/// <param name="CalendarioLicitacionUrl">Calendario de los torneos que se licitan.</param>
public sealed record DocumentosCalendarioDto(string? CalendarioUrl, DateTime? Actualizado, string? LicitacionUrl, string? CalendarioLicitacionUrl);

/// <summary>Prueba del calendario.</summary>
/// <param name="Id">Identificador de la prueba en el calendario.</param>
/// <param name="FechaInicio">Primer día.</param>
/// <param name="FechaFin">Último día, si se sabe.</param>
/// <param name="Campeonato">Nombre del campeonato.</param>
/// <param name="IdCategoria">Categoría del calendario (ver <c>/calendario/categorias</c>).</param>
/// <param name="Categoria">Texto de la categoría.</param>
/// <param name="Sede">Sede, si se sabe.</param>
/// <param name="IdTorneo">Torneo con su página (<c>/competicion/torneos/{id}</c>), si lo tiene.</param>
/// <param name="Grupos">Grupos de la prueba: <c>absoluto</c>, <c>menores</c>, <c>veteranos</c>, <c>silla</c>. Puede tener varios (Absoluta y Veteranos) o ninguno (Sub 23, Autonómico).</param>
public sealed record PruebaCalendarioDto(
    int Id, DateOnly FechaInicio, DateOnly? FechaFin, string Campeonato, int? IdCategoria, string? Categoria, string? Sede, int? IdTorneo,
    IReadOnlyList<string> Grupos);

/// <summary>Categoría del calendario.</summary>
/// <param name="Id">Identificador.</param>
/// <param name="Nombre">Texto que pinta la web.</param>
/// <param name="Clave">Clave corta (la que filtra <c>Calendario</c> de la API antigua).</param>
/// <param name="Grupos">Grupos de la categoría: <c>absoluto</c>, <c>menores</c>, <c>veteranos</c>, <c>silla</c> (varios o ninguno).</param>
public sealed record CategoriaCalendarioDto(int Id, string Nombre, string? Clave, IReadOnlyList<string> Grupos);
