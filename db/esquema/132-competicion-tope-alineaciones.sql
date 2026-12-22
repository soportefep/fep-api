-- Minutos antes del partido en que se cierra la alineación de un torneo por equipos (Equipos-Alineaciones-*.asp la leen, pero
-- usan 30 fijos). Vacío o 0: 30. SUPUESTO: int. La columna ya existe en producción.
IF COL_LENGTH('dbo.SFEP_Torneos', 'MinutosTopeAlineaciones') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD MinutosTopeAlineaciones int NULL;
GO
