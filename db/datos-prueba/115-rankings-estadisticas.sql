-- =====================================================================================================================
-- Datos INVENTADOS para las páginas de rankings y estadísticas (115-rankings-estadisticas.sql del esquema).
-- Usa las fichas y rankings de 010-clubes.sql y 030-rankings.sql.
-- =====================================================================================================================

-- Cabecera del ranking 101 de Madrid y evolución del primer puesto.
UPDATE dbo.SFEP_Ranking_Tipos SET Jugadores = 4, Pruebas = 7, ArchivoPDF = 'Ranking Madrid.pdf', TorneosAverage = 13
WHERE TipoRanking = 101 AND IdFederacion = 13;
UPDATE dbo.SFEP_RankingFinal SET Sube = 2, JornadasPuesto = 1 WHERE TipoRanking = 101 AND IdFederacion = 13 AND NumLicencia = 900002;
GO

-- 900004 está marcado como fallecido: sin estadísticas.
UPDATE dbo.SFEP_Fichas SET Fallecido = 'N';
UPDATE dbo.SFEP_Fichas SET Fallecido = 'S' WHERE LicenciaJugador = 900004;
GO

-- Evolución de 900002 en el ranking único (y una fila de otro ranking, que no cuenta).
INSERT INTO dbo.SFEP_Ranking_Historico (Licencia, Ranking, Federacion, Fecha, Posicion, Puntos) VALUES
    (900002, 10000, 0, '2026-10-26', 3, 1100.00),
    (900002, 10000, 0, '2026-11-02', 1, 1500.40),
    (900002, 101,  13, '2026-11-02', 1, 1200.50);
GO
