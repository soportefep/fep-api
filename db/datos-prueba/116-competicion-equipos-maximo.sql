-- =====================================================================================================================
-- Datos INVENTADOS para el máximo de jugadores por equipo: torneo 7402 con un equipo masculino y uno femenino. En el
-- desglose, dos filas masculinas (12 y 15: vale la mayor) y una femenina borrada (no cuenta: sin máximo).
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Club, ClaseEquipos) VALUES
    (7402, 742, 0, 'Cto. Equipos Maximo Prueba', '2031-06-08', '2031-06-10', '2031-05-20T12:00:00', 'VETERANOS', 'EQUIPOS', 'N', 'N', 'S', 2031, '0280001', 'CLUBES');
GO

INSERT INTO dbo.SFEP_Torneos_Desglose (IdPrueba, Tipo, Genero, Visible, Borrado, NumJugMin, NumJugMax) VALUES
    (7402, 'VETERANOS', 'M', 'S', 'N', 6, 12),
    (7402, 'VETERANOS', 'M', 'S', 'N', 6, 15),
    (7402, 'VETERANOS', 'F', 'S', 'S', 4, 5);
GO

INSERT INTO dbo.SFEP_Inscripciones_Equipos (IdEquipo, IdPrueba, Equipo, NombreEquipo, Aceptado, Borrado, Genero, Capitan, Aleatorio, NumEquipo, Grupo2) VALUES
    (74021, 7402, '0280001', 'Maximo Masculino', 'S', 'N', 'M', NULL, '74021-M-1111', 1, NULL),
    (74022, 7402, '0280001', 'Maximo Femenino',  'S', 'N', 'F', NULL, '74022-F-2222', 1, NULL);
GO

-- Fecha de inscripción (FechaInsc) solo en el masculino: el femenino sale sin ella.
UPDATE dbo.SFEP_Inscripciones_Equipos SET FechaInsc = '2031-05-02T10:30:00' WHERE IdEquipo = 74021;
GO
