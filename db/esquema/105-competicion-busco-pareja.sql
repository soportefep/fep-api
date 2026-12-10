-- =====================================================================================================================
-- Esquema de PRUEBAS de «Busco pareja» de los torneos de menores (BuscoParejaRepository).
--
-- Del ASP solo se ven Torneo, Licencia, Estado ('P' en la lista, 'V' inscrito) y FechaEstado de SFEP_Torneos_BuscoPareja
-- (Camp_Parejas_Menores_intro.asp, gestion/0-Duplicado.asp) e IdContacto, QuienLicencia, QuienJugador, QuienEmail y
-- Mensaje de SFEP_Torneos_BuscoPareja_Contactos (gestion/1-CorreccionesSistema.asp). El resto de columnas es SUPUESTO,
-- deducido del formulario de la web de menores (Busco-Pareja): confirmar con el esquema real (docs/bd/busco-pareja.md).
--
-- SFEP_Fichas.ClaveMod: segunda excepción a «sin columnas con secretos». La API no la lee nunca: solo la compara en la
-- BD para comprobar la clave personal (como Acceso-BuscoPareja). Aquí lleva claves inventadas.
-- =====================================================================================================================

ALTER TABLE dbo.SFEP_Fichas ADD ClaveMod varchar(50) NULL;
GO

CREATE TABLE dbo.SFEP_Torneos_BuscoPareja (
    IdBuscoPareja  int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_BuscoPareja PRIMARY KEY,
    Torneo         int           NOT NULL,
    Licencia       int           NOT NULL,
    Jugador        varchar(300)  NULL,
    Genero         char(1)       NULL,
    Categoria      varchar(20)   NULL,
    Lado           varchar(10)   NULL,
    Provincia      varchar(50)   NULL,
    Email          varchar(150)  NULL,
    Observaciones  varchar(1000) NULL,
    Fecha          datetime      NULL,
    Estado         char(1)       NULL,
    FechaEstado    datetime      NULL
);
GO

CREATE TABLE dbo.SFEP_Torneos_BuscoPareja_Contactos (
    IdContacto     int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_BuscoPareja_Contactos PRIMARY KEY,
    IdBuscoPareja  int           NOT NULL,
    QuienLicencia  int           NULL,
    QuienJugador   varchar(300)  NULL,
    QuienEmail     varchar(150)  NULL,
    Mensaje        varchar(max)  NULL,
    Fecha          datetime      NULL
);
GO
