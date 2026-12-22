-- =====================================================================================================================
-- Esquema de PRUEBAS para la firma de las autorizaciones y los certificados del capitán/a, los coach y los jueces-árbitros
-- de los torneos por equipos (ResponsablesEquipoRepository), como Camp_Equipos_Capitan_Firmar.asp,
-- Camp_Equipos_Coach_Firmar.asp y Camp_Equipos_Arbitros_Firmar.asp: protección de datos, cesión de imágenes y fecha de la
-- firma. Las del COVID ya no se usan. SUPUESTO: tipos como los que escribe el ASP. Cada columna solo si falta.
-- =====================================================================================================================

IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'AceptaLOPDCapitan') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD AceptaLOPDCapitan char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'AceptaFotosCapitan') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD AceptaFotosCapitan char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'FechaAceptacionCapitan') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD FechaAceptacionCapitan varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'AceptaLOPDCoach') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD AceptaLOPDCoach char(1) NULL, AceptaFotosCoach char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'AceptaLOPDCoach2') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD AceptaLOPDCoach2 char(1) NULL, AceptaFotosCoach2 char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'AceptaLOPDCoach3') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD AceptaLOPDCoach3 char(1) NULL, AceptaFotosCoach3 char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'AceptaLOPDCoach4') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD AceptaLOPDCoach4 char(1) NULL, AceptaFotosCoach4 char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'AceptaLOPDCoach5') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD AceptaLOPDCoach5 char(1) NULL, AceptaFotosCoach5 char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Jueces', 'FechaAceptacion') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Jueces ADD AceptaLOPD char(1) NULL, AceptaFotos char(1) NULL, FechaAceptacion varchar(30) NULL;
GO
-- Coach de un torneo de parejas (Aceptar_Coach_Clausulas.asp): AceptaLOPDCoach ya está (055).
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'AceptaFotosCoach') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD AceptaFotosCoach char(1) NULL;
GO
