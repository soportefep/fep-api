-- Clasificatorios de menores (Camp_Clasificatorio.asp): el torneo que los agrupa y el ligado de cada uno. SUPUESTO: int. Ya existen en producción.
IF COL_LENGTH('dbo.SFEP_Torneos', 'TorneoPadre') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD TorneoPadre int NULL CONSTRAINT DF_SFEP_Torneos_TorneoPadre DEFAULT 0;
IF COL_LENGTH('dbo.SFEP_Torneos', 'TorneoLigado') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD TorneoLigado int NULL CONSTRAINT DF_SFEP_Torneos_TorneoLigado DEFAULT 0;
GO
