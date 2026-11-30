-- =====================================================================================================================
-- Esquema de PRUEBAS de Competición: cuadros visibles (Cat_Visibles) y torneos de un jugador (CampeonatosJugador).
-- Reconstrucción con SOLO las columnas que usan esas operaciones (docs/api-antigua/competicion.md). Tipos SUPUESTOS.
-- =====================================================================================================================

-- IdTorneo + IdFederacion es la clave interna con la que se unen cuadros y jugadores; Provincia del torneo.
ALTER TABLE dbo.SFEP_Torneos ADD
    IdTorneo    int      NULL,
    Provincia   int      NULL,
    VerCuadros  char(1)  NULL;
GO

-- Desglose: visibilidad, si hay 2ª categoría y si cada consolación es «espejo» (1 = no se muestra). SUPUESTO: int.
ALTER TABLE dbo.SFEP_Torneos_Desglose ADD
    Visible           char(1) NULL,
    Borrado           char(1) NULL,
    VerCuadros        char(1) NULL,
    Cat2              int     NULL,
    Consola1 int NULL, Consola2 int NULL, Consola3 int NULL, Consola4 int NULL, Consola5 int NULL,
    Consola6 int NULL, Consola7 int NULL, Consola8 int NULL, Consola9 int NULL, Consola10 int NULL,
    ConsolaPrevia     int     NULL,
    ConsolaPrePrevia  int     NULL,
    ConsolaPrevia2 int NULL, ConsolaPrevia3 int NULL, ConsolaPrevia4 int NULL, ConsolaPrevia5 int NULL;
GO

-- Posiciones de los cuadros (aquí solo las columnas que identifican cada cuadro).
CREATE TABLE dbo.SFEP_Torneos_Cuadros (
    Id            int         NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Cuadros PRIMARY KEY,
    IdTorneo      int         NOT NULL,
    IdFederacion  int         NOT NULL,
    Categoria     varchar(50) NULL,
    Genero        char(1)     NULL,
    Cuadro        char(20)    NULL,      -- char: el ASP hacía RTRIM
    Nivel         int         NULL
);
GO

-- Orden de presentación de cada (nivel, cuadro).
CREATE TABLE dbo.SFEP_Torneos_OrdenCuadros (
    Id      int         NOT NULL CONSTRAINT PK_SFEP_Torneos_OrdenCuadros PRIMARY KEY,
    Nivel   int         NOT NULL,
    Cuadro  varchar(20) NOT NULL
);
GO

-- Nombre personalizado de un cuadro.
CREATE TABLE dbo.SFEP_Torneos_Cuadros_Nombres (
    Id         int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Cuadros_Nombres PRIMARY KEY,
    IdPrueba   int          NOT NULL,
    Nivel      int          NULL,
    Categoria  varchar(50)  NULL,
    Genero     char(1)      NULL,
    Cuadro     varchar(20)  NULL,
    Nombre     varchar(100) NULL
);
GO

-- Inscripciones de parejas. SUPUESTO: Aleatorio = código de inscripción (texto).
CREATE TABLE dbo.SFEP_Inscripciones (
    IdInsc         int         NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Inscripciones PRIMARY KEY,
    IdPrueba       int         NOT NULL,
    Jug1_Licencia  int         NULL,
    Jug2_Licencia  int         NULL,
    Aleatorio      varchar(20) NULL,
    Borrado        char(1)     NULL
);
GO

-- Jugadores en los cuadros. SUPUESTO: Torneo = IdTorneo; IdFicha guarda el nº de licencia.
CREATE TABLE dbo.SFEP_Torneos_Jugadores (
    Id            int NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Jugadores PRIMARY KEY,
    IdFederacion  int NOT NULL,
    Torneo        int NOT NULL,
    IdFicha       int NULL
);
GO

-- Categorías de los torneos de liga.
CREATE TABLE dbo.SFEP_Torneos_Ligas (
    IdCat     int     NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Ligas PRIMARY KEY,
    IdPrueba  int     NOT NULL,
    Genero    char(1) NULL,
    AnoMin    int     NULL,
    AnoMax    int     NULL,
    Visible   char(1) NULL,
    Borrado   char(1) NULL
);
GO
