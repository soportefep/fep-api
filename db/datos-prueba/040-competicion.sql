-- =====================================================================================================================
-- Datos INVENTADOS para los tests del módulo Competición. Ningún torneo ni dato es real.
-- Los torneos 1001–1006 (de 010-clubes y 030-rankings) no tienen tipo ni liga: no salen en estos listados.
-- =====================================================================================================================

-- Torneos de 2026 (federación 13 salvo que se diga otra).
INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Club, Ciudad, Liga, Borrado, Visible, [Año]) VALUES
    (2001, 13, 'Open Prueba Madrid',     '2026-12-12', '2026-12-14', '2026-12-09T23:59:00', 'PADEL', 'PAREJAS', '0280001', 'Madrid ', 'N', 'N', 'S', 2026),
    (2002, 13, 'Liga Equipos Prueba',    '2026-10-10', '2027-03-01', '2026-10-01T12:00:00', 'PADEL', 'EQUIPOS', '0280002', 'Alcobendas', 'S', 'N', 'S', 2026),   -- liga
    (2003, 13, 'Torneo Oculto',          '2026-09-01', '2026-09-02', '2026-08-25T10:00:00', 'PADEL', 'PAREJAS', NULL,      NULL,      'N', 'N', 'N', 2026),   -- no visible
    (2004, 13, 'Torneo Sin Club',        '2026-03-08', '2026-03-10', '2026-03-01T09:05:00', 'PADEL', 'PAREJAS', NULL,      NULL,      'N', 'N', 'S', 2026),   -- terminado
    (2005, 0,  'Campeonato FEP Prueba',  '2026-04-28', '2026-05-01', '2026-04-20T20:00:00', 'PADEL', 'PAREJAS', NULL,      'Sevilla', 'N', 'N', 'S', 2026),   -- FEP, terminado
    (2006, 1,  'Torneo Andaluz Prueba',  '2026-02-01', '2026-02-02', '2026-01-25T20:00:00', 'PADEL', 'PAREJAS', NULL,      'Málaga',  'N', 'N', 'S', 2026),   -- otra federación
    (2007, 13, 'Torneo Borrado Prueba',  '2026-01-10', '2026-01-11', '2026-01-05T20:00:00', 'PADEL', 'PAREJAS', NULL,      NULL,      'N', 'S', 'S', 2026);   -- borrado
GO

-- Categorías del torneo 2001: absoluta en los dos géneros (se agrupa), cadete con descripción y alevín sin ella.
INSERT INTO dbo.SFEP_Torneos_Desglose (IdPrueba, Tipo, Descripcion, Genero, AnoMin, AnoMax) VALUES
    (2001, 'ABSOLUTO', NULL,     'M', 1900, 2012),
    (2001, 'ABSOLUTO', NULL,     'F', 1900, 2012),
    (2001, 'CADETE',   'Cadete', 'M', 2009, 2010),
    (2001, 'ALEVIN',   '',       'M', 2015, 2016);
GO

INSERT INTO dbo.SFEP_CategoriasMenores (Texto, AnoInicial) VALUES ('CADETE', 2009), ('ALEVIN', 2015);
GO

-- Calendario de la federación 13: una prueba oculta, una sin fecha de inicio y una de 2025 (no salen en 2026).
INSERT INTO dbo.SFEP_Calendario_Categorias (Idcategoria, Categoria) VALUES (1, 'ABSOLUTO'), (2, 'Categoría Menores');
GO

INSERT INTO dbo.SFEP_Calendario ([Año], Federacion, Categoria, FechaIni, FechaFin, Campeonato, Sede, Visible) VALUES
    (2026, 13, 1, '2026-05-01', '2026-05-03', 'Campeonato Autonómico Absoluto', 'Madrid', 'S'),
    (2026, 13, 2, '2026-03-01', NULL,         'Copa Menores',                   'Alcobendas', 'S'),   -- sin fecha de fin
    (2026, 13, 1, '2026-06-01', '2026-06-02', 'Prueba Oculta',                  'Madrid', 'N'),
    (2026, 13, 1, NULL,         NULL,         'Prueba Sin Fecha',               'Madrid', 'S'),
    (2025, 13, 1, '2025-05-01', '2025-05-03', 'Campeonato 2025',                'Madrid', 'S'),
    (2026, 1,  1, '2026-05-01', '2026-05-03', 'Campeonato Andaluz',             'Sevilla', 'S');
GO
