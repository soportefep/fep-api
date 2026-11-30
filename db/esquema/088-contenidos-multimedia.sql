-- =====================================================================================================================
-- Esquema de PRUEBAS de contenidos (lote 4): galerías multimedia y micrositios (Documentos_Multimedia*.asp y
-- Microsite.asp; docs/web-antigua/contenidos.md 3.4 y 3.9). Completa las galerías de 085.
-- =====================================================================================================================

-- Categoria ABSOLUTO/MENORES/VETERANOS; Dir '#' = interna, si no URL externa; Imagen = '<año de subida>/<fichero>'.
ALTER TABLE dbo.SFEP_Galeria_Multimedia ADD
    Categoria    varchar(20)  NULL,
    Imagen       varchar(300) NULL,
    NumArchivos  int          NULL,
    Visitas      int          NULL,
    Dir          varchar(500) NULL;
GO

CREATE TABLE dbo.SFEP_Microsites (
    IdMicrosite  int          NOT NULL CONSTRAINT PK_SFEP_Microsites PRIMARY KEY,
    Microsite    varchar(300) NULL,
    Visible      char(1)      NULL,
    Borrado      char(1)      NULL,
    FechaUlt     datetime     NULL
);
GO

-- Tipo: NORMAL (publicación), RNK u otros (formularios de inscripción en la web antigua).
CREATE TABLE dbo.SFEP_Microsites_Menus (
    IdMenu       int          NOT NULL CONSTRAINT PK_SFEP_Microsites_Menus PRIMARY KEY,
    IdMicrosite  int          NOT NULL,
    Menu         varchar(200) NULL,
    Orden        int          NULL,
    Tipo         varchar(30)  NULL,
    Visible      char(1)      NULL,
    Borrado      char(1)      NULL
);
GO

CREATE TABLE dbo.SFEP_Microsites_Posts (
    IdPost       int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Microsites_Posts PRIMARY KEY,
    IdMicrosite  int           NOT NULL,
    IdMenu       int           NOT NULL,
    Subtitulo    varchar(300)  NULL,
    Post         varchar(max)  NULL,
    Visible      char(1)       NULL,
    Borrado      char(1)       NULL
);
GO

-- Archivo = texto visible; Link = fichero en Paginas\Microsites\ o URL (al revés que en noticias).
CREATE TABLE dbo.SFEP_Microsites_Archivos (
    IdArchivo  int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Microsites_Archivos PRIMARY KEY,
    IdPost     int          NOT NULL,
    Archivo    varchar(300) NULL,
    Link       varchar(500) NULL,
    Icono      varchar(10)  NULL
);
GO
