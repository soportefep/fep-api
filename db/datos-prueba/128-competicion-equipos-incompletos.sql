-- =====================================================================================================================
-- Datos INVENTADOS para cancelar al cierre los equipos que no llegan al mínimo: torneo 7481 (cierra el 15/09/2031 a las 12:00)
-- con mínimo 3 y 4 en masculino (vale el mayor) y 2 en femenino. Equipos: masculino con 2 (incompleto), masculino con 4
-- (completo), femenino con 1 (incompleto), masculino borrado con 0 (no cuenta). Torneo 7482, que cierra un mes después, con
-- un equipo vacío (fuera del intervalo). Emails inventados.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Club, ClaseEquipos) VALUES
    (7481, 7481, 0, 'Cto. Equipos Minimo Prueba', '2031-10-01', '2031-10-03', '2031-09-15T12:00:00', 'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'S', 2031, '0280001', 'CLUBES'),
    (7482, 7482, 0, 'Cto. Equipos Minimo Despues', '2031-11-01', '2031-11-03', '2031-10-15T12:00:00', 'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'S', 2031, '0280001', 'CLUBES');
GO

INSERT INTO dbo.SFEP_Torneos_Desglose (IdPrueba, Tipo, Genero, Visible, Borrado, NumJugMin, NumJugMax) VALUES
    (7481, 'ABSOLUTO', 'M', 'S', 'N', 3, 12),
    (7481, 'ABSOLUTO', 'M', 'S', 'N', 4, 12),
    (7481, 'ABSOLUTO', 'F', 'S', 'N', 2, 12),
    (7482, 'ABSOLUTO', 'M', 'S', 'N', 4, 12);
GO

INSERT INTO dbo.SFEP_Inscripciones_Equipos (IdEquipo, IdPrueba, Equipo, NombreEquipo, Aceptado, Borrado, Genero, Capitan, Aleatorio, NumEquipo, Grupo2, Email) VALUES
    (74811, 7481, '0280001', NULL,              'S', 'N', 'M', NULL, '74811-M-1111', 2, NULL, 'equipo74811@ejemplo.test'),
    (74812, 7481, '0280001', 'Completo',        'S', 'N', 'M', NULL, '74812-M-2222', 3, NULL, NULL),
    (74813, 7481, '0280001', 'Femenino Corto',  'S', 'N', 'F', NULL, '74813-F-3333', 1, NULL, NULL),
    (74814, 7481, '0280001', 'Ya Borrado',      'S', 'S', 'M', NULL, '74814-M-4444', 4, NULL, NULL),
    (74821, 7482, '0280001', 'Otro Torneo',     'S', 'N', 'M', NULL, '74821-M-5555', 1, NULL, NULL);
GO

INSERT INTO dbo.SFEP_Inscripciones_Equipos_Jugadores (IdEquipo, NumLicencia, Nombre, Apellido1, Apellido2, Categoria, Puntos, Borrado) VALUES
    (74811, 990481, 'Uno',    'Minimo', 'Prueba', 'ABS', 0, 'N'),
    (74811, 990482, 'Dos',    'Minimo', 'Prueba', 'ABS', 0, 'N'),
    (74811, 990483, 'Borrado','Minimo', 'Prueba', 'ABS', 0, 'S'),
    (74812, 990484, 'Tres',   'Minimo', 'Prueba', 'ABS', 0, 'N'),
    (74812, 990485, 'Cuatro', 'Minimo', 'Prueba', 'ABS', 0, 'N'),
    (74812, 990486, 'Cinco',  'Minimo', 'Prueba', 'ABS', 0, 'N'),
    (74812, 990487, 'Seis',   'Minimo', 'Prueba', 'ABS', 0, 'N'),
    (74813, 990488, 'Siete',  'Minimo', 'Prueba', 'ABS', 0, 'N');
GO
