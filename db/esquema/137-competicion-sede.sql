-- Segunda sede de un torneo, en texto libre (Campeonatos.asp y Camp_*.asp la enseñan tras el club, o sola si no hay club).
-- SUPUESTO: nvarchar(300). La columna ya existe en producción.
IF COL_LENGTH('dbo.SFEP_Torneos', 'Club2') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD Club2 nvarchar(300) NULL;
GO
