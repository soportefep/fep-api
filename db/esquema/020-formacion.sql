-- =====================================================================================================================
-- Esquema de PRUEBAS del módulo Formación (GET /api/v1/formacion/convocatorias).
-- Reconstrucción con solo las columnas que usa la API (repositorio de web-fep-002 y docs/bd/catalogo-tablas.csv).
-- SUPUESTO: FechaIni, FechaFin y FechaInscripcion datetime; Federacion entero; AbiertaInscripcion y Borrado 'S'/'N'.
-- =====================================================================================================================

CREATE TABLE dbo.SFEP_Formacion_Calendario (
    IdCalendario        int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Formacion_Calendario PRIMARY KEY,
    Titulo              varchar(300) NULL,
    Categoria           varchar(50)  NULL,
    FechaIni            datetime     NULL,
    FechaFin            datetime     NULL,
    Lugar               varchar(200) NULL,
    Localidad           varchar(150) NULL,
    FechaInscripcion    datetime     NULL,
    AbiertaInscripcion  char(1)      NULL,
    Borrado             char(1)      NULL,
    Federacion          int          NULL
);
GO
