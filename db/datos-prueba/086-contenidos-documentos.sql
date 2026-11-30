-- =====================================================================================================================
-- Datos INVENTADOS de contenidos (lote 2): documentos de varias categorías (uno de otra federación) y circulares
-- (una oculta, una borrada, una con «%» en el asunto).
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Web_Apartados_Archivos (Pagina, TextoArchivo, Archivo, Icono, Revision, Linka, Site) VALUES
    ('normativa',     'Normativa de <b>competición</b>', 'normativa 2030.pdf', 'PDF', '2030-01', NULL, 'FEP'),
    ('normativa',     'Normativa antigua',               'normativa 2029.pdf', 'pdf', '2029-01', NULL, 'FEP'),
    ('reglamento',    'Reglamento de juego',             'reglamento.pdf',     'pdf', '2028',    NULL, 'FEP'),
    ('reglamento',    'Anexo al reglamento',             'anexo.pdf',          'pdf', '2030',    NULL, 'FEP'),
    ('mantenimiento', 'Mantenimiento de pistas',         'pistas.pdf',         'pdf', '2027',    NULL, 'FEP'),
    ('mantenimiento', 'De otra federación',              'otra.pdf',           'pdf', '2030',    NULL, 'CAN'),
    ('dopaje',        'Lista de sustancias',             'dopaje.pdf',         'pdf', '2030',    NULL, 'FEP');
GO

INSERT INTO dbo.SFEP_Circulares (Mes, Ano, Fecha, Nombre, Contenido, Linka, Visible, Borrado) VALUES
    (1, 2030, '2030-01-15', 'CIRCULAR 01-2030-SG', 'Calendario de la temporada', 'CIRCULAR 01-2030-SG.pdf', 'S', 'N'),
    (2, 2030, '2030-02-20', 'CIRCULAR 02-2030-SG', 'Descuento del 10% en licencias', 'CIRCULAR 02-2030-SG.pdf', 'S', 'N'),
    (11, 2029, '2029-11-30', 'CIRCULAR 18-2029-SG', 'Cuotas 2030', 'CIRCULAR 18-2029-SG.pdf', 'S', 'N'),
    (3, 2030, '2030-03-01', 'CIRCULAR OCULTA', 'No sale', 'oculta.pdf', 'N', 'N'),
    (3, 2030, '2030-03-02', 'CIRCULAR BORRADA', 'No sale', 'borrada.pdf', 'S', 'S');
GO
