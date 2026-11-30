-- =====================================================================================================================
-- Esquema de PRUEBAS de Territorios y Federaciones (operaciones paises, comunidades, provincias y federaciones de la
-- API antigua; ver docs/api-antigua/territorios.md). Solo las columnas que usa la API.
-- SUPUESTO: identificadores enteros (el ASP los escribía sin comillas en el JSON).
-- =====================================================================================================================

CREATE TABLE dbo.SFEP_Paises (
    IdPais  int          NOT NULL CONSTRAINT PK_SFEP_Paises PRIMARY KEY,
    Pais    varchar(100) NULL
);
GO

CREATE TABLE dbo.SFEP_Comunidades (
    IdComunidad  int          NOT NULL CONSTRAINT PK_SFEP_Comunidades PRIMARY KEY,
    Comunidad    varchar(100) NULL
);
GO

CREATE TABLE dbo.SFEP_Provincias (
    IdProvincia  int          NOT NULL CONSTRAINT PK_SFEP_Provincias PRIMARY KEY,
    Provincia    varchar(100) NOT NULL,
    IdComunidad  int          NULL
);
GO

-- Federaciones (0 = FEP; 1–22 autonómicas). Org_id y Secret_Key son las credenciales de la API antigua: solo las lee
-- la comprobación de la fachada Legacy y nunca salen en una respuesta. La tabla real tiene además otras claves
-- (pasarelas, PadelManager…) que la API no lee y aquí no existen.
CREATE TABLE dbo.SFEP_Federaciones (
    IdFederacion int          NOT NULL CONSTRAINT PK_SFEP_Federaciones PRIMARY KEY,
    Federacion   varchar(200) NULL,
    Abreviatura  varchar(20)  NULL,
    Comunidad    int          NULL,
    Web          varchar(300) NULL,
    Org_id       varchar(100) NULL,
    Secret_Key   varchar(200) NULL
);
GO
