-- =====================================================================================================================
-- Datos INVENTADOS de la gestión nueva. Usuarios: uno bueno de la FEP, uno de Canarias, uno dado de baja, uno borrado,
-- dos con el mismo usuario y clave (no entra ninguno) y uno con la federación mal escrita. Las noticias que escriben los
-- tests son de la web «PRU» (solo de pruebas), para no mover las destacadas de la FEP que comprueban otros tests.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Usuarios (IdUsuario, usuario, clave, NombreUsuario, email, Federacion, activo, bORRADO) VALUES
    (9001, 'prueba.fep', 'Clave-Gestion-1', 'Persona de Comunicación', ' comunicacion@ejemplo.es ', '0', 'S', 'N'),
    (9002, 'prueba.can', 'clave-can', NULL, 'web@ejemplo-can.es', ' 13', 's', NULL),
    (9003, 'prueba.baja', 'clave-baja', 'De baja', 'baja@ejemplo.es', '0', 'N', 'N'),
    (9004, 'prueba.borrado', 'clave-borrado', 'Borrado', 'borrado@ejemplo.es', '0', 'S', 'S'),
    (9005, 'repetido', 'clave-rep', 'Uno', 'uno@ejemplo.es', '0', 'S', 'N'),
    (9006, 'repetido', 'clave-rep', 'Otro', 'otro@ejemplo.es', '0', 'S', 'N'),
    (9007, 'prueba.rara', 'clave-rara', 'Federación rara', 'rara@ejemplo.es', 'x', 'S', 'N');
GO

INSERT INTO dbo.SFEP_Usuarios_Permisos (IdUsuario, IdOpcion, Permiso) VALUES
    (9001, '7-1', 'S'), (9001, '3-2', 'S'), (9001, '7-2', 'N'),
    (9002, ' 7-1', 's');
GO

INSERT INTO dbo.SFEP_Web (IdApartado, Apartado, Link, Site) VALUES
    (9101, 'Licencias', 'Licencias.asp', 'PRU'),
    (9102, 'Apartado de otra web', 'Otra.asp', 'GAL');
GO

-- Noticias de la web de pruebas: dos destacadas (orden 1 y 2), una sin destacar con hashtags y un adjunto, una borrada.
INSERT INTO dbo.SFEP_Noticias (IdNoticia, Fecha, Ano, Titulo, DescriCorta, Foto, Link, Ventana, Destacada, Orden, Visible, Borrado, Site,
                               TipoNoticia, Etiquetas, Noticia, Torneo, Plantilla) VALUES
    (9201, '2031-03-01T10:00:00', 2031, 'Destacada uno', 'Entradilla', 'uno.jpg', 'noticia.asp?Idnoticia=9201', '_parent', 'S', 1, 'S', 'N', 'PRU', 2, 'Absoluto', '<p>Uno</p>', NULL, 0),
    (9202, '2031-03-02T10:00:00', 2031, 'Destacada dos', NULL, 'dos.jpg', 'noticia.asp?Idnoticia=9202', '_parent', 'S', 2, 'S', 'N', 'PRU', 2, NULL, '<p>Dos</p>', NULL, 1),
    (9203, '2030-05-01T10:00:00', 2030, 'Con torneo', NULL, NULL, 'Prueba_UltimaHora.asp?IdTorneo=9301', '_parent', 'N', 0, 'N', 'N', 'PRU', 3, NULL, '<p>Tres</p>', 9301, 5),
    (9204, '2031-01-01T10:00:00', 2031, 'Borrada', NULL, 'b.jpg', '#', '_parent', 'S', 3, 'S', 'S', 'PRU', 2, NULL, NULL, NULL, 0);
GO

INSERT INTO dbo.SFEP_Noticias_Hastag (IdNoticia, Hastag) VALUES (9203, 'PrimerHashtag'), (9203, 'SegundoHashtag');
INSERT INTO dbo.SFEP_Noticias_Archivos (IdNoticia, Icono, Archivo, Link) VALUES (9203, 'pdf', 'bases.pdf', 'Bases');
GO

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdFederacion, Torneo, FechaFin, Ciudad) VALUES
    (9301, 0, 'Torneo de pruebas', '2031-04-12T00:00:00', 'Mérida');
GO
