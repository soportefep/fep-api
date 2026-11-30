-- =====================================================================================================================
-- Esquema de PRUEBAS de contenidos (lote 2): documentos por categoría y circulares (Documentos_*.asp y
-- Documentos_Circulares.asp, docs/web-antigua/contenidos.md 3.2 y 3.3). Tipos SUPUESTOS (Revision, texto).
-- =====================================================================================================================

CREATE TABLE dbo.SFEP_Web_Apartados_Archivos (
    Id            int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Web_Apartados_Archivos PRIMARY KEY,
    Pagina        varchar(50)   NULL,
    TextoArchivo  varchar(1000) NULL,
    Archivo       varchar(300)  NULL,
    Icono         varchar(20)   NULL,
    Revision      varchar(100)  NULL,
    Linka         varchar(500)  NULL,
    Site          varchar(10)   NULL
);
GO

CREATE TABLE dbo.SFEP_Circulares (
    IDCircular  int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Circulares PRIMARY KEY,
    Mes         int           NULL,
    Ano         int           NULL,
    Fecha       datetime      NULL,
    Nombre      varchar(200)  NULL,
    Contenido   varchar(2000) NULL,
    Linka       varchar(300)  NULL,
    Visible     char(1)       NULL,
    Borrado     char(1)       NULL
);
GO
