-- =====================================================================================================================
-- Datos INVENTADOS para la ficha de torneo (Datos_Torneo). Torneos de la federación 1 y la temporada 2027 para no
-- cambiar los listados ni los torneos de jugador de 040/045. Ningún nombre, móvil ni dato es real.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Categorias (TextoCategoria, Categoria) VALUES ('ABSOLUTO', 1), ('CADETE', 2);
GO

-- 4001: torneo de parejas con club, cuadros, categorías del desglose, juez y documento.
-- 4002: torneo por equipos, de liga, oculto y sin club.
INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, FechaPreInscripcion,
    ModalidadTorneo, TipoTorneo, Club, Provincia, Ciudad, Liga, Borrado, Visible, [Año], FotoCartel, PagoTPV, Wildcard, NumCoach,
    InfoAdicional, InfoInscripcion, TextoInfoObservaciones, TextoInfoImagen, TextoInfoSeguridad) VALUES
    (4001, 401, 1, 'Open Ficha Prueba', '2027-01-10', '2027-01-12', '2027-01-05T21:00:00', NULL,
     'PADEL', 'PAREJAS', '0280001', 28, 'Madrid ', 'N', 'N', 'S', 2027, 'cartel.jpg', 'S', 'N', NULL,
     N'Línea 1' + CHAR(13) + CHAR(10) + N'Premios 2022', NULL, N'Obs "importante"', NULL, N'Seguridad'),
    (4002, 402, 1, 'Liga Equipos Ficha', '2027-02-01', '2027-05-01', '2027-01-20T12:00:00', '2027-01-15T12:00:00',
     'PADEL', 'EQUIPOS', NULL, 41, 'Sevilla', 'S', 'N', 'N', 2027, NULL, 'N', 'S', 2,
     NULL, N'Formulario', NULL, NULL, NULL);
GO

-- Desglose de 4001: ABSOLUTO masculino (se ven el Final y el GrupoA, no la consolación) y femenino (no se ve su
-- Final); CADETE oculto (no sale en las categorías de inscripción).
INSERT INTO dbo.SFEP_Torneos_Desglose (IdPrueba, Tipo, Genero, AnoMin, AnoMax, Visible, Borrado, Cuota, Renovado,
    RestriccionRankingIni, RestriccionRankingFin, SunpadMin, SunpadMax, ResidenciaAutonomia, ClubAutonomia, ResidenciaProvincia,
    ClubProvincia, Comunitarios, Extranjeros, Residentes, VerPrimera, VerPrimeraC, VerGrupoA) VALUES
    (4001, 'ABSOLUTO', 'M', 1900, 2012, 'S', 'N', 15.50, 'S', 0, 0, 0, 7.5, 0, 13, 0, 28, 'S', 'N', NULL, 'S', 'N', 'S'),
    (4001, 'ABSOLUTO', 'F', 1900, 2012, 'S', 'N', 15.50, 'N', 0, 0, 0, 7.5, 0, 0,  0, 0,  'S', 'S', 'S',  'N', 'N', 'N'),
    (4001, 'CADETE',   'M', 2009, 2010, 'N', 'N', 10,    'N', 0, 0, 0, 7.5, 0, 0,  0, 0,  'S', 'S', 'S',  'S', 'S', 'S');
GO

-- Cuadros de 4001 (IdTorneo 401, federación 1). El Final masculino: 4 parejas en primera ronda (avance 1) y 2 en la
-- segunda (avance 2): tamaño = posición mayor del avance mayor = 2.
INSERT INTO dbo.SFEP_Torneos_Cuadros (IdTorneo, IdFederacion, Categoria, Genero, Cuadro, Nivel, Pareja, Avance, Posicion) VALUES
    (401, 1, 'ABSOLUTO', 'M', 'Final',   1, 1, 1, 1), (401, 1, 'ABSOLUTO', 'M', 'Final', 1, 2, 1, 2),
    (401, 1, 'ABSOLUTO', 'M', 'Final',   1, 3, 1, 3), (401, 1, 'ABSOLUTO', 'M', 'Final', 1, 4, 1, 4),
    (401, 1, 'ABSOLUTO', 'M', 'Final',   1, 1, 2, 1), (401, 1, 'ABSOLUTO', 'M', 'Final', 1, 4, 2, 2),
    (401, 1, 'ABSOLUTO', 'M', 'Consola', 1, 2, 1, 1),
    (401, 1, 'ABSOLUTO', 'M', 'GrupoA',  1, 1, 1, 1),
    (401, 1, 'ABSOLUTO', 'F', 'Final',   1, 1, 1, 1);
GO

INSERT INTO dbo.SFEP_Torneos_Jugadores (IdFederacion, Torneo, IdFicha, Genero, Categoria, NumPareja) VALUES
    (1, 401, 800001, 'M', 'ABSOLUTO', 1), (1, 401, 800002, 'M', 'ABSOLUTO', 2),
    (1, 401, 800003, 'M', 'ABSOLUTO', 3), (1, 401, 800004, 'M', 'ABSOLUTO', 4);
GO

-- Inscripción sin categoría de liga (licencias 8000xx inventadas, sin ficha, para no aparecer en los torneos de jugador):
-- la categoría de inscripción del cuadro es la de la inscripción.
INSERT INTO dbo.SFEP_Inscripciones (IdPrueba, Jug1_Licencia, Jug2_Licencia, Aleatorio, Borrado, Categoria, Genero, CatLiga) VALUES
    (4001, 800001, 800002, 'FF11', 'N', 'ABSOLUTO', 'M', NULL);
GO

-- Categoría de liga de 4002.
INSERT INTO dbo.SFEP_Torneos_Ligas (IdPrueba, Genero, AnoMin, AnoMax, Visible, Borrado, Categoria, Cuota, Renovado,
    RestriccionRankingIni, RestriccionRankingFin, SunpadMin, SunpadMax, ResidenciaAutonomia, ClubAutonomia, ResidenciaProvincia,
    ClubProvincia, Comunitarios, Extranjeros, Residentes, NivelAsociado) VALUES
    (4002, 'X', 1900, 2012, 'S', 'N', 'Primera Equipos', 100, 'N', 0, 0, 0, 7, 1, 0, 41, 0, 'S', 'S', 'N', 1);
GO

-- Juez árbitro de 4001 (Marta, con licencia de árbitro y un móvil inventado).
UPDATE dbo.SFEP_Fichas SET LicenciaArbitro = 700003, Movil = '600000000' WHERE LicenciaJugador = 900003;
INSERT INTO dbo.SFEP_Torneos_JuecesTipos (Tipo) VALUES ('JUEZ ARBITRO');
INSERT INTO dbo.SFEP_Torneos_Jueces (IdPrueba, Tipo, IdLicencia, Borrado) VALUES
    (4001, 'JUEZ ARBITRO', 700003, 'N'),
    (4001, 'JUEZ ARBITRO', 700003, 'S');   -- borrado: no sale
GO

INSERT INTO dbo.SFEP_Torneos_Adjuntos (IdTorneo, Archivo, Link) VALUES (4001, 'reglamento.pdf', 'Reglamento ');
GO
