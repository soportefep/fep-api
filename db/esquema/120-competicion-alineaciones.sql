-- =====================================================================================================================
-- Esquema de PRUEBAS para las alineaciones de los equipos (AlineacionesEquiposRepository), como Equipos-Alineaciones-*.asp
-- y Equipos-Alineaciones_Intro.asp. SUPUESTO: tipos como los que escribe y lee el ASP. Cada columna solo si falta.
-- =====================================================================================================================

IF COL_LENGTH('dbo.SFEP_Torneos_ResultadosEquipos', 'ModQuien') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_ResultadosEquipos ADD [ModQuien] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_ResultadosEquipos', 'FechaQuien') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_ResultadosEquipos ADD [FechaQuien] datetime NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos_Jugadores', 'Categoriasup') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos_Jugadores ADD [Categoriasup] varchar(50) NULL;
GO
IF OBJECT_ID('dbo.SFEP_Torneos_Alineaciones') IS NULL
    CREATE TABLE dbo.SFEP_Torneos_Alineaciones (
        Id            int            NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Alineaciones PRIMARY KEY,
        IdEquipo      int            NULL,
        FechaIntro    datetime       NULL,
        QuienIntro    int            NULL,
        NumPartido    int            NULL,
        Numlicencia1  int            NULL,
        Jugador1      varchar(300)   NULL,
        Puntos1       decimal(10, 2) NULL,
        NumLIcencia2  int            NULL,
        Jugador2      varchar(300)   NULL,
        Puntos2       decimal(10, 2) NULL
    );
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'TipolicCapitan') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD [TipolicCapitan] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'LicenciaCapitan') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD [LicenciaCapitan] int NULL;
GO
