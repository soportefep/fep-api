-- =====================================================================================================================
-- Esquema de PRUEBAS de un cuadro (Cuadro, Enfrentamientos) y los partidos de un jugador (ProximosPartidos).
-- Reconstrucción con SOLO las columnas que usan (docs/api-antigua/competicion-cuadros.md). Tipos SUPUESTOS.
-- =====================================================================================================================

-- Líneas del cuadro: cabeza de serie (texto), letra de previa y exento (bye).
ALTER TABLE dbo.SFEP_Torneos_Cuadros ADD CDS varchar(10) NULL, Letra char(1) NULL, Exento char(1) NULL;
GO

-- Jugadores de cada pareja: orden dentro de la pareja, nombre, inscripción y puntos.
ALTER TABLE dbo.SFEP_Torneos_Jugadores ADD OrdenPareja int NULL, Jugador varchar(200) NULL, IdInsc int NULL, Puntos decimal(10, 2) NULL;
GO

ALTER TABLE dbo.SFEP_Torneos_Desglose ADD TextoCuadros nvarchar(max) NULL, Bloqueado char(1) NULL;
GO

CREATE TABLE dbo.SFEP_Torneos_Equipos (
    Id            int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Equipos PRIMARY KEY,
    Torneo        int          NOT NULL,
    IdFederacion  int          NOT NULL,
    NumEquipo     int          NOT NULL,
    Equipo        varchar(200) NULL
);
GO

-- Clasificación de las liguillas. OJO: la columna de la categoría se llama «Categoría» (con tilde) en el ASP.
CREATE TABLE dbo.SFEP_Torneos_Liguilla (
    Id          int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Liguilla PRIMARY KEY,
    IdPrueba    int           NOT NULL,
    Genero      char(1)       NULL,
    [Categoría] varchar(50)   NULL,
    Nivel       int           NULL,
    Posicion    int           NULL,
    Pareja      varchar(300)  NULL,
    Puntos      decimal(10, 2) NULL,
    EG int NULL, EP int NULL, PG int NULL, PP int NULL, SetG int NULL, SetP int NULL, JG int NULL, JP int NULL
);
GO

-- Horarios de los partidos. Pareja1/Pareja2 = IdInsc de cada pareja.
CREATE TABLE dbo.SFEP_Torneos_Horarios (
    Id         int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Horarios PRIMARY KEY,
    IdPrueba   int          NOT NULL,
    IdPartido  int          NULL,
    Categoria  varchar(50)  NULL,
    Cuadro     varchar(20)  NULL,
    Avance     int          NULL,
    Genero     char(1)      NULL,
    Posicion   int          NULL,
    Nivel      int          NULL,
    Dia        datetime     NULL,
    Lugar      varchar(200) NULL,
    Pista      varchar(50)  NULL,
    Visible    char(1)      NULL,
    Obs        varchar(200) NULL,
    VS         char(1)      NULL,
    Pareja1    int          NULL,
    Pareja2    int          NULL
);
GO

CREATE TABLE dbo.SFEP_Torneos_Resultados (
    Id           int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Resultados PRIMARY KEY,
    IdPrueba     int          NOT NULL,
    IdPartido    int          NULL,
    Categoria    varchar(50)  NULL,
    Genero       char(1)      NULL,
    Nivel        int          NULL,
    Cuadro       varchar(20)  NULL,
    Avance       int          NULL,
    Posicion     int          NULL,
    Resultado    varchar(200) NULL,
    GanaPareja1  char(1)      NULL,
    GanaPareja2  char(1)      NULL,
    ObsEquipo1   varchar(200) NULL,
    ObsEquipo2   varchar(200) NULL
);
GO
