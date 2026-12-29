-- =====================================================================================================================
-- Esquema de PRUEBAS de «Busco pareja» de los torneos de menores (BuscoParejaRepository).
--
-- Columnas y tipos iguales a los de la BD real, leídos el 29/12/2026 (docs/bd/busco-pareja.md).
--
-- SFEP_Fichas.ClaveMod: segunda excepción a «sin columnas con secretos». La API no la lee nunca: solo la compara en la
-- BD para comprobar la clave personal (como Acceso-BuscoPareja). Aquí lleva claves inventadas.
-- =====================================================================================================================

ALTER TABLE dbo.SFEP_Fichas ADD ClaveMod varchar(50) NULL;
GO

CREATE TABLE dbo.SFEP_Torneos_BuscoPareja (
    IdBP           int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_BuscoPareja PRIMARY KEY,
    Torneo         int           NULL,
    Licencia       int           NULL,
    Jugador        nvarchar(255) NULL,
    Genero         char(1)       NULL,
    Categoria      nvarchar(150) NULL,
    Lado           nchar(10)     NULL,
    Provincia      nvarchar(50)  NULL,
    Email          nvarchar(100) NULL,
    Observaciones  ntext         NULL,
    Fecha          smalldatetime NULL,
    Aleatorio      nvarchar(50)  NULL,
    Estado         char(1)       NULL,
    FechaEstado    smalldatetime NULL
);
GO

CREATE TABLE dbo.SFEP_Torneos_BuscoPareja_Contactos (
    IdContacto     int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_BuscoPareja_Contactos PRIMARY KEY,
    IdBP           int           NULL,
    QuienLicencia  int           NULL,
    QuienJugador   nvarchar(255) NULL,
    QuienEmail     nvarchar(100) NULL,
    Mensaje        ntext         NULL,
    FechaContacto  smalldatetime NULL
);
GO
