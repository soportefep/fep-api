-- =====================================================================================================================
-- Esquema de PRUEBAS del módulo Clubes (buscador y ficha de club).
--
-- NO es el esquema real de la BD FEP: es una reconstrucción con SOLO las columnas que usan las consultas de la API
-- (GET /api/v1/clubes, /clubes/filtros y /clubes/{id}), sacada de:
--   - los repositorios de web-fep-002 (ClubesRepository, FichaClubRepository) y sus comentarios SUPUESTO;
--   - el catálogo docs/bd/catalogo-tablas.csv (SQL de la web actual) y la documentación de la API antigua.
-- Cada tipo marcado «SUPUESTO» hay que confirmarlo con el esquema real (sistemas). Cuando llegue, se sustituye por el
-- script real de estas tablas y los tests dirán si alguna consulta no encaja.
--
-- Deliberadamente NO incluye columnas con secretos (Secret_Key, AccessToken, ClaveMod…): la API nunca las lee.
-- La base de datos se crea con COLLATE Modern_Spanish_CI_AS (SUPUESTO: sin distinguir mayúsculas, sí acentos).
-- =====================================================================================================================

-- Provincias. SUPUESTO: IdProvincia e IdComunidad enteros (el ASP los comparaba sin comillas).
CREATE TABLE dbo.SFEP_Provincias (
    IdProvincia  int          NOT NULL CONSTRAINT PK_SFEP_Provincias PRIMARY KEY,
    Provincia    varchar(100) NOT NULL,
    IdComunidad  int          NULL
);
GO

-- Federaciones (0 = FEP; 1–22 autonómicas). Solo columnas no sensibles.
CREATE TABLE dbo.SFEP_Federaciones (
    IdFederacion int          NOT NULL CONSTRAINT PK_SFEP_Federaciones PRIMARY KEY,
    Abreviatura  varchar(20)  NULL,
    Comunidad    int          NULL,
    Web          varchar(300) NULL
);
GO

-- Clubes. SUPUESTO: IdClub char(7) con ceros a la izquierda (la API antigua lo documenta como char 7; el ASP lo
-- comparaba entre comillas). Provincia y Comunidad enteros. CP y teléfonos como texto (el repositorio los convierte).
CREATE TABLE dbo.SFEP_Clubes (
    IdClub       char(7)      NOT NULL CONSTRAINT PK_SFEP_Clubes PRIMARY KEY,
    Club         varchar(200) NULL,
    Presidente   varchar(200) NULL,
    Direccion    varchar(300) NULL,
    CP           varchar(10)  NULL,
    Localidad    varchar(150) NULL,
    Provincia    int          NULL,
    Comunidad    int          NULL,
    Telefono     varchar(30)  NULL,
    Telefono2    varchar(30)  NULL,
    Email        varchar(200) NULL,
    Web          varchar(300) NULL
);
GO

-- Afiliación anual del club. SUPUESTO: [Año] entero y Renovado 'S'/'N'.
CREATE TABLE dbo.SFEP_Clubes_Licencia (
    IdClub       char(7)      NOT NULL,
    [Año]        int          NOT NULL,
    Renovado     char(1)      NULL,
    CONSTRAINT PK_SFEP_Clubes_Licencia PRIMARY KEY (IdClub, [Año])
);
GO

-- Fichas de personas (solo lo que usa la ficha de club). SUPUESTO: LicenciaJugador entero; FechaNac texto
-- dd/mm/aaaa (la consulta usa TRY_CONVERT(date, FechaNac, 103), que admite texto y fecha).
CREATE TABLE dbo.SFEP_Fichas (
    IdFicha          int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Fichas PRIMARY KEY,
    LicenciaJugador  int          NULL,
    Nombre           varchar(100) NULL,
    Apellido1        varchar(100) NULL,
    Apellido2        varchar(100) NULL,
    Genero           char(1)      NULL,
    FechaNac         varchar(10)  NULL
);
GO

-- Licencias por año. IdLicencia es el NÚMERO de licencia (la consulta une SFEP_Fichas.LicenciaJugador = IdLicencia).
-- SUPUESTO: Tipo J/T/A/E/S, Tramitado 'S'/'N', ClubLicencia y ClubNacional con el IdClub.
CREATE TABLE dbo.SFEP_Licencia (
    Id            int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Licencia PRIMARY KEY,
    IdLicencia    int          NOT NULL,
    [Año]         int          NOT NULL,
    Tipo          char(1)      NOT NULL,
    Tramitado     char(1)      NULL,
    ClubLicencia  char(7)      NULL,
    ClubNacional  char(7)      NULL
);
GO

-- Torneos (solo lo que usa la ficha de club). SUPUESTO: FechaFin datetime; Club con el IdClub organizador.
CREATE TABLE dbo.SFEP_Torneos (
    IdPrueba         int          NOT NULL CONSTRAINT PK_SFEP_Torneos PRIMARY KEY,
    IdFederacion     int          NOT NULL,
    Torneo           varchar(300) NULL,
    FechaFin         datetime     NULL,
    ModalidadTorneo  varchar(50)  NULL,
    Club             varchar(20)  NULL,
    Borrado          char(1)      NULL,
    Visible          char(1)      NULL
);
GO

-- Desglose por categorías del torneo (la ficha de club solo comprueba que exista alguna fila).
CREATE TABLE dbo.SFEP_Torneos_Desglose (
    Id        int NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Desglose PRIMARY KEY,
    IdPrueba  int NOT NULL
);
GO
