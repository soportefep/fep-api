-- =====================================================================================================================
-- Esquema de PRUEBAS de las ligas por equipos (calendario, eliminatorias y actas). Reconstrucción con SOLO las columnas
-- que usan Ligas_Calendario, Ligas_DetalleEliminatoria, Ligas_EquiposEliminatoria, Ligas_ActaEliminatoria y
-- Ligas_AccesoActa (docs/api-antigua/ligas.md). Tipos SUPUESTOS.
-- =====================================================================================================================

-- Partidos por eliminatoria de cada grupo (1–6).
ALTER TABLE dbo.SFEP_Torneos_Ligas ADD PartidosElim int NULL;
GO

-- Jornada de cada emparejamiento de liga (Avance = número de eliminatoria; Pareja = NumEquipo).
ALTER TABLE dbo.SFEP_Torneos_Cuadros ADD Jornada int NULL;
GO

-- Equipos de la liga en el cuadro: género y grupo (Categoria = IdCat).
ALTER TABLE dbo.SFEP_Torneos_Equipos ADD Genero char(1) NULL, Categoria int NULL;
GO

-- Resultado global de cada eliminatoria y verificación del acta (A confirmada, D denegada, P pendiente; 48 = sistema).
ALTER TABLE dbo.SFEP_Torneos_Resultados ADD
    PartidosEquipo1    int      NULL,
    PartidosEquipo2    int      NULL,
    Verificado_Estado  char(1)  NULL,
    Verificado_Fecha   datetime NULL,
    Verificado_Quien   int      NULL;
GO

-- Dos propuestas de fecha cuando aún no hay día.
ALTER TABLE dbo.SFEP_Torneos_Horarios ADD opcion1 datetime NULL, opcion2 datetime NULL;
GO

-- Fechas de cada jornada de un grupo (Categoria = IdCat).
CREATE TABLE dbo.SFEP_Torneos_Ligas_Jornadas (
    Id         int      NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Ligas_Jornadas PRIMARY KEY,
    IdPrueba   int      NOT NULL,
    Categoria  int      NULL,
    Jornada    int      NULL,
    FechaIni   datetime NULL,
    FechaFin   datetime NULL
);
GO

-- Cada partido de una eliminatoria. Licencias de los cuatro jugadores; GanaPareja1 entero 1/0 (SUPUESTO: el ASP lo
-- compara con 1).
CREATE TABLE dbo.SFEP_Torneos_ResultadosEquipos (
    Id            int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_ResultadosEquipos PRIMARY KEY,
    IdPrueba      int          NOT NULL,
    Genero        varchar(5)   NULL,   -- columnas de los campeonatos por equipos (la clave de su resultado)
    Nivel         int          NULL,
    Posicion      int          NULL,
    Equipo1       int          NULL,
    Equipo2       int          NULL,
    GanaPareja2   int          NULL,
    Categoria     varchar(50)  NULL,
    Cuadro        varchar(20)  NULL,
    Avance        int          NULL,
    Partido       int          NULL,
    Equipo1_Lic1  int          NULL,
    Equipo1_Lic2  int          NULL,
    Equipo2_Lic1  int          NULL,
    Equipo2_Lic2  int          NULL,
    Set1_Equipo1  int          NULL,
    Set1_Equipo2  int          NULL,
    Set2_Equipo1  int          NULL,
    Set2_Equipo2  int          NULL,
    Set3_Equipo1  int          NULL,
    Set3_Equipo2  int          NULL,
    Obs_Equipo1   varchar(200) NULL,
    Obs_Equipo2   varchar(200) NULL,
    GanaPareja1   int          NULL
);
GO
