-- =====================================================================================================================
-- Datos INVENTADOS de contenidos (lote 1). Incluyen casos límite: contenido oculto, borrado, de otra web o federación,
-- HTML con <script>, comillas guardadas como «``», enlaces relativos de la web antigua y sin esquema.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Federaciones_Archivos (Federacion, Archivo, Descripcion, Calendario, QuienMod, FechaMod) VALUES
    (1, 'Calendario 2030.pdf', 'Calendario temporada 2030 ', 'S', 7, '2030-01-10'),
    (1, 'normativa.pdf',       'Normativa "competición"',    'N', 7, '2030-01-11'),
    (1, 'antiguo.pdf',         NULL,                         NULL, 3, '2029-05-01'),
    (13, 'madrid.pdf',         'Documento de Madrid',        'N', 9, '2030-02-01');
GO

INSERT INTO dbo.SFEP_Noticias (IdNoticia, Fecha, Titulo, DescriCorta, Foto, Link, Ventana, Destacada, Orden, Visible, Borrado, Site) VALUES
    (5001, '2030-03-01T10:00:00', 'Primera ``destacada``', 'Resumen <b>uno</b>', '1111111111.jpg', 'noticia.asp?Idnoticia=5001', '_parent', 'S', 2, 'S', 'N', 'FEP'),
    (5002, '2030-03-02T10:00:00', 'Segunda destacada', NULL, '2222222222.jpg', 'https://externa.example/nota', '_blank', 'S', 1, 'S', 'N', 'FEP'),
    (5003, '2030-03-03T10:00:00', 'Solo titular', NULL, NULL, '#', '_parent', 'S', 3, 'S', 'N', 'FEP'),
    (5004, '2030-03-04T10:00:00', 'Oculta', NULL, NULL, '#', '_parent', 'S', 4, 'N', 'N', 'FEP'),
    (5005, '2030-03-05T10:00:00', 'De Canarias', NULL, NULL, '#', '_parent', 'S', 1, 'S', 'N', 'CAN'),
    (5006, '2030-03-06T10:00:00', 'Fuera de portada', NULL, NULL, '#', '_parent', 'S', 0, 'S', 'N', 'FEP');
GO

INSERT INTO dbo.SFEP_Banners (Banner, Texto, Imagen, Link, Ventana, Orden, Tipo, Visible, Borrado, Portal) VALUES
    ('Campeonato de España', '06 NOV - 8 NOV <script>alert(1)</script><b>ZARAGOZA</b>', 'cto.jpg', 'Camp_Equipos.asp?Id=1', '_blank ', 2, 'Evento', 'S', 'N', 'FEP'),
    ('Open de prueba',       NULL,                                                      'open.jpg', 'https://inscripciones.example', '_parent', 1, 'Evento', 'S', 'N', 'FEP'),
    ('Evento oculto',        NULL,                                                      'x.jpg', '#', '_parent', 3, 'Evento', 'N', 'N', 'FEP'),
    ('Consejo Superior',     NULL,                                                      'csd.png', 'https://csd.example', '_blank', 1, 'Interes', 'S', 'N', 'FEP'),
    ('Pádel adaptado',       NULL,                                                      'adaptado.jpg', 'Padel-Adaptado.asp', '_parent', 1, 'Destacado', 'S', 'N', 'FEP'),
    ('De Canarias',          NULL,                                                      'can.jpg', '#', '_parent', 1, 'Evento', 'S', 'N', 'CAN');
GO

INSERT INTO dbo.SFEP_Avisos (Fecha, Aviso, Link, Ventana, Visible, Borrado, Portal) VALUES
    ('2030-03-10T09:30:00', 'Cierre de <a href="javascript:alert(1)" onclick="x()">licencias</a>', 'Licencias_Intro.asp', '_parent', 'S', 'N', 'FEP'),
    ('2030-03-12T18:00:00', 'Aviso de las dos webs', NULL, NULL, 'S', 'N', 'AMB'),
    ('2030-03-11T08:00:00', 'Aviso de Canarias', NULL, NULL, 'S', 'N', 'CAN'),
    ('2030-03-13T08:00:00', 'Aviso borrado', NULL, NULL, 'S', 'S', 'FEP');
GO

INSERT INTO dbo.SFEP_Patrocinadores (Patrocinador, Logo, Link, Orden, Ver, Borrado, Federacion, Tipo) VALUES
    ('Marca Uno', 'marca1.png', 'www.marca1.example', 2, 'S', 'N', 0, 'P'),
    ('Colabora', 'colabora.png', 'https://colabora.example', 1, 'S', 'N', 0, 'C'),
    ('Oculto', 'oculto.png', 'oculto.example', 3, 'N', 'N', 0, 'P'),
    ('De una federación', 'fed.png', 'fed.example', 1, 'S', 'N', 13, 'P');
GO

INSERT INTO dbo.SFEP_Galeria_Multimedia (Evento, FechaEvento, Visible, Tipo, Fed) VALUES
    ('Campeonato de prueba', '2029-12-20', 'S', 'FOT', 0),
    ('Galería oculta', '2030-01-05', 'N', 'FOT', 0),
    ('Vídeos', '2030-01-06', 'S', 'VID', 0);
GO

INSERT INTO dbo.SFEP_Galeria_Multimedia_Archivos (IdGaleria, Orden, Archivo, Subtitulo, Visible, FechaMod) VALUES
    (1, 1, 'final 1.jpg', 'Final', 'S', '2030-01-02T12:00:00'),
    (1, 2, 'podio.jpg', 'Podio', 'S', '2030-01-03T12:00:00'),
    (1, 3, 'oculta.jpg', 'Foto oculta', 'N', '2030-01-04T12:00:00'),
    (2, 1, 'de-galeria-oculta.jpg', NULL, 'S', '2030-01-05T12:00:00'),
    (3, 1, 'https://www.youtube.com/embed/abc', 'Vídeo', 'S', '2030-01-06T12:00:00');
GO

INSERT INTO dbo.SFEP_Web_Menu (IdOpcion, Site, Opcion, Orden, Link, Ventana, Icono, Nivel, Origen) VALUES
    (10, 'FEP', 'Federación', 1, '#', '_parent', NULL, 1, NULL),
    (11, 'FEP', 'Órganos de gobierno', 2, 'Organos_De_Gobierno', '_parent', NULL, 2, 10),
    (12, 'FEP', 'Estatutos', 1, 'Documentos_Estatutos.asp', '_parent', NULL, 2, 10),
    (20, 'FEP', 'Tienda', 2, 'https://tienda.example', '_blank', 'tienda.png', 1, NULL),
    (30, 'CAN', 'Canarias', 1, '#', '_parent', NULL, 1, NULL);
GO

INSERT INTO dbo.SFEP_Web_RS (Red, URLRED, Icono, Orden) VALUES
    ('Instagram', 'https://instagram.example/fep', 'instagram.png', 2),
    ('X', 'https://x.example/fep', 'x.png', 1);
GO
