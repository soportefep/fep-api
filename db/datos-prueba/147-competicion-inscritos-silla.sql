-- =====================================================================================================================
-- Datos INVENTADOS para la comunidad de los inscritos en un torneo de silla: la licencia de silla 990361 de una persona
-- tiene el mismo número que la de jugador/a de otra, de otra federación. El 7247 es de silla y el 7248 no.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Club, Circuito) VALUES
    (7247, 7470, 0, 'Silla Comunidad Prueba', '2031-07-12', '2031-07-14', '2031-07-01T12:00:00', 'ABSOLUTO', 'PAREJAS', 'N', 'N', 'N', 2031, NULL, 'SILLA'),
    (7248, 7480, 0, 'Sin Silla Comunidad Prueba', '2031-07-12', '2031-07-14', '2031-07-01T12:00:00', 'ABSOLUTO', 'PAREJAS', 'N', 'N', 'N', 2031, NULL, NULL);
GO

INSERT INTO dbo.SFEP_Licencia (IdLicencia, [Año], Tipo, Tramitado, ClubLicencia, ClubNacional, Federacion, IdFicha) VALUES
    (990361, 2031, 'J', 'S', NULL, NULL, 1,  NULL),
    (990361, 2031, 'S', 'S', NULL, NULL, 13, NULL);
GO

SET IDENTITY_INSERT dbo.SFEP_Inscripciones ON;
INSERT INTO dbo.SFEP_Inscripciones (IdInsc, IdPrueba, Jug1_Licencia, Jug2_Licencia, Aleatorio, Borrado) VALUES
    (724701, 7247, 990361, 0, 'SI01', 'N'),
    (724801, 7248, 990361, 0, 'SI02', 'N');
SET IDENTITY_INSERT dbo.SFEP_Inscripciones OFF;
GO
