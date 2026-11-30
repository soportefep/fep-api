-- =====================================================================================================================
-- Datos INVENTADOS de noticias (lote 3). Completa las de 085 (5001–5006) y añade otras de listado: pádel adaptado,
-- Mujer y Pádel, una borrada y una de otra web, con hashtags, adjuntos y un cuerpo con <script>.
-- =====================================================================================================================

UPDATE dbo.SFEP_Noticias SET Adaptado = 'N', MujerYPadel = 'N', TipoNoticia = 2, Visitas = 10, Etiquetas = 'Absoluto ,Menores',
    Noticia = '<p>Cuerpo <b>uno</b></p><script>alert(1)</script>', Foto1 = 'grande.jpg', Plantilla = 1, FechaMod = '2030-03-05T12:00:00'
WHERE IdNoticia = 5001;
UPDATE dbo.SFEP_Noticias SET Adaptado = 'N', MujerYPadel = 'S', TipoNoticia = 1, Visitas = 3, Etiquetas = 'Veteranos' WHERE IdNoticia = 5002;
UPDATE dbo.SFEP_Noticias SET Adaptado = 'N', MujerYPadel = 'N', TipoNoticia = 0, Visitas = 0, Etiquetas = 'Menores Absoluto' WHERE IdNoticia = 5003;
GO

INSERT INTO dbo.SFEP_Noticias (IdNoticia, Fecha, Titulo, DescriCorta, Foto, Link, Ventana, Destacada, Orden, Visible, Borrado, Site,
                               TipoNoticia, Visitas, Etiquetas, Adaptado, MujerYPadel) VALUES
    (5101, '2029-06-01T09:00:00', 'Noticia de 2029', NULL, NULL, 'noticia.asp?Idnoticia=5101', '_parent', 'N', 0, 'S', 'N', 'FEP', 2, 1, 'Menores', 'N', 'N'),
    (5102, '2030-02-01T09:00:00', 'Pádel adaptado', NULL, NULL, '#', '_parent', 'N', 0, 'S', 'N', 'FEP', 2, 1, NULL, 'S', 'N'),
    (5103, '2030-02-02T09:00:00', 'Borrada', NULL, NULL, '#', '_parent', 'N', 0, 'S', 'S', 'FEP', 2, 1, 'Menores', 'N', 'N'),
    (5104, '2030-02-03T09:00:00', 'De Galicia', NULL, NULL, '#', '_parent', 'N', 0, 'S', 'N', 'GAL', 2, 1, 'Menores', 'N', 'N');
GO

INSERT INTO dbo.SFEP_Noticias_Archivos (IdNoticia, Icono, Archivo, Link) VALUES
    (5001, 'pdf', 'bases.pdf', 'Bases del torneo'),
    (5001, 'web', 'https://torneo.example', 'Web del torneo'),
    (5104, 'pdf', 'galicia.pdf', 'De otra web');
GO

-- 5001 y 5101 comparten hashtag; 5003 está en el «1» (el que usa la web para las que no tienen).
INSERT INTO dbo.SFEP_Noticias_Hastag (IdNoticia, Hastag) VALUES
    (5001, 'CTO-MENORES'), (5101, 'CTO-MENORES'), (5103, 'CTO-MENORES'), (5104, 'CTO-MENORES'), (5003, '1');
GO

INSERT INTO dbo.SFEP_Noticias_Etiquetas (Etiqueta) VALUES ('Menores '), ('Absoluto'), ('Veteranos'), (NULL);
GO
