-- =====================================================================================================================
-- Esquema de PRUEBAS para eliminar un equipo inscrito y la lista de clubes preinscritos (InscripcionesEquiposRepository).
-- Camp_Equipos_Equipo_Intro.asp (accion=eliminar) escribe FechaMod con now() y QuienMod = 48 en el equipo y sus jugadores.
-- SUPUESTO: FechaMod de texto en el equipo y datetime en los jugadores, para probar los dos tipos que admite el UPDATE.
-- =====================================================================================================================

ALTER TABLE dbo.SFEP_Torneos ADD ClaseEquipos varchar(30) NULL;
GO

ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD
    NumEquipo int NULL, Grupo2 varchar(10) NULL, FechaMod varchar(30) NULL, QuienMod int NULL;
GO

ALTER TABLE dbo.SFEP_Inscripciones_Equipos_Jugadores ADD FechaMod datetime NULL, QuienMod int NULL;
GO

-- Preinscripción de los clubes (Camp_Equipos_AltaClubAA.asp / AltaClubAC.asp). SUPUESTO: tipos como el formulario del ASP.
CREATE TABLE dbo.SFEP_TorneosEquipos_Acesso (
    Id            int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_TorneosEquipos_Acesso PRIMARY KEY,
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
    MandadoMail   char(1)       NULL,
    FechaMod      varchar(30)   NULL,
    Borrado       char(1)       NULL
);
GO
