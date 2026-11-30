-- =====================================================================================================================
-- Esquema de PRUEBAS de contenidos (lote 1: documentos de federaciones de la API antigua y portada de la web). Solo las
-- columnas que usan Documentos.asp, index.asp y sus includes (docs/web-antigua/contenidos.md). Tipos SUPUESTOS.
-- =====================================================================================================================

-- Documentos que sube cada federación territorial (API antigua: Documentos). QuienMod = id del usuario de gestión.
CREATE TABLE dbo.SFEP_Federaciones_Archivos (
    IdArchivo    int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Federaciones_Archivos PRIMARY KEY,
    Federacion   int          NOT NULL,
    Archivo      varchar(300) NULL,
    Descripcion  varchar(255) NULL,
    Calendario   char(1)      NULL,
    QuienMod     int          NULL,
    FechaMod     datetime     NULL
);
GO

-- Noticias (tres webs en la misma tabla: Site FEP, CAN, GAL). Titulo y DescriCorta guardan las comillas como «``».
CREATE TABLE dbo.SFEP_Noticias (
    IdNoticia    int           NOT NULL CONSTRAINT PK_SFEP_Noticias PRIMARY KEY,
    Fecha        datetime      NULL,
    Titulo       varchar(500)  NULL,
    DescriCorta  varchar(2000) NULL,
    Foto         varchar(200)  NULL,
    Link         varchar(500)  NULL,
    Ventana      varchar(20)   NULL,
    Destacada    char(1)       NULL,
    Orden        int           NULL,
    Visible      char(1)       NULL,
    Borrado      char(1)       NULL,
    Site         varchar(10)   NULL
);
GO

-- Banners: Tipo Interes (pie), Destacado (barra lateral) o Evento (portada); Portal FEP u otras webs.
CREATE TABLE dbo.SFEP_Banners (
    IdBanner  int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Banners PRIMARY KEY,
    Banner    varchar(300)  NULL,
    Texto     varchar(4000) NULL,
    Imagen    varchar(300)  NULL,
    Link      varchar(500)  NULL,
    Ventana   varchar(20)   NULL,
    Orden     int           NULL,
    Tipo      char(20)      NULL,
    Visible   char(1)       NULL,
    Borrado   char(1)       NULL,
    Portal    varchar(10)   NULL
);
GO

CREATE TABLE dbo.SFEP_Avisos (
    IdAviso  int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Avisos PRIMARY KEY,
    Fecha    datetime      NULL,
    Aviso    varchar(4000) NULL,
    Link     varchar(500)  NULL,
    Ventana  varchar(20)   NULL,
    Visible  char(1)       NULL,
    Borrado  char(1)       NULL,
    Portal   varchar(10)   NULL
);
GO

-- Patrocinadores (P) y colaboradores (C); Link se guarda sin esquema. Federacion 0 = FEP.
CREATE TABLE dbo.SFEP_Patrocinadores (
    IdPatrocinador  int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Patrocinadores PRIMARY KEY,
    Patrocinador    varchar(200) NULL,
    Logo            varchar(300) NULL,
    Link            varchar(500) NULL,
    Orden           int          NULL,
    Ver             char(1)      NULL,
    Borrado         char(1)      NULL,
    Federacion      int          NULL,
    Tipo            char(1)      NULL
);
GO

-- Galerías multimedia (Tipo FOT/VID; Fed 0 = FEP) y sus fotos o vídeos.
CREATE TABLE dbo.SFEP_Galeria_Multimedia (
    IdGaleria    int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Galeria_Multimedia PRIMARY KEY,
    Evento       varchar(300) NULL,
    FechaEvento  datetime     NULL,
    Visible      char(1)      NULL,
    Tipo         char(3)      NULL,
    Fed          int          NULL
);
GO

CREATE TABLE dbo.SFEP_Galeria_Multimedia_Archivos (
    IdArchivo  int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Galeria_Multimedia_Archivos PRIMARY KEY,
    IdGaleria  int          NOT NULL,
    Orden      int          NULL,
    Archivo    varchar(300) NULL,
    Subtitulo  varchar(300) NULL,
    Visible    char(1)      NULL,
    FechaMod   datetime     NULL
);
GO

-- Menú de la web (nivel 1 y opciones de nivel 2 con Origen = IdOpcion del padre) y redes sociales.
CREATE TABLE dbo.SFEP_Web_Menu (
    IdOpcion  int          NOT NULL CONSTRAINT PK_SFEP_Web_Menu PRIMARY KEY,
    Site      varchar(10)  NULL,
    Opcion    varchar(200) NULL,
    Orden     int          NULL,
    Link      varchar(500) NULL,
    Ventana   varchar(20)  NULL,
    Icono     varchar(100) NULL,
    Nivel     int          NULL,
    Origen    int          NULL
);
GO

CREATE TABLE dbo.SFEP_Web_RS (
    IdRed   int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Web_RS PRIMARY KEY,
    Red     varchar(100) NULL,
    URLRED  varchar(500) NULL,
    Icono   varchar(100) NULL,
    Orden   int          NULL
);
GO
