-- Copa por parejas: la federación que inscribe (Camp_Parejas_Copa_intro.asp la guardaba en Ayuntamiento).
-- Solo para la base de pruebas: en la real la columna ya existe.
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Ayuntamiento') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Ayuntamiento] varchar(100) NULL;
GO
