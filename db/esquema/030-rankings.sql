-- =====================================================================================================================
-- Esquema de PRUEBAS del módulo Rankings.
--
-- NO es el esquema real de la BD FEP: es una reconstrucción con SOLO las columnas que leen las operaciones de rankings
-- de la API antigua (RankingFed, CategoriasRanking, RankingFinal, RankingTorneo, RankingHistorial, Ranking_FEP y
-- FCP_RnkUnico), sacada de su SQL (docs/api-antigua/rankings.md) y del catálogo docs/bd/catalogo-tablas.csv.
-- Cada tipo marcado «SUPUESTO» hay que confirmarlo con el esquema real (sistemas). El repositorio convierte los números
-- con CAST, así que funciona aunque la columna real sea float o decimal.
-- =====================================================================================================================

-- Columnas que los rankings leen de tablas ya creadas en 010-clubes.sql.
-- SUPUESTO: DNI y NumTerritorial texto; Provincia de la ficha entera; Federacion de la licencia entera; Año del torneo.
ALTER TABLE dbo.SFEP_Fichas ADD
    NombreCompleto  varchar(300) NULL,
    DNI             varchar(20)  NULL,
    Provincia       int          NULL,
    NumTerritorial  varchar(20)  NULL;
GO

ALTER TABLE dbo.SFEP_Licencia ADD Federacion int NULL;
GO

ALTER TABLE dbo.SFEP_Torneos ADD [Año] int NULL;
GO

-- Último año con licencia de cada jugador. En la BD real es una vista o consulta guardada que la API antigua une con
-- SFEP_Licencia por (LicenciaJugador, Ano, Tipo). SUPUESTO: año más reciente de la licencia de tipo 'J'.
CREATE VIEW dbo.JugadorUltimoAno AS
    SELECT l.IdLicencia AS LicenciaJugador, MAX(l.[Año]) AS Ano, l.Tipo
    FROM dbo.SFEP_Licencia AS l
    WHERE l.Tipo = 'J'
    GROUP BY l.IdLicencia, l.Tipo;
GO

-- Rankings. SUPUESTO: clave (TipoRanking, IdFederacion); Visible/Borrado/SumaDeRankings 'S'/'N'; FechaAct datetime.
CREATE TABLE dbo.SFEP_Ranking_Tipos (
    TipoRanking     int          NOT NULL,
    IdFederacion    int          NOT NULL,
    Ranking         char(60)     NULL,     -- char: el ASP hacía RTRIM
    Modalidad       varchar(50)  NULL,
    Genero          char(1)      NULL,
    Categoria       varchar(50)  NULL,
    Visible         char(1)      NULL,
    Borrado         char(1)      NULL,
    SumaDeRankings  char(1)      NULL,
    FechaAct        datetime     NULL,
    CONSTRAINT PK_SFEP_Ranking_Tipos PRIMARY KEY (TipoRanking, IdFederacion)
);
GO

-- Clasificación calculada. SUPUESTO: Puntos y PuntosTotal pueden tener decimales (la web los muestra con FormatNumber).
CREATE TABLE dbo.SFEP_RankingFinal (
    Id              int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_RankingFinal PRIMARY KEY,
    IdFederacion    int           NOT NULL,
    TipoRanking     int           NOT NULL,
    NumLicencia     int           NOT NULL,
    IdFicha         int           NULL,
    Posicion        int           NULL,
    Nombre          varchar(100)  NULL,
    Apellido1       varchar(100)  NULL,
    Apellido2       varchar(100)  NULL,
    TorneosJugador  int           NULL,
    PuntosTotal     decimal(12, 2) NULL,
    Torneos         int           NULL,
    Puntos          decimal(12, 2) NULL
);
GO

-- Puntos de cada jugador en cada torneo. SUPUESTO: IdJugador = nº de licencia; EstaSumando 'S'/'N'.
CREATE TABLE dbo.SFEP_RankingTorneos (
    Id           int            NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_RankingTorneos PRIMARY KEY,
    IdPrueba     int            NOT NULL,
    Federacion   int            NOT NULL,
    Ranking      int            NOT NULL,
    IdJugador    int            NOT NULL,
    Ronda        char(20)       NULL,
    Extra        varchar(50)    NULL,
    Puntos       decimal(12, 2) NULL,
    Obs          varchar(200)   NULL,
    EstaSumando  char(1)        NULL
);
GO

-- Qué torneos puntúan en qué ranking. SUPUESTO: SumaRanking cualquier valor no nulo = suma.
CREATE TABLE dbo.SFEP_Torneos_Rankings (
    Id           int         NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Rankings PRIMARY KEY,
    IdPrueba     int         NOT NULL,
    Ranking      int         NOT NULL,
    SumaRanking  varchar(10) NULL
);
GO
