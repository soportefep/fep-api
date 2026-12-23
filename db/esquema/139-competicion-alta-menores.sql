-- =====================================================================================================================
-- Esquema de PRUEBAS para la inscripción de menores por parejas (AltaInscripcionesRepository): lo que Torneo_intro.asp de
-- la web del circuito leía o escribía y no estaba en 117-competicion-alta-inscripciones.sql. SUPUESTO: tipos como los que
-- escribe y lee el ASP. Cada columna solo si falta.
-- =====================================================================================================================

IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'DosCategorias') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD [DosCategorias] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'AutorizadoFEP') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [AutorizadoFEP] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'LicenciaTecnico') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [LicenciaTecnico] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Coach2') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Coach2] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'PlazaPremium') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [PlazaPremium] varchar(50) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'PlazaFed') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [PlazaFed] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'ImporteJug1') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [ImporteJug1] decimal(10,2) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'ImporteJug2') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [ImporteJug2] decimal(10,2) NULL;
GO

IF OBJECT_ID(N'dbo.SFEP_Torneos_Coach') IS NULL
    CREATE TABLE dbo.SFEP_Torneos_Coach (
        IdTorneoCoach  int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Coach PRIMARY KEY,
        IdPrueba       int           NOT NULL,
        Coach          int           NOT NULL,
        Tecnico        varchar(300)  NULL,
        Fechains       datetime      NULL,
        Borrado        char(1)       NULL,
        FechaMod       datetime      NULL,
        QuienMod       int           NULL
    );
GO
