-- =====================================================================================================================
-- Esquema de PRUEBAS de la gestión nueva (FEP.Gestion): usuarios del SFEP y sus permisos (login provisional) y lo que
-- escribe el módulo de Noticias (gestion/noticias del SFEP). Completa SFEP_Noticias (085, 087) y SFEP_Torneos (010).
-- Tipos comprobados en solo lectura contra la BD real (18/12/2026): SFEP_Usuarios.Federacion es int, Usuario nchar(10).
-- =====================================================================================================================

CREATE TABLE dbo.SFEP_Usuarios (
    IdUsuario      int           NOT NULL CONSTRAINT PK_SFEP_Usuarios PRIMARY KEY,
    usuario        varchar(50)   NULL,
    clave          varchar(50)   NULL,
    NombreUsuario  varchar(200)  NULL,
    email          varchar(200)  NULL,
    Federacion     varchar(10)   NULL,     -- int en la BD real; texto aquí para probar valores raros (SqlTolerante.Entero)
    activo         char(1)       NULL,
    bORRADO        char(1)       NULL
);
GO

CREATE TABLE dbo.SFEP_Usuarios_Permisos (
    IdUsuario  int          NOT NULL,
    IdOpcion   varchar(10)  NOT NULL,      -- «7-1» = Portal web → Noticias
    Permiso    char(1)      NULL
);
GO

ALTER TABLE dbo.SFEP_Noticias ADD
    Ano          char(4)       NULL,     -- texto en la BD real
    TextoLink    varchar(200)  NULL,
    Foto1G       varchar(200)  NULL,
    Foto2        varchar(200)  NULL,
    Foto2G       varchar(200)  NULL,
    QuienMod     int           NULL,
    Torneo       int           NULL,
    Apartado     int           NULL,
    Microsite    int           NULL;
GO

IF COL_LENGTH('dbo.SFEP_Torneos', 'Ciudad') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD Ciudad varchar(100) NULL;
GO

CREATE TABLE dbo.SFEP_Web (
    IdApartado  int           NOT NULL CONSTRAINT PK_SFEP_Web PRIMARY KEY,
    Apartado    varchar(300)  NULL,
    Link        varchar(500)  NULL,
    Site        varchar(10)   NULL
);
GO
