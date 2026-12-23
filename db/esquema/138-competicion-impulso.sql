-- Página del torneo en otra web, sin «https://» (Impulso.asp y Campeonatos.asp). SUPUESTO: nvarchar(400). Ya existe en producción.
IF COL_LENGTH('dbo.SFEP_Torneos', 'LinkCuadros') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD LinkCuadros nvarchar(400) NULL;
GO
