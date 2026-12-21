-- Quién puntúa en un equipo (Camp_Equipos_Puntua.asp): plazo del torneo y jugadores/as que se pueden cambiar.
-- SUPUESTO: FechaFijarPuntua guardada como texto de fecha, igual que FechaInscripcion; PuntuaVariable 'S'/'N' como Puntua.
IF COL_LENGTH('dbo.SFEP_Torneos', 'FechaFijarPuntua') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD FechaFijarPuntua varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos_Jugadores', 'PuntuaVariable') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos_Jugadores ADD PuntuaVariable char(1) NULL;
GO
