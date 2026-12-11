-- =====================================================================================================================
-- Esquema de PRUEBAS de las páginas de rankings y estadísticas de la web nueva (RankingsRepository y
-- EstadisticasJugadorRepository). Origen: Ranking_Absoluto.asp, CargarRnkAbs.asp, Estadisticas.asp y CargarPruebas.asp.
-- Las columnas son las que leen esos ASP (docs/bd/catalogo-tablas.csv). SUPUESTO: tipos numéricos int y decimal, fechas
-- datetime y textos S/N char(1); el repositorio las lee con TRY_CONVERT por si en la BD real son texto.
-- =====================================================================================================================

-- Cabecera de cada ranking: nº de jugadores, pruebas que suman, PDF del ranking completo y torneos del average.
ALTER TABLE dbo.SFEP_Ranking_Tipos ADD
    Jugadores int NULL, Pruebas int NULL, ArchivoPDF varchar(200) NULL, TorneosAverage int NULL;
GO

-- Evolución de cada puesto: puestos que ha subido (negativo, bajado) y actualizaciones que lleva en él.
ALTER TABLE dbo.SFEP_RankingFinal ADD Sube int NULL, JornadasPuesto int NULL;
GO

-- Las estadísticas no se enseñan de los jugadores fallecidos.
ALTER TABLE dbo.SFEP_Fichas ADD Fallecido char(1) NULL;
GO

-- Parejas y juegos de cada set de un partido (Estadisticas.asp cuenta partidos, sets y juegos).
ALTER TABLE dbo.SFEP_Torneos_Resultados ADD
    IdPareja1 int NULL, IdPareja2 int NULL,
    Set1Jug1 int NULL, Set1Jug2 int NULL, Set2Jug1 int NULL, Set2Jug2 int NULL, Set3Jug1 int NULL, Set3Jug2 int NULL;
GO

-- Jugadores de los equipos: si jugó y si puntuó en el campeonato.
ALTER TABLE dbo.SFEP_Inscripciones_Equipos_Jugadores ADD Juega char(1) NULL, Puntua char(1) NULL;
GO

-- Puesto y puntos de cada jugador en cada actualización de un ranking (lo escribe Ranking_GenerarRanking.asp).
CREATE TABLE dbo.SFEP_Ranking_Historico (
    Licencia   int            NOT NULL,
    Ranking    int            NOT NULL,
    Federacion int            NOT NULL,
    Fecha      datetime       NOT NULL,
    Posicion   int            NULL,
    Puntos     decimal(12, 2) NULL
);
GO
