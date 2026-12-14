-- =====================================================================================================================
-- Esquema de PRUEBAS para los coach de los equipos (TorneoCompeticionRepository.EquiposAsync), como
-- Camp_Equipos_Integrantes.asp: Coach a Coach5 y su firma (FechaAceptacionCoach…) en SFEP_Inscripciones_Equipos, y el
-- nombre y el Registro Nacional de Técnicos (AutorizacionLOPDTecnico) de la ficha del técnico (LicenciaTecnico).
-- SUPUESTO: tipos como los que escribe y lee el ASP. Cada columna solo si falta.
-- =====================================================================================================================

IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'Coach') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD [Coach] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'FechaAceptacionCoach') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD [FechaAceptacionCoach] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'Coach2') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD [Coach2] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'FechaAceptacionCoach2') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD [FechaAceptacionCoach2] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'Coach3') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD [Coach3] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'FechaAceptacionCoach3') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD [FechaAceptacionCoach3] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'Coach4') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD [Coach4] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'FechaAceptacionCoach4') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD [FechaAceptacionCoach4] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'Coach5') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD [Coach5] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'FechaAceptacionCoach5') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD [FechaAceptacionCoach5] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'LicenciaTecnico') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [LicenciaTecnico] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'NombreCompleto') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [NombreCompleto] varchar(300) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'AutorizacionLOPDTecnico') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [AutorizacionLOPDTecnico] char(1) NULL;
GO
