-- =====================================================================================================================
-- Datos INVENTADOS para los certificados: un torneo por equipos (7201) del club 0280001 con un equipo y tres jugadores
-- (con autorizaciones firmadas, sin firmar y borrado) y un equipo borrado. Las claves personales, inventadas.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Club) VALUES
    (7201, 721, 0, 'Cto. Equipos Certificado Prueba', '2031-05-08', '2031-05-10', '2031-04-20T12:00:00', 'VETERANOS', 'EQUIPOS', 'N', 'N', 'S', 2031, '0280001');
GO

INSERT INTO dbo.SFEP_Inscripciones_Equipos (IdEquipo, IdPrueba, Equipo, NombreEquipo, Aceptado, Borrado, Genero) VALUES
    (72011, 7201, '0280001', 'Equipo Certificado', 'S', 'N', 'M'),
    (72012, 7201, '0280002', 'Equipo Borrado',     'S', 'S', 'M');
GO

INSERT INTO dbo.SFEP_Inscripciones_Equipos_Jugadores (IdEquipo, NumLicencia, Nombre, Apellido1, Apellido2, Categoria, Puntos, DNI, Borrado, FechaAceptacion) VALUES
    (72011, 990201, 'Rosa',  'Firmada',  'Prueba', 'CAT35', 10, '00000001R', 'N', '2031-04-25T10:00:00'),
    (72011, 990202, 'Tomas', 'Sinfirma', 'Prueba', 'CAT35', 5,  '00000002W', 'N', NULL),
    (72011, 990203, 'Borja', 'Borrado',  'Prueba', 'CAT35', 1,  '00000003A', 'S', '2031-04-25T10:00:00'),
    (72012, 990204, 'Eva',   'Equipo',   'Borrado', 'CAT35', 1, '00000004G', 'N', '2031-04-25T10:00:00');
GO

INSERT INTO dbo.SFEP_Fichas (LicenciaJugador, Nombre, Apellido1, Apellido2, Genero, FechaNac, ClaveMod) VALUES
    (990201, 'Rosa',  'Firmada',  'Prueba', 'F', '01/01/1985', 'ClaveR1'),
    (990202, 'Tomas', 'Sinfirma', 'Prueba', 'M', '01/01/1984', 'ClaveT2');
GO
