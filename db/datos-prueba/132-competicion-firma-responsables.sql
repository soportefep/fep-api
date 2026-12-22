-- =====================================================================================================================
-- Datos INVENTADOS para la firma y los certificados del capitán/a, los coach y los jueces-árbitros (esquema 130): un
-- torneo por equipos (7221) cerrado y sorteado con dos equipos. El técnico 990301 es coach del primero (hueco 1) y del
-- segundo (hueco 2); el 990302 es coach 3 del primero y ya ha firmado. El capitán/a del primero tiene licencia de
-- jugador (990201, la ficha de 110). Dos jueces-árbitros asignados (uno borrado). Claves y códigos, inventados.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Club) VALUES
    (7221, 741, 0, 'Cto. Equipos Responsables Prueba', '2031-06-12', '2031-06-14', '2031-05-20T12:00:00', 'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'S', 2031, '0280001');
GO

INSERT INTO dbo.SFEP_Inscripciones_Equipos (IdEquipo, IdPrueba, Equipo, NombreEquipo, Aceptado, Borrado, Genero, Capitan, Aleatorio,
    TipolicCapitan, LicenciaCapitan, Coach, Coach2, Coach3, FechaAceptacionCoach3) VALUES
    (72211, 7221, '0280001', 'Equipo Responsables', 'S', 'N', 'M', 'Rosa Firmada Prueba', 'CodCap1', 'J', 990201, 990301, NULL, 990302, '01/06/2031 10:00:00'),
    (72212, 7221, '0280002', NULL,                  'S', 'N', 'M', 'Capitan Sinlicencia', 'CodCap2', NULL, NULL, NULL, 990301, NULL, NULL),
    (72213, 7221, '0280001', 'Equipo Borrado R',    'S', 'S', 'M', 'Capitan Borrado',     'CodCap3', NULL, NULL, 990301, NULL, NULL, NULL);
GO

INSERT INTO dbo.SFEP_Fichas (LicenciaJugador, Nombre, Apellido1, Apellido2, Genero, FechaNac, NombreCompleto, LicenciaTecnico, LicenciaArbitro, DNI, ClaveMod) VALUES
    (NULL, 'Carmen', 'Coach',   'Prueba', 'F', '01/01/1980', 'Carmen Coach Prueba',   990301, NULL,   '00000007F', 'ClaveC1'),
    (NULL, 'Hugo',   'Firmado', 'Prueba', 'M', '01/01/1981', 'Hugo Firmado Prueba',   990302, NULL,   '00000008P', 'ClaveC2'),
    (NULL, 'Ana',    'Arbitro', 'Prueba', 'F', '01/01/1979', 'Ana Arbitro Prueba',    NULL,   990311, '00000009D', 'ClaveA1');
GO

INSERT INTO dbo.SFEP_Torneos_Jueces (IdPrueba, Tipo, IdLicencia, Borrado) VALUES
    (7221, 'JUEZ ARBITRO', 990311, 'N'),
    (7221, 'JUEZ ARBITRO', 990311, 'S');
GO

INSERT INTO dbo.SFEP_Torneos_Cuadros (IdTorneo, IdFederacion, Categoria, Genero, Cuadro, Nivel) VALUES
    (741, 0, 'ABSOLUTO', 'M', 'Final', 1);
GO

-- Coach de parejas: torneo de parejas 7222 (inscripción abierta: el coach puede firmar igual). El técnico 990301 es coach
-- de dos parejas y de una borrada; otra pareja no tiene coach.
INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Club) VALUES
    (7222, 742, 0, 'Cto. Parejas Coach Prueba', '2031-07-12', '2031-07-14', '2031-07-01T12:00:00', 'ABSOLUTO', 'PAREJAS', 'N', 'N', 'S', 2031, '0280001');
GO

SET IDENTITY_INSERT dbo.SFEP_Inscripciones ON;
INSERT INTO dbo.SFEP_Inscripciones (IdInsc, IdPrueba, Jug1_Licencia, Jug2_Licencia, Aleatorio, Borrado, Coach) VALUES
    (722201, 7222, 990201, 0, 'CP01', 'N', 990301),
    (722202, 7222, 990202, 0, 'CP02', 'N', 990301),
    (722203, 7222, 990203, 0, 'CP03', 'N', 0),
    (722204, 7222, 990204, 0, 'CP04', 'S', 990301);
SET IDENTITY_INSERT dbo.SFEP_Inscripciones OFF;
GO
