-- =====================================================================================================================
-- Esquema de PRUEBAS para la firma del segundo coach de una pareja de menores (ResponsablesEquipoRepository y la lista de
-- coach de TorneoCompeticionRepository): lo que guarda Autorizaciones-Coach-Firmar.asp de la web del circuito. SUPUESTO:
-- tipos como los del primer coach. En la base real ya existen.
-- =====================================================================================================================

IF COL_LENGTH('dbo.SFEP_Inscripciones', 'AceptaLOPDCoach2') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [AceptaLOPDCoach2] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'AceptaCOVIDCoach2') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [AceptaCOVIDCoach2] varchar(50) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'AceptaFotosCoach2') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [AceptaFotosCoach2] char(1) NULL;
GO
