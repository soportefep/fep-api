-- =====================================================================================================================
-- Datos INVENTADOS para los tests de Formación. Los tests consultan con «ahora» = 27/11/2026 12:00 (hora de Madrid).
-- Deben salir, en este orden: 'Juez Prueba', 'Entrenador N2 Prueba', 'Foco Prueba'. El resto no.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Formacion_Calendario
    (Titulo, Categoria, FechaIni, FechaFin, Lugar, Localidad, FechaInscripcion, AbiertaInscripcion, Borrado, Federacion) VALUES
    ('Foco Prueba',                 'Foco',         '2027-02-01', '2027-02-02', 'Sede Inventada', 'Madrid',  '2027-01-20 23:59', 'S', 'N', 0),
    ('Juez Prueba',                 'Juez',         '2026-12-10', '2026-12-10', 'ON LINE  ',      'ON LINE', '2026-11-27 12:30', 'S', 'N', 0),  -- cierra hoy a las 12:30; espacios al final
    ('Entrenador N2 Prueba',        'EntrenadorN2', '2027-01-10', '2027-01-15', NULL,             NULL,      '2026-12-31 00:00', 'S', 'N', 0),  -- grupo monitor; sin lugar
    ('Cerrado Prueba',              'Monitor',      '2027-01-10', '2027-01-15', NULL,             NULL,      '2027-01-01 00:00', 'N', 'N', 0),  -- inscripción no abierta
    ('Plazo Vencido Prueba',        'Monitor',      '2026-12-01', '2026-12-02', NULL,             NULL,      '2026-11-27 11:59', 'S', 'N', 0),  -- cerró hace un minuto
    ('Borrado Prueba',              'Juez',         '2027-01-10', '2027-01-15', NULL,             NULL,      '2027-01-01 00:00', 'S', 'S', 0),  -- borrado
    ('Autonomico Prueba',           'Juez',         '2027-01-10', '2027-01-15', NULL,             NULL,      '2027-01-01 00:00', 'S', 'N', 13), -- de una federación autonómica
    ('Otra Categoria Prueba',       'Seminario',    '2027-01-10', '2027-01-15', NULL,             NULL,      '2027-01-01 00:00', 'S', 'N', 0);  -- categoría fuera de los tres grupos
GO
