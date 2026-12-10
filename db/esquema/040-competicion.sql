-- =====================================================================================================================
-- Esquema de PRUEBAS del módulo Competición (calendario, torneos y categorías).
--
-- NO es el esquema real de la BD FEP: es una reconstrucción con SOLO las columnas que leen Calendario, Listado_Torneos,
-- Categorias_Torneo y TorneosFinalizadosJugador de la API antigua (docs/api-antigua/competicion.md). Cada tipo marcado
-- «SUPUESTO» hay que confirmarlo con el esquema real (sistemas).
-- =====================================================================================================================

-- Columnas de torneos que no usaban los módulos anteriores. SUPUESTO: fechas datetime; Liga 'S'/'N'.
ALTER TABLE dbo.SFEP_Torneos ADD
    FechaInicio       datetime     NULL,
    FechaInscripcion  datetime     NULL,
    TipoTorneo        char(20)     NULL,     -- char: el ASP hacía RTRIM
    Ciudad            varchar(100) NULL,
    Liga              char(1)      NULL;
GO

-- Categorías de cada torneo. SUPUESTO: AnoMin/AnoMax son AÑOS DE NACIMIENTO (el más antiguo y el más reciente).
ALTER TABLE dbo.SFEP_Torneos_Desglose ADD
    Tipo         varchar(50)  NULL,
    Descripcion  varchar(100) NULL,
    Genero       char(1)      NULL,
    AnoMin       int          NULL,
    AnoMax       int          NULL;
GO

-- Categorías de menores con su año inicial (las absolutas no tienen fila).
CREATE TABLE dbo.SFEP_CategoriasMenores (
    Texto       varchar(50) NOT NULL CONSTRAINT PK_SFEP_CategoriasMenores PRIMARY KEY,
    AnoInicial  int         NULL
);
GO

-- Calendario de competición de cada federación. SUPUESTO: Año entero; Categoria = Idcategoria.
CREATE TABLE dbo.SFEP_Calendario_Categorias (
    Idcategoria  int          NOT NULL CONSTRAINT PK_SFEP_Calendario_Categorias PRIMARY KEY,
    Categoria    varchar(100) NULL
);
GO

CREATE TABLE dbo.SFEP_Calendario (
    IdCalendario int         NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Calendario PRIMARY KEY,
    [Año]       int          NOT NULL,
    Federacion  int          NOT NULL,
    Categoria   int          NULL,
    FechaIni    datetime     NULL,
    FechaFin    datetime     NULL,
    Campeonato  varchar(300) NULL,
    Sede        varchar(200) NULL,
    Visible     char(1)      NULL
);
GO
