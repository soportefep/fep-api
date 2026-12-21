-- Selecciones autonómicas (Camp_Equipos_Selecciones_Intro.asp): cada jugador/a va con su opción en ObsSelecciones
-- (Licencia_36_meses, Nacido_Comunidad o Residente). SUPUESTO: varchar(50), como las otras columnas de texto cortas.
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos_Jugadores', 'ObsSelecciones') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos_Jugadores ADD ObsSelecciones varchar(50) NULL;
GO
