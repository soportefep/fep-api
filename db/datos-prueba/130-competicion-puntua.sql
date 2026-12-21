-- =====================================================================================================================
-- Datos INVENTADOS para elegir quién puntúa: torneo 7491 con plazo hasta el 20/09/2031 a las 14:00 y 3 que puntúan en
-- masculino. Equipo 74911 con dos fijos (uno puntúa), tres que se pueden cambiar (uno puntúa) y uno borrado que no sale.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, FechaFijarPuntua, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Club, ClaseEquipos) VALUES
    (7491, 7491, 0, 'Cto. Equipos Puntua Prueba', '2031-10-01', '2031-10-03', '2031-09-15T12:00:00', '20/09/2031 14:00', 'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'S', 2031, '0280001', 'CLUBES');
GO

INSERT INTO dbo.SFEP_Torneos_Desglose (IdPrueba, Tipo, Genero, Visible, Borrado, NumJugMin, NumJugMax, NumJugadoresPuntuan) VALUES
    (7491, 'ABSOLUTO', 'M', 'S', 'N', 2, 12, 3),
    (7491, 'ABSOLUTO', 'F', 'S', 'N', 2, 12, 8);
GO

INSERT INTO dbo.SFEP_Inscripciones_Equipos (IdEquipo, IdPrueba, Equipo, NombreEquipo, Aceptado, Borrado, Genero, Capitan, Aleatorio, NumEquipo, Grupo2, Email) VALUES
    (74911, 7491, '0280001', NULL, 'S', 'N', 'M', NULL, '74911-M-9191', 2, NULL, NULL);
GO

INSERT INTO dbo.SFEP_Inscripciones_Equipos_Jugadores (IdEquipo, NumLicencia, Nombre, Apellido1, Apellido2, Categoria, Puntos, Borrado, Puntua, PuntuaVariable) VALUES
    (74911, 990491, 'Uno',     'Puntua', 'Prueba', 'ABS', 300, 'N', 'S', 'N'),
    (74911, 990492, 'Dos',     'Puntua', 'Prueba', 'ABS', 250, 'N', 'N', 'N'),
    (74911, 990493, 'Tres',    'Puntua', 'Prueba', 'ABS', 200, 'N', 'S', 'S'),
    (74911, 990494, 'Cuatro',  'Puntua', 'Prueba', 'ABS', 150, 'N', 'N', 'S'),
    (74911, 990495, 'Cinco',   'Puntua', 'Prueba', 'ABS', 100, 'N', NULL, 'S'),
    (74911, 990496, 'Borrado', 'Puntua', 'Prueba', 'ABS', 500, 'S', 'S', 'S');
GO
