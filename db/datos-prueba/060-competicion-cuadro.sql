-- =====================================================================================================================
-- Datos INVENTADOS para un cuadro (torneo 6001 de la federación 1, temporada 2027, IdTorneo 601) y los partidos de un
-- jugador. No cambian los listados ni los torneos de jugador anteriores.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Club, Liga, Borrado, Visible, [Año]) VALUES
    (6001, 601, 1, 'Open Cuadro Prueba', '2027-01-10', '2027-01-12', '2027-01-01T20:00:00', 'PADEL', 'PAREJAS', '0280001', 'N', 'N', 'S', 2027);
GO

-- Desglose de ABSOLUTO masculino: 1ª visible y unas observaciones con comillas y un salto de línea.
INSERT INTO dbo.SFEP_Torneos_Desglose (IdPrueba, Tipo, Genero, VerPrimera, VerSegunda, TextoCuadros) VALUES
    (6001, 'ABSOLUTO', 'M', 'S', 'N', N'Línea "uno"' + CHAR(13) + CHAR(10) + N'dos');
GO

-- Cuadro Final (nivel 1): semifinales (avance 2) con un bye, final (1) y campeón (0); consolación (avance 1); previa
-- (nivel 21, dos rondas); y un grupo de liguilla con 3 parejas.
INSERT INTO dbo.SFEP_Torneos_Cuadros (IdTorneo, IdFederacion, Categoria, Genero, Cuadro, Nivel, Avance, Posicion, Pareja, CDS, Letra, Exento) VALUES
    (601, 1, 'ABSOLUTO', 'M', 'Final',   1, 2, 1, 1, '1',  NULL, NULL),
    (601, 1, 'ABSOLUTO', 'M', 'Final',   1, 2, 2, 0, NULL, NULL, 'E'),
    (601, 1, 'ABSOLUTO', 'M', 'Final',   1, 2, 3, 2, NULL, NULL, NULL),
    (601, 1, 'ABSOLUTO', 'M', 'Final',   1, 2, 4, 3, '2',  NULL, NULL),
    (601, 1, 'ABSOLUTO', 'M', 'Final',   1, 1, 1, 1, '1',  NULL, NULL),
    (601, 1, 'ABSOLUTO', 'M', 'Final',   1, 1, 2, 3, '2',  NULL, NULL),
    (601, 1, 'ABSOLUTO', 'M', 'Final',   1, 0, 1, 1, '1',  NULL, NULL),
    (601, 1, 'ABSOLUTO', 'M', 'Consola', 1, 1, 1, 2, NULL, NULL, NULL),
    (601, 1, 'ABSOLUTO', 'M', 'Consola', 1, 1, 2, 0, NULL, 'A',  NULL),
    (601, 1, 'ABSOLUTO', 'M', 'Final',  21, 2, 1, 2, NULL, NULL, NULL),
    (601, 1, 'ABSOLUTO', 'M', 'Final',  21, 1, 1, 2, NULL, NULL, NULL),
    (601, 1, 'ABSOLUTO', 'M', 'GrupoA',  1, 1, 1, 1, NULL, NULL, NULL),
    (601, 1, 'ABSOLUTO', 'M', 'GrupoA',  1, 1, 2, 2, NULL, NULL, NULL),
    (601, 1, 'ABSOLUTO', 'M', 'GrupoA',  1, 2, 1, 3, NULL, NULL, NULL);
GO

INSERT INTO dbo.SFEP_Torneos_Jugadores (IdFederacion, Torneo, IdFicha, Genero, Categoria, NumPareja, OrdenPareja, Jugador, IdInsc, Puntos) VALUES
    (1, 601, 800035, 'M', 'ABSOLUTO', 1, 1, 'Ana A', 9101, 100), (1, 601, 800036, 'M', 'ABSOLUTO', 1, 2, 'Bea B', 9101, 50),
    (1, 601, 800031, 'M', 'ABSOLUTO', 2, 1, 'Cid C', 9102, 10),  (1, 601, 800032, 'M', 'ABSOLUTO', 2, 2, 'Dan D', 9102, 10),
    (1, 601, 800033, 'M', 'ABSOLUTO', 3, 1, 'Eva E', 9103, 30),  (1, 601, 800034, 'M', 'ABSOLUTO', 3, 2, 'Fer F', 9103, 20);
GO

-- Inscripciones de las parejas 1 y 2 (para la pareja contraria de ProximosPartidos).
SET IDENTITY_INSERT dbo.SFEP_Inscripciones ON;
INSERT INTO dbo.SFEP_Inscripciones (IdInsc, IdPrueba, Jug1_Licencia, Jug2_Licencia, Borrado, Categoria, Genero, Jug1_Nombre, Jug1_Apellido1, Jug2_Nombre, Jug2_Apellido1) VALUES
    (9101, 6001, 800041, 800042, 'N', 'ABSOLUTO', 'M', 'Ana', 'A', 'Bea', 'B'),
    (9102, 6001, 800031, 800032, 'N', 'ABSOLUTO', 'M', 'Cid', 'C', 'Dan', 'D');
SET IDENTITY_INSERT dbo.SFEP_Inscripciones OFF;
GO

INSERT INTO dbo.SFEP_Torneos_Liguilla (IdPrueba, Genero, [Categoría], Nivel, Posicion, Pareja, Puntos, PG, PP, SetG, SetP, JG, JP) VALUES
    (6001, 'M', 'ABSOLUTO', 1, 1, 'Ana A/Bea B', 6, 2, 0, 4, 1, 25, 14),
    (6001, 'M', 'ABSOLUTO', 1, 2, 'Cid C/Dan D', 3, 1, 1, 2, 3, 20, 22);
GO

-- Horarios: la final (visible, con streaming) y una semifinal oculta. 800035 (licencias 8000xx sin ficha, para no aparecer en los torneos de jugador) juega la final como pareja 1.
INSERT INTO dbo.SFEP_Torneos_Horarios (IdPrueba, IdPartido, Categoria, Cuadro, Avance, Genero, Posicion, Nivel, Dia, Lugar, Pista, Visible, Obs, VS, Pareja1, Pareja2) VALUES
    (6001, 77, 'ABSOLUTO', 'Final', 1, 'M', 1, 1, '2027-01-12T18:30:00', 'Pista central', '1 ', 'S', NULL, 'S', 9101, 9102),
    (6001, 78, 'ABSOLUTO', 'Final', 2, 'M', 1, 1, '2027-01-11T10:00:00', NULL,            '2',  'N', NULL, 'N', 9101, 9102);
GO

INSERT INTO dbo.SFEP_Torneos_Resultados (IdPrueba, IdPartido, Categoria, Genero, Nivel, Cuadro, Avance, Posicion, Resultado, GanaPareja1, GanaPareja2, ObsEquipo1, ObsEquipo2) VALUES
    (6001, 78, 'ABSOLUTO', 'M', 1, 'Final', 2, 1, '6/4 y lesión', 'S', 'N', 'lesión--', NULL),
    (6001, 79, 'ABSOLUTO', 'M', 1, 'Final', 2, 2, '6/3 6/2',      'N', 'S', NULL, NULL);
GO
