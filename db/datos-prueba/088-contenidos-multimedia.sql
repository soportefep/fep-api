-- =====================================================================================================================
-- Datos INVENTADOS de contenidos (lote 4). Galerías: completa las de 085 (1 fotos, 2 oculta, 3 vídeos) y añade una de
-- otra federación y una externa. Micrositios: uno publicado (con opción normal, formulario y opción oculta), uno oculto
-- y el 25 (Asamblea).
-- =====================================================================================================================

UPDATE dbo.SFEP_Galeria_Multimedia SET Categoria = 'ABSOLUTO', Imagen = '2030/portada.jpg', NumArchivos = 3, Visitas = 15, Dir = '#' WHERE IdGaleria = 1;
UPDATE dbo.SFEP_Galeria_Multimedia SET Categoria = 'MENORES', Dir = '#' WHERE IdGaleria = 2;
UPDATE dbo.SFEP_Galeria_Multimedia SET Categoria = 'VETERANOS', Imagen = '2030/video.jpg', NumArchivos = 2, Visitas = 4, Dir = '#' WHERE IdGaleria = 3;
GO

INSERT INTO dbo.SFEP_Galeria_Multimedia (Evento, FechaEvento, Visible, Tipo, Fed, Categoria, Imagen, NumArchivos, Visitas, Dir) VALUES
    ('De una federación', '2030-02-01', 'S', 'FOT', 13, 'ABSOLUTO', NULL, 1, 0, '#'),
    ('Álbum externo', '2028-05-05', 'S', 'FOT', 0, 'ABSOLUTO', '2028/ext.jpg', 0, 0, 'https://album.example/fep');
GO

-- Un segundo vídeo guardado solo con el código (lo que pide la gestión).
INSERT INTO dbo.SFEP_Galeria_Multimedia_Archivos (IdGaleria, Orden, Archivo, Subtitulo, Visible, FechaMod) VALUES
    (3, 2, 'dQw4w9WgXcQ', 'Resumen', 'S', '2030-01-07T12:00:00');
GO

INSERT INTO dbo.SFEP_Microsites (IdMicrosite, Microsite, Visible, Borrado, FechaUlt) VALUES
    (7, 'Circuito de prueba', 'S', 'N', '2030-03-01T10:00:00'),
    (8, 'Micrositio oculto', 'N', 'N', NULL),
    (25, 'Asamblea', 'S', 'N', NULL);
GO

INSERT INTO dbo.SFEP_Microsites_Menus (IdMenu, IdMicrosite, Menu, Orden, Tipo, Visible, Borrado) VALUES
    (71, 7, 'Presentación', 1, 'NORMAL', 'S', 'N'),
    (72, 7, 'Inscripción', 2, 'SIMPOSIO', 'S', 'N'),
    (73, 7, 'Oculta', 3, 'NORMAL', 'N', 'N'),
    (81, 8, 'Del oculto', 1, 'NORMAL', 'S', 'N');
GO

INSERT INTO dbo.SFEP_Microsites_Posts (IdMicrosite, IdMenu, Subtitulo, Post, Visible, Borrado) VALUES
    (7, 71, 'Bienvenida', '<p>Texto <b>del</b> circuito</p><script>alert(1)</script>', 'S', 'N'),
    (7, 71, 'Segunda publicación', '<p>No sale: solo la primera</p>', 'S', 'N'),
    (7, 71, 'Borrada', '<p>Borrada</p>', 'S', 'S');
GO

INSERT INTO dbo.SFEP_Microsites_Archivos (IdPost, Archivo, Link, Icono) VALUES
    (1, 'Bases', 'bases circuito.pdf', 'pdf'),
    (1, 'Web', 'https://circuito.example', 'web'),
    (3, 'De la borrada', 'borrada.pdf', 'pdf');
GO
