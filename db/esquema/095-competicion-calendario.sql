-- =====================================================================================================================
-- Esquema de PRUEBAS del calendario de la web (Calendario.asp; docs/web-antigua/competicion.md, lote 1). Completa
-- SFEP_Calendario y SFEP_Calendario_Categorias de 040.
-- =====================================================================================================================

-- IdPrueba: torneo con página (0 o NULL = sin torneo); Link «#» = sin enlace. Licitable: se puede pedir organizarlo.
ALTER TABLE dbo.SFEP_Calendario ADD
    IdPrueba   int          NULL,
    Link       varchar(300) NULL,
    Licitable  char(1)      NULL;
GO

-- Categoria es la clave corta (ABSOLUTO…); TextoCategoria, lo que pinta la web.
ALTER TABLE dbo.SFEP_Calendario_Categorias ADD TextoCategoria varchar(200) NULL;
GO

-- Una sola fila con los ficheros que sube la gestión (Configuracion_Calendario_Subir.asp): Archivo (calendario, con su
-- Fecha de subida), ArchivosLicitacion y CalendarioLicitacion; HabitaSolicitud 'S' = plazo de organización abierto.
CREATE TABLE dbo.SFEP_Calendario_Archivo (
    Archivo               varchar(300) NULL,
    Fecha                 datetime     NULL,
    ArchivosLicitacion    varchar(300) NULL,
    CalendarioLicitacion  varchar(300) NULL,
    HabitaSolicitud       char(1)      NULL
);
GO
