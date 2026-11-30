-- =====================================================================================================================
-- Datos INVENTADOS para el calendario, las eliminatorias y las actas de la liga 7001 (IdTorneo 701, federación 1),
-- grupo 702 con tres equipos (número impar: uno descansa cada jornada). Jugadores: las fichas 900001–900004.
-- =====================================================================================================================

UPDATE dbo.SFEP_Torneos_Ligas SET PartidosElim = 3 WHERE IdCat = 702;
GO

INSERT INTO dbo.SFEP_Torneos_Equipos (Torneo, IdFederacion, NumEquipo, Equipo, Genero, Categoria) VALUES
    (701, 1, 45000, 'Equipo Uno ', 'F', 702),
    (701, 1, 45001, 'Equipo Dos',  'F', 702),
    (701, 1, 45005, 'Equipo Cinco', 'F', 702);   -- el último: el único que el ASP puede dar como «Descansa»
GO

-- Jornada 1: eliminatoria 1 (Uno–Dos); descansa Cinco. Jornada 2: eliminatoria 2 (Cinco–Uno) y 3 (Dos, sin rival).
INSERT INTO dbo.SFEP_Torneos_Cuadros (IdTorneo, IdFederacion, Categoria, Genero, Cuadro, Jornada, Avance, Posicion, Pareja) VALUES
    (701, 1, '702', 'F', 'Liga', 1, 1, 1, 45000),
    (701, 1, '702', 'F', 'Liga', 1, 1, 2, 45001),
    (701, 1, '702', 'F', 'Liga', 2, 2, 1, 45005),
    (701, 1, '702', 'F', 'Liga', 2, 2, 2, 45000),
    (701, 1, '702', 'F', 'Liga', 2, 3, 1, 45001);
GO

INSERT INTO dbo.SFEP_Torneos_Ligas_Jornadas (IdPrueba, Categoria, Jornada, FechaIni, FechaFin) VALUES
    (7001, 702, 2, '2027-03-30', '2027-04-02'),
    (7001, 702, 1, '2027-03-05', '2027-03-07');
GO

INSERT INTO dbo.SFEP_Torneos_Resultados (IdPrueba, Categoria, Avance, PartidosEquipo1, PartidosEquipo2, GanaPareja1, Resultado, Verificado_Estado, Verificado_Fecha, Verificado_Quien) VALUES
    (7001, '702', 1, 2, 1, 'S', NULL, 'A', '2027-03-08T10:05:00', 48);
GO

INSERT INTO dbo.SFEP_Torneos_Horarios (IdPrueba, Categoria, Avance, Dia, opcion1, opcion2) VALUES
    (7001, '702', 1, '2027-03-07T18:30:00', NULL, NULL),
    (7001, '702', 2, NULL, '2027-03-31T19:00:00', '2027-04-01T10:00:00');
GO

-- Eliminatoria 1: el partido 2 tiene una licencia sin ficha (desaparece del detalle, no del acta).
INSERT INTO dbo.SFEP_Torneos_ResultadosEquipos (IdPrueba, Categoria, Cuadro, Avance, Partido, Equipo1_Lic1, Equipo1_Lic2, Equipo2_Lic1, Equipo2_Lic2,
                                               Set1_Equipo1, Set1_Equipo2, Set2_Equipo1, Set2_Equipo2, Set3_Equipo1, Set3_Equipo2, Obs_Equipo1, Obs_Equipo2, GanaPareja1) VALUES
    (7001, '702', 'Liga', 1, 1, 900001, 900003, 900002, 900004, 6, 4, 6, 3, 0, 0, NULL, NULL, 1),
    (7001, '702', 'Liga', 1, 2, 900001, 900003, 900002, 800199, 4, 6, 6, 3, 7, 5, 'Lesión ', NULL, 0);
GO
