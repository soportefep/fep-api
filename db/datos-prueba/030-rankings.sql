-- =====================================================================================================================
-- Datos INVENTADOS para los tests del módulo Rankings. Ninguna persona, DNI ni resultado es real.
-- Usa las fichas (900001–900004), licencias, clubes y torneos (1001–1004) de 010-clubes.sql y añade los suyos.
-- =====================================================================================================================

-- Fichas: nombre completo, DNI inventado (formato imposible: empieza por «X0000»), provincia y nº territorial.
UPDATE dbo.SFEP_Fichas SET NombreCompleto = 'Ana Ejemplo Prueba',   DNI = 'X0000001A', Provincia = 28, NumTerritorial = NULL    WHERE LicenciaJugador = 900001;
UPDATE dbo.SFEP_Fichas SET NombreCompleto = 'Luis Ejemplo Ensayo',  DNI = NULL,        Provincia = 28, NumTerritorial = '12345' WHERE LicenciaJugador = 900002;   -- sin DNI
UPDATE dbo.SFEP_Fichas SET NombreCompleto = 'Marta Ñúñez',          DNI = 'X0000003C', Provincia = 28, NumTerritorial = NULL    WHERE LicenciaJugador = 900003;
UPDATE dbo.SFEP_Fichas SET NombreCompleto = 'Pablo Prueba Error',   DNI = 'X0000004D', Provincia = 28, NumTerritorial = ''      WHERE LicenciaJugador = 900004;
GO

-- IdFicha 5. Club en Sevilla pero ficha en Las Palmas (35): sirve para la regla de Canarias (federación 6).
INSERT INTO dbo.SFEP_Fichas (LicenciaJugador, Nombre, Apellido1, Apellido2, Genero, FechaNac, NombreCompleto, DNI, Provincia, NumTerritorial) VALUES
    (900005, 'Óscar', 'Ejemplo', 'Canario', 'M', '05/05/1995', 'Óscar Ejemplo Canario', 'X0000005E', 35, NULL);
GO

-- Licencias: todas las de 010-clubes.sql son de la federación 13; 900005 tiene una de 2026 (federación 13, club de
-- Sevilla) y una más antigua de otra federación (no debe usarse: manda la del año más reciente).
UPDATE dbo.SFEP_Licencia SET Federacion = 13;
INSERT INTO dbo.SFEP_Licencia (IdLicencia, [Año], Tipo, Tramitado, ClubLicencia, ClubNacional, Federacion) VALUES
    (900005, 2026, 'J', 'S', '0410001', NULL, 13),
    (900005, 2024, 'J', 'S', '0410001', NULL, 1);
GO

-- Torneos: año de los existentes y dos más (uno con «TOP» en el nombre y otro sin fecha de fin).
UPDATE dbo.SFEP_Torneos SET [Año] = 2026;
INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdFederacion, Torneo, FechaFin, ModalidadTorneo, Club, Borrado, Visible, [Año]) VALUES
    (1005, 13, 'Top Open 2025',     '2025-11-20', 'PAREJAS', '0280001', 'N', 'S', 2025),
    (1006, 13, 'Torneo Sin Fecha',  NULL,         'PAREJAS', '0280001', 'N', 'S', 2025);
GO

-- Rankings de la federación 13 (uno oculto y uno que es suma de otros: no salen), 114/116 (forman el 125 de Madrid),
-- uno de Canarias y los únicos de la FEP (federación 0).
INSERT INTO dbo.SFEP_Ranking_Tipos (TipoRanking, IdFederacion, Ranking, Modalidad, Genero, Categoria, Visible, Borrado, SumaDeRankings, FechaAct) VALUES
    (101,   13, 'Ranking Absoluto Masculino', 'PAREJAS ', 'M', 'ABSOLUTO', 'S', 'N', 'N', NULL),
    (102,   13, 'Ranking Absoluto Femenino',  'PAREJAS ', 'F', 'ABSOLUTO', 'S', 'N', 'N', NULL),
    (103,   13, 'Ranking Oculto',             'PAREJAS',  'M', 'ABSOLUTO', 'N', 'N', 'N', NULL),
    (104,   13, 'Ranking Suma',               'PAREJAS',  'M', 'ABSOLUTO', 'S', 'N', 'S', NULL),
    (114,   13, 'Madrid Menores A',           'PAREJAS',  'M', 'ALEVIN',   'S', 'N', 'N', NULL),
    (116,   13, 'Madrid Menores B',           'PAREJAS',  'M', 'INFANTIL', 'S', 'N', 'N', NULL),
    (601,    6, 'Ranking Canarias',           'PAREJAS',  'M', 'ABSOLUTO', 'S', 'N', 'N', NULL),
    (10000,  0, 'Ranking Único Masculino',    'PAREJAS',  'M', 'ABSOLUTO', 'S', 'N', 'N', '2026-11-02T00:00:00'),
    (10001,  0, 'Ranking Único Femenino',     'PAREJAS',  'F', 'ABSOLUTO', 'S', 'N', 'N', '2026-11-02T10:30:00');
