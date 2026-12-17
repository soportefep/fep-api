-- =====================================================================================================================
-- Esquema de PRUEBAS para eliminar un equipo inscrito y la lista de clubes preinscritos (InscripcionesEquiposRepository).
-- Camp_Equipos_Equipo_Intro.asp (accion=eliminar) escribe FechaMod con now() y QuienMod = 48 en el equipo y sus jugadores.
-- SUPUESTO: FechaMod de texto en el equipo y datetime en los jugadores, para probar los dos tipos que admite el UPDATE.
-- =====================================================================================================================

ALTER TABLE dbo.SFEP_Torneos ADD ClaseEquipos varchar(30) NULL, Preinscripcion char(1) NULL;
GO

ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD
    NumEquipo int NULL, Grupo2 varchar(10) NULL, FechaMod varchar(30) NULL, QuienMod int NULL;
GO

ALTER TABLE dbo.SFEP_Inscripciones_Equipos_Jugadores ADD FechaMod datetime NULL, QuienMod int NULL;
GO

-- Preinscripción de los clubes (Camp_Equipos_AltaClubAA.asp / AltaClubAC.asp). SUPUESTO: tipos como el formulario del ASP.
-- MandadoMail es la fecha en la que se mandó la clave (Torneos_AccesoEquipos_MandarMail.asp escribe now()), no S/N.
CREATE TABLE dbo.SFEP_TorneosEquipos_Acesso (
    IdAcceso      int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_TorneosEquipos_Acesso PRIMARY KEY,
    IdPrueba      int           NOT NULL,
    IdClub        varchar(20)   NULL,
    NombreClub    varchar(200)  NULL,
    IdFederacion  int           NULL,
    DNI           varchar(20)   NULL,
    Responsable   varchar(200)  NULL,
    Email         varchar(200)  NULL,
    Telefono      varchar(30)   NULL,
    CodigoAcceso  varchar(50)   NULL,
    EquiposMasc   varchar(10)   NULL,
    EquiposFem    varchar(10)   NULL,
    EquiposMix    varchar(10)   NULL,
    MandadoMail   varchar(30)   NULL,
    FechaMod      varchar(30)   NULL,
    Borrado       char(1)       NULL,
    QuienMod      int           NULL,
    Resguardo1    varchar(200)  NULL,
    Resguardo2    varchar(200)  NULL,
    FP            varchar(10)   NULL,
    Precio        int           NULL,
    OrderPasarela int           NULL,
    CodigoPasarela varchar(20)  NULL
);
GO

-- Quién puede preinscribirse (gestion/Torneos_EquiposPermitidos.asp): '1111111' todos, '1111110' los renovados, o clubes.
CREATE TABLE dbo.SFEP_Torneos_Equipos_Participantes (
    IdPrueba  int          NOT NULL,
    Genero    char(1)      NULL,
    Categoria varchar(50)  NULL,
    Equipo    varchar(20)  NULL
);
GO
