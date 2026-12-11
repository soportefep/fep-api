-- =====================================================================================================================
-- Esquema de PRUEBAS de la ficha de un torneo (Datos_Torneo). Reconstrucción con SOLO las columnas que usa
-- (docs/api-antigua/competicion.md). Tipos SUPUESTOS.
-- =====================================================================================================================

ALTER TABLE dbo.SFEP_Torneos ADD
    FechaPreInscripcion     datetime      NULL,
    InfoAdicional           nvarchar(max) NULL,
    InfoInscripcion         nvarchar(max) NULL,
    TextoInfoObservaciones  nvarchar(max) NULL,
    TextoInfoImagen         nvarchar(max) NULL,
    TextoInfoSeguridad      nvarchar(max) NULL,
    FotoCartel              varchar(200)  NULL,
    PagoTPV                 char(1)       NULL,
    Wildcard                char(1)       NULL,
    NumCoach                int           NULL,
    Notificaciones          nvarchar(max) NULL;
GO

-- Requisitos de cada categoría del desglose y los flags «Ver…» que deciden qué cuadros se muestran.
ALTER TABLE dbo.SFEP_Torneos_Desglose ADD
    Cuota                  decimal(8, 2) NULL,
    Renovado               char(1)       NULL,
    RestriccionRankingIni  int           NULL,
    RestriccionRankingFin  int           NULL,
    SunpadMin              decimal(6, 2) NULL,
    SunpadMax              decimal(6, 2) NULL,
    ResidenciaAutonomia    int           NULL,
    ClubAutonomia          int           NULL,
    ResidenciaProvincia    int           NULL,
    ClubProvincia          int           NULL,
    Comunitarios           char(1)       NULL,
    Extranjeros            char(1)       NULL,
    Residentes             char(1)       NULL,
    VerPrimera char(1) NULL, VerSegunda char(1) NULL, VerTercera char(1) NULL, VerCuarta char(1) NULL, VerQuinta char(1) NULL,
    VerSexta char(1) NULL, VerSeptima char(1) NULL, VerOctava char(1) NULL, VerNovena char(1) NULL, VerDecima char(1) NULL,
    VerPrimeraC char(1) NULL, VerSegundaC char(1) NULL, VerTerceraC char(1) NULL, VerCuartaC char(1) NULL, VerQuintaC char(1) NULL,
    VerSextaC char(1) NULL, VerSeptimaC char(1) NULL, VerOctavaC char(1) NULL, VerNovenaC char(1) NULL, VerDecimaC char(1) NULL,
    VerPrevia char(1) NULL, VerPreviaC char(1) NULL, VerPrePrevia char(1) NULL, VerPrePreviaC char(1) NULL,
    VerPrevia2 char(1) NULL, VerPrevia3 char(1) NULL, VerPrevia4 char(1) NULL, VerPrevia5 char(1) NULL,
    VerPrevia2C char(1) NULL, VerPrevia3C char(1) NULL, VerPrevia4C char(1) NULL, VerPrevia5C char(1) NULL,
    VerLiguilla char(1) NULL, VerLiguilla2 char(1) NULL, VerLiguilla3 char(1) NULL, VerLiguilla4 char(1) NULL, VerLiguilla5 char(1) NULL,
    VerGrupoA char(1) NULL, VerGrupoB char(1) NULL, VerGrupoC char(1) NULL, VerGrupoD char(1) NULL, VerGrupoE char(1) NULL,
    VerGrupoF char(1) NULL, VerGrupoG char(1) NULL, VerGrupoH char(1) NULL, VerGrupoI char(1) NULL, VerGrupoJ char(1) NULL;
GO

-- Categorías de liga: los mismos requisitos y el nivel de cuadro al que corresponden.
ALTER TABLE dbo.SFEP_Torneos_Ligas ADD
    Categoria              varchar(100)  NULL,
    Cuota                  decimal(8, 2) NULL,
    Renovado               char(1)       NULL,
    RestriccionRankingIni  int           NULL,
    RestriccionRankingFin  int           NULL,
    SunpadMin              decimal(6, 2) NULL,
    SunpadMax              decimal(6, 2) NULL,
    ResidenciaAutonomia    int           NULL,
    ClubAutonomia          int           NULL,
    ResidenciaProvincia    int           NULL,
    ClubProvincia          int           NULL,
    Comunitarios           char(1)       NULL,
    Extranjeros            char(1)       NULL,
    Residentes             char(1)       NULL,
    NivelAsociado          int           NULL;
GO

ALTER TABLE dbo.SFEP_Inscripciones ADD Categoria varchar(50) NULL, Genero char(1) NULL, CatLiga int NULL;
GO

ALTER TABLE dbo.SFEP_Torneos_Cuadros ADD Pareja int NULL, Avance int NULL, Posicion int NULL;
GO

ALTER TABLE dbo.SFEP_Torneos_Jugadores ADD Genero char(1) NULL, Categoria varchar(50) NULL, NumPareja int NULL;
GO

-- Árbitros: su ficha tiene licencia de árbitro y móvil (dato personal: solo lo lee la fachada Legacy).
ALTER TABLE dbo.SFEP_Fichas ADD LicenciaArbitro int NULL, Movil varchar(20) NULL;
GO

-- Orden de las categorías (SUPUESTO: Categoria es el número de orden).
CREATE TABLE dbo.SFEP_Categorias (
    TextoCategoria  varchar(50) NOT NULL CONSTRAINT PK_SFEP_Categorias PRIMARY KEY,
    Categoria       int         NOT NULL
);
GO

CREATE TABLE dbo.SFEP_Torneos_JuecesTipos (
    Tipo  varchar(50) NOT NULL CONSTRAINT PK_SFEP_Torneos_JuecesTipos PRIMARY KEY
);
GO

-- La clave es IdJuez (así la ordena la gestión: ORDER BY SFEP_Torneos_Jueces.Idjuez); la tabla real NO tiene «Id».
CREATE TABLE dbo.SFEP_Torneos_Jueces (
    IdJuez      int         NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Jueces PRIMARY KEY,
    IdPrueba    int         NOT NULL,
    Tipo        varchar(50) NULL,
    IdLicencia  int         NULL,
    Borrado     char(1)     NULL
);
GO

-- Documentos de un torneo. OJO: IdTorneo guarda el IdPrueba (así lo consulta el ASP). La clave es IdArchivo (la
-- tabla real NO tiene «Id»; Camp_Parejas.asp ordena por SFEP_Torneos_Adjuntos.IdArchivo).
CREATE TABLE dbo.SFEP_Torneos_Adjuntos (
    IdArchivo int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Adjuntos PRIMARY KEY,
    IdTorneo  int          NOT NULL,
    Archivo   varchar(200) NULL,
    Link      varchar(200) NULL
);
GO
