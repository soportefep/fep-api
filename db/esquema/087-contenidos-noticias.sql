-- =====================================================================================================================
-- Esquema de PRUEBAS de contenidos (lote 3): noticias (News.asp, Noticia.asp, MyP_Noticias.asp;
-- docs/web-antigua/contenidos.md 3.1). Completa SFEP_Noticias (085) con las columnas del listado y del detalle.
-- =====================================================================================================================

ALTER TABLE dbo.SFEP_Noticias ADD
    FechaMod     datetime      NULL,
    Noticia      varchar(max)  NULL,     -- cuerpo HTML
    Foto1        varchar(200)  NULL,
    Plantilla    int           NULL,     -- 1 = imagen Foto1 sobre el cuerpo
    TipoNoticia  int           NULL,     -- 1 = enlace externo
    Visitas      int           NULL,
    Etiquetas    varchar(500)  NULL,     -- temáticas separadas por comas
    Adaptado     char(1)       NULL,
    MujerYPadel  char(1)       NULL;
GO

-- Adjuntos: Archivo = fichero en refs\Noticias\ o URL; Link = texto visible.
CREATE TABLE dbo.SFEP_Noticias_Archivos (
    IdArchivo  int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Noticias_Archivos PRIMARY KEY,
    IdNoticia  int          NOT NULL,
    Icono      varchar(10)  NULL,
    Archivo    varchar(500) NULL,
    Link       varchar(300) NULL,
    Site       char(3)      NULL
);
GO

-- Como en la BD real: sin columna «id» (comprobado en solo lectura, 18/12/2026).
CREATE TABLE dbo.SFEP_Noticias_Hastag (
    Hastag     nvarchar(50) NOT NULL,
    IdNoticia  int          NOT NULL,
    Site       char(3)      NULL
);
GO

CREATE TABLE dbo.SFEP_Noticias_Etiquetas (
    Etiqueta  varchar(100) NULL
);
GO
