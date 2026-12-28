-- =====================================================================================================================
-- Esquema de PRUEBAS para la firma de las autorizaciones de una pareja de menores (CertificadosRepository.FirmarParejaAsync):
-- el tutor de cada jugador, que guarda Autorizaciones-Firmar.asp de la web del circuito. En la base real ya existen.
-- =====================================================================================================================

IF COL_LENGTH('dbo.SFEP_Inscripciones', 'AceptaTutor') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [AceptaTutor] varchar(50) NULL, [AceptaDNITutor] varchar(20) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'AceptaTutor2') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [AceptaTutor2] varchar(50) NULL, [AceptaDNITutor2] varchar(20) NULL;
GO
