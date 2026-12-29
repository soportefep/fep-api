-- =====================================================================================================================
-- Esquema de PRUEBAS para la inhabilitación nacional que impide inscribirse (SqlTolerante.InhabilitacionNacionalVigente): su
-- fecha de fin, que escribe gestion/Sanciones_Nueva.asp. El nombre de la columna está así en la base real. SUPUESTO: tipo
-- texto, como FechaSancion. En la base real ya existe.
-- =====================================================================================================================

IF COL_LENGTH('dbo.SFEP_Sanciones', 'FechaInhabiltaNacional') IS NULL
    ALTER TABLE dbo.SFEP_Sanciones ADD [FechaInhabiltaNacional] varchar(30) NULL;
GO
