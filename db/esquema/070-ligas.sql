-- =====================================================================================================================
-- Esquema de PRUEBAS de las ligas por equipos (lectura). Reconstrucción con SOLO las columnas que usan Ligas_Listado,
-- Ligas_Info, Ligas_Categorias, Ligas_Clasificacion, Ligas_DetalleEquipo, Ligas_Documentos y Equipos_Listado
-- (docs/api-antigua/ligas.md). Tipos SUPUESTOS.
-- =====================================================================================================================

-- Grupos de la liga: tipo (cuadro o liga), número de fase y límites de jugadores.
ALTER TABLE dbo.SFEP_Torneos_Ligas ADD TipoCuadro char(1) NULL, Fase int NULL, NumJugMin int NULL, NumJugMax int NULL;
GO

ALTER TABLE dbo.SFEP_Torneos_Liguilla ADD NumPareja int NULL, EE int NULL, Sanciones int NULL;
GO

ALTER TABLE dbo.SFEP_Torneos_Adjuntos ADD Icono varchar(100) NULL;
GO

-- Nombre de cada fase de una liga (Orden = número de fase del grupo).
CREATE TABLE dbo.SFEP_Torneos_Ligas_Fases (
    Id        int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Ligas_Fases PRIMARY KEY,
    IdPrueba  int          NOT NULL,
    Orden     int          NOT NULL,
    Fase      varchar(100) NULL
);
GO

-- Equipos inscritos. SUPUESTO: Grupo = IdCat; Equipo = IdClub (texto); Aleatorio = clave del equipo (la API nunca la
-- devuelve: no se reproduce Ligas_DatosEquipo). Teléfono y email del capitán: datos personales.
CREATE TABLE dbo.SFEP_Inscripciones_Equipos (
    IdEquipo       int           NOT NULL CONSTRAINT PK_SFEP_Inscripciones_Equipos PRIMARY KEY,
    IdPrueba       int           NOT NULL,
    Grupo          int           NULL,
    Equipo         varchar(20)   NULL,
    NombreEquipo   varchar(200)  NULL,
    Aceptado       char(1)       NULL,
    Borrado        char(1)       NULL,
    Genero         char(1)       NULL,
    FechaInsc      datetime      NULL,
    Capitan        varchar(200)  NULL,
    Telefono       varchar(30)   NULL,
    Email          varchar(200)  NULL,
    Aleatorio      varchar(50)   NULL,
    Observaciones  nvarchar(max) NULL,
    Puntos         decimal(10, 2) NULL
);
GO

CREATE TABLE dbo.SFEP_Inscripciones_Equipos_Jugadores (
    Id           int            NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Inscripciones_Equipos_Jugadores PRIMARY KEY,
    IdEquipo     int            NOT NULL,
    NumLicencia  int            NULL,
    Nombre       varchar(100)   NULL,
    Apellido1    varchar(100)   NULL,
    Apellido2    varchar(100)   NULL,
    Categoria    varchar(50)    NULL,
    Puntos       decimal(10, 2) NULL,
    DNI          varchar(20)    NULL,
    Telefono     varchar(30)    NULL,
    Email        varchar(200)   NULL,
    FechaNac     varchar(10)    NULL,
    Borrado      char(1)        NULL
);
GO
