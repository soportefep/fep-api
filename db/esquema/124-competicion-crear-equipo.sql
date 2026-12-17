-- =====================================================================================================================
-- Esquema de PRUEBAS para crear un equipo con la clave del club (ModificacionEquiposRepository.Crear): las columnas que
-- leen Camp_Equipos_Equipo.asp y Camp_Equipos_Equipo_Intro.asp. SUPUESTO: tipos como los que escriben esos ASP.
-- =====================================================================================================================
IF COL_LENGTH('dbo.SFEP_Torneos', 'TecnicoCapitan') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD TecnicoCapitan char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'NumJugadoresPuntuan') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD NumJugadoresPuntuan int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'Quien') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD Quien varchar(30) NULL;
GO

IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'Idacceso') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD Idacceso int NULL;
GO
