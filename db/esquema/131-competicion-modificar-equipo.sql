-- Modificar un equipo (Camp_Equipos_Equipo_Intro.asp): cada jugador/a nuevo se guarda con su nacionalidad y su género, y
-- después de guardar queda el historial con los jugadores/as del equipo. SUPUESTO: tipos como los del resto de la tabla.
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos_Jugadores', 'Nacionalidad') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos_Jugadores ADD Nacionalidad varchar(20) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos_Jugadores', 'Genero') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos_Jugadores ADD Genero char(1) NULL;
GO
IF OBJECT_ID(N'dbo.SFEP_Inscripciones_Equipos_Historial') IS NULL
    CREATE TABLE dbo.SFEP_Inscripciones_Equipos_Historial (
        Id       int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Inscripciones_Equipos_Historial PRIMARY KEY,
        IdEquipo int          NULL,
        IdAcceso int          NULL,
        FechaMod varchar(30)  NULL,
        Capitan  varchar(200) NULL,
        Licencia int          NULL,
        Jugador  varchar(300) NULL
    );
GO
