-- =====================================================================================================================
-- Datos INVENTADOS para guardar los cambios de un equipo de clubes: torneo 7531 en el que puntúan 2 jugadores/as en
-- masculino. El club 0280002 tiene dos equipos masculinos: 75311 (Equipo 1, 500 puntos) y 75312 (Equipo 2, 450 puntos).
-- Otro club tiene el 75313, que no se renumera.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Club, ClaseEquipos) VALUES
    (7531, 7531, 0, 'Cto. Equipos Modificar Prueba', '2031-10-01', '2031-10-03', '2031-09-16T12:00:00', 'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'S', 2031, '0280002', 'CLUBES');
GO

INSERT INTO dbo.SFEP_Torneos_Desglose (IdPrueba, Tipo, Genero, Visible, Borrado, NumJugMin, NumJugMax, NumJugadoresPuntuan) VALUES
    (7531, 'ABSOLUTO', 'M', 'S', 'N', 2, 12, 2);
GO

INSERT INTO dbo.SFEP_Inscripciones_Equipos (IdEquipo, IdPrueba, Equipo, NombreEquipo, Aceptado, Borrado, Genero, Capitan, Aleatorio, NumEquipo, Grupo2, Email, Puntos) VALUES
    (75311, 7531, '0280002', NULL, 'S', 'N', 'M', 'Uno Modificar Prueba', '75311-M-1111', 1, NULL, NULL, 500),
    (75312, 7531, '0280002', NULL, 'S', 'N', 'M', NULL, '75312-M-2222', 2, NULL, NULL, 450),
    (75313, 7531, '0280003', NULL, 'S', 'N', 'M', NULL, '75313-M-3333', 0, NULL, NULL, 100);
GO

INSERT INTO dbo.SFEP_Inscripciones_Equipos_Jugadores (IdEquipo, NumLicencia, Nombre, Apellido1, Apellido2, Categoria, Puntos, Borrado) VALUES
    (75311, 990531, 'Uno',    'Modificar', 'Prueba', 'ABS', 300, 'N'),
    (75311, 990532, 'Dos',    'Modificar', 'Prueba', 'ABS', 200, 'N'),
    (75311, 990533, 'Tres',   'Modificar', 'Prueba', 'ABS', 100, 'N'),
    (75312, 990534, 'Cuatro', 'Modificar', 'Prueba', 'ABS', 250, 'N'),
    (75312, 990535, 'Cinco',  'Modificar', 'Prueba', 'ABS', 200, 'N'),
    (75313, 990536, 'Seis',   'Modificar', 'Prueba', 'ABS', 100, 'N');
GO