GO

-- Clasificaciones.
INSERT INTO dbo.SFEP_RankingFinal (IdFederacion, TipoRanking, NumLicencia, IdFicha, Posicion, Nombre, Apellido1, Apellido2, TorneosJugador, PuntosTotal, Torneos, Puntos) VALUES
    -- 101 de Madrid: 900005 es de un club de Sevilla (fuera del filtro de provincia 28); 900003 sin puntos (no sale);
    -- 900001 y 900004 empatan a puntos del average (comparten posición en la clasificación provincial).
    (13, 101, 900002, 2, 1, 'Luis',  'Ejemplo', 'Ensayo',  5, 1500,   2, 1200.50),
    (13, 101, 900001, 1, 2, 'Ana',   'Ejemplo', 'Prueba',  3,  900,   3,  900),
    (13, 101, 900005, 5, 3, 'Óscar', 'Ejemplo', 'Canario', 2,  900,   2,  899.60),
    (13, 101, 900003, 3, 4, 'Marta', 'Ñúñez',   NULL,      1,    0,   1,    0),
    (13, 101, 900004, 4, 5, 'Pablo', 'Prueba',  'Error',   1,  950,   1,  900),
    -- Los que forman el 125 de Madrid.
    (13, 114, 900001, 1, 1, 'Ana',   'Ejemplo', 'Prueba',  1,   50,   1,   50),
    (13, 116, 900002, 2, 1, 'Luis',  'Ejemplo', 'Ensayo',  1,   40,   1,   40),
    -- Canarias.
    (6,  601, 900005, 5, 1, 'Óscar', 'Ejemplo', 'Canario', 1,   10,   1,   10),
    -- Único FEP: 900001 sin puntos del average (sale en Ranking_FEP pero no en FCP_Rnk_FEP).
    (0, 10000, 900002, 2, 1, 'Luis',  'Ejemplo', 'Ensayo',  6, 2000.40, 4, 1500.40),
    (0, 10000, 900005, 5, 2, 'Óscar', 'Ejemplo', 'Canario', 2,  800.50, 2,  800.50),
    (0, 10000, 900001, 1, 3, 'Ana',   'Ejemplo', 'Prueba',  0,    0,    0,    0);
GO

-- Puntos por torneo.
INSERT INTO dbo.SFEP_RankingTorneos (IdPrueba, Federacion, Ranking, IdJugador, Ronda, Extra, Puntos, Obs, EstaSumando) VALUES
    -- Historial de 900002 en el 101 de Madrid: su average son 2 torneos.
    (1002, 13, 101, 900002, 'FINAL',     NULL, 500, NULL,     'S'),
    (1003, 13, 101, 900002, 'SEMIFINAL', NULL, 300, NULL,     'S'),   -- empata con 1004 pero es más reciente: suma
    (1004, 13, 101, 900002, 'CUARTOS',   NULL, 300, NULL,     'N'),
    (1005, 13, 101, 900002, 'OCTAVOS',   NULL, 400, NULL,     'N'),   -- no puntúa en el 101 (SumaRanking NULL)
    (1006, 13, 101, 900002, 'GRUPOS',    NULL, 100, NULL,     'N'),   -- sin fecha de fin
    (1002, 13, 101, 900001, 'SEMIFINAL', '10', 300, 'Lesión', 'S'),
    -- Del 101 de OTRA federación: no debe salir en el historial de 900002 (su licencia es de la 13).
    (1002, 6,  101, 900002, 'FINAL',     NULL, 999, NULL,     'S'),
    -- Único FEP 10000: 1004 no está sumando.
    (1001, 0, 10000, 900002, 'FINAL',    NULL, 1000.50, 'Campeón', 'S'),
    (1005, 0, 10000, 900002, 'SEMIFINAL', NULL, 500,    NULL,      'S'),
    (1004, 0, 10000, 900002, 'CUARTOS',  NULL, 200,     NULL,      'N'),
    (1001, 0, 10000, 900005, 'SEMIFINAL', NULL, 800.50, NULL,      'S');
GO

INSERT INTO dbo.SFEP_Torneos_Rankings (IdPrueba, Ranking, SumaRanking) VALUES
    (1002, 101, 'S'), (1003, 101, 'S'), (1004, 101, 'S'), (1005, 101, NULL), (1006, 101, 'S');
GO
