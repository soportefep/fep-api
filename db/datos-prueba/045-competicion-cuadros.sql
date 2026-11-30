-- =====================================================================================================================
-- Datos INVENTADOS para Cat_Visibles y CampeonatosJugador. Los torneos 300x son de la temporada 2027 para no cambiar
-- los listados de 040-competicion.sql. «Ahora» en los tests: 30/11/2026 10:00.
-- =====================================================================================================================

-- Categorías del torneo 2001 visibles y no borradas (para «puede apuntarse»).
UPDATE dbo.SFEP_Torneos_Desglose SET Visible = 'S', Borrado = 'N' WHERE IdPrueba = 2001;
UPDATE dbo.SFEP_Torneos SET Provincia = 28 WHERE IdPrueba = 2001;
GO

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Club, Provincia, Liga, Borrado, Visible, VerCuadros, [Año]) VALUES
    (3001, 301, 13, 'Open Cuadros',          '2026-09-01', '2026-09-03', '2026-08-25T20:00:00', 'PADEL', NULL,      NULL,      28, 'N', 'N', 'S', 'S',  2027),
    (3002, 302, 13, 'Cuadros Ocultos',       '2026-09-01', '2026-09-03', '2026-08-25T20:00:00', 'PADEL', NULL,      NULL,      28, 'N', 'N', 'S', 'N',  2027),
    (3003, 303, 13, 'Torneo En Juego',       '2026-11-28', '2026-12-01', '2026-11-20T20:00:00', 'PADEL', 'PAREJAS', '0280001', 28, 'N', 'N', 'S', NULL, 2027),   -- compitiendo y en juego
    (3004, 304, 13, 'Liga Otra Provincia',   '2027-01-10', '2027-01-20', '2026-12-20T20:00:00', 'PADEL', 'PAREJAS', NULL,      45, 'S', 'N', 'S', NULL, 2027),   -- abierto, otra provincia (liga)
    (3005, 305, 0,  'Nacional Femenino',     '2027-02-10', '2027-02-12', '2027-01-30T20:00:00', 'PADEL', 'PAREJAS', NULL,      NULL, 'N', 'N', 'S', NULL, 2027), -- solo F: no puede apuntarse
    (3006, 306, 0,  'Nacional Abierto',      '2027-03-10', '2027-03-12', '2027-02-28T20:00:00', 'PADEL', 'PAREJAS', NULL,      NULL, 'N', 'N', 'S', NULL, 2027); -- abierto nacional
GO

-- Desglose de 3001: el masculino con cuadros visibles, 1ª categoría sin 2ª (Cat2 = 0) y consolación espejo en el nivel
-- 1; el femenino con los cuadros ocultos. Y las categorías de 3005 (solo F) y 3006 (mixta, X).
INSERT INTO dbo.SFEP_Torneos_Desglose (IdPrueba, Tipo, Genero, AnoMin, AnoMax, Visible, Borrado, VerCuadros, Cat2, Consola1) VALUES
    (3001, 'ABSOLUTO', 'M', 1900, 2012, 'S', 'N', 'S', 0, 1),
    (3001, 'ABSOLUTO', 'F', 1900, 2012, 'S', 'N', 'N', 0, 0),
    (3005, 'ABSOLUTO', 'F', 1900, 2012, 'S', 'N', NULL, NULL, NULL),
    (3006, 'ABSOLUTO', 'X', 1900, 2012, 'S', 'N', NULL, NULL, NULL);
GO

INSERT INTO dbo.SFEP_Torneos_OrdenCuadros (Id, Nivel, Cuadro) VALUES (1, 1, 'Final'), (2, 1, 'Consola'), (3, 2, 'Final'), (4, 1, 'GrupoA');
GO

-- Cuadros de 3001 (IdTorneo 301): ABSOLUTO masculino y femenino, y un CADETE que no debe salir.
INSERT INTO dbo.SFEP_Torneos_Cuadros (IdTorneo, IdFederacion, Categoria, Genero, Cuadro, Nivel) VALUES
    (301, 13, 'ABSOLUTO', 'M', 'Final',   1), (301, 13, 'ABSOLUTO', 'M', 'Final',   1),   -- dos posiciones: se agrupan
    (301, 13, 'ABSOLUTO', 'M', 'Consola', 1),
    (301, 13, 'ABSOLUTO', 'M', 'Final',   2),
    (301, 13, 'ABSOLUTO', 'M', 'GrupoA',  1),
    (301, 13, 'ABSOLUTO', 'F', 'Final',   1),
    (301, 13, 'CADETE',   'M', 'Final',   1);
GO

INSERT INTO dbo.SFEP_Torneos_Cuadros_Nombres (IdPrueba, Nivel, Categoria, Genero, Cuadro, Nombre) VALUES
    (3001, 2, 'ABSOLUTO', 'M', 'Final', 'Segunda Personalizada');
GO

-- Inscripciones de 900002: en 2001 (inscripción abierta) y en 3003 (en juego); una borrada que no cuenta.
INSERT INTO dbo.SFEP_Inscripciones (IdPrueba, Jug1_Licencia, Jug2_Licencia, Aleatorio, Borrado) VALUES
    (2001, 900001, 900002, 'AB 12', 'N'),
    (3003, 900002, 900001, 'CD34',  'N'),
    (3006, 900002, NULL,   'ZZ99',  'S');
GO

INSERT INTO dbo.SFEP_Torneos_Jugadores (IdFederacion, Torneo, IdFicha) VALUES (13, 303, 900002);
GO

INSERT INTO dbo.SFEP_Torneos_Ligas (IdPrueba, Genero, AnoMin, AnoMax, Visible, Borrado) VALUES (3004, 'X', 1980, 2000, 'S', 'N');
GO
