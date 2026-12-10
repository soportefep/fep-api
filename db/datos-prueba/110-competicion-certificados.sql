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

-- Parejas: un torneo (7211) del mismo club con una pareja (jugador 1 con las cláusulas firmadas, jugador 2 sin firmar) y
-- una pareja borrada. Los jugadores son los de las fichas de arriba (las mismas claves).
INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Club) VALUES
    (7211, 731, 0, 'Cto. Parejas Certificado Prueba', '2031-05-08', '2031-05-10', '2031-04-20T12:00:00', 'ABSOLUTO', 'PAREJAS', 'N', 'N', 'S', 2031, '0280001');
GO

INSERT INTO dbo.SFEP_Inscripciones (IdPrueba, Jug1_Licencia, Jug2_Licencia, Borrado, Genero, Categoria,
    Jug1_Nombre, Jug1_Apellido1, Jug1_Apellido2, Jug1_DNI, AceptaLOPDJug1, Jug2_Nombre, Jug2_Apellido1, Jug2_Apellido2, Jug2_DNI, AceptaLOPDJug2) VALUES
    (7211, 990201, 990202, 'N', 'X', 'ABSOLUTO', 'Rosa', 'Firmada', 'Prueba', '00000001R', 'S', 'Tomas', 'Sinfirma', 'Prueba', '00000002W', NULL),
    (7211, 990201, 990202, 'S', 'X', 'ABSOLUTO', 'Rosa', 'Firmada', 'Prueba', '00000001R', 'S', 'Tomas', 'Sinfirma', 'Prueba', '00000002W', 'S');
GO

-- Sorteo hecho (el certificado sale después del sorteo): una línea de cuadro en cada torneo (IdTorneo + IdFederacion).
INSERT INTO dbo.SFEP_Torneos_Cuadros (IdTorneo, IdFederacion, Categoria, Genero, Cuadro, Nivel) VALUES
    (721, 0, 'CAT35', 'M', 'Final', 1),
    (731, 0, 'ABSOLUTO', 'X', 'Final', 1);
GO

-- «Solicita tu clave»: DNI, fecha de nacimiento y email (inventados) de las fichas; una sin clave todavía y otra sin email.
UPDATE dbo.SFEP_Fichas SET DNI = '00000001R', Email = 'rosa.prueba@example.test' WHERE LicenciaJugador = 990201;
GO
INSERT INTO dbo.SFEP_Fichas (LicenciaJugador, Nombre, Apellido1, Apellido2, Genero, FechaNac, DNI, Email, ClaveMod) VALUES
    (990205, 'Sara',  'Sinclave', 'Prueba', 'F', '15/03/1990', '00000005M', 'sara.prueba@example.test', NULL),
    (990206, 'Pablo', 'Sinemail', 'Prueba', 'M', '20/06/1992', '00000006Y', NULL, NULL);
GO
