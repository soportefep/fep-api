-- =====================================================================================================================
-- Esquema de PRUEBAS de los inscritos de un torneo (Inscritos, Listado_Insc, Listado_Eliminados, Coach_Autorizados).
-- Reconstrucción con SOLO las columnas que usan (docs/api-antigua/competicion-cuadros.md). Tipos SUPUESTOS: los puntos y
-- el Sunpad pueden ser texto en la BD real (el repositorio los lee con TRY_CONVERT o como texto).
-- =====================================================================================================================

-- Datos de la inscripción y de cada jugador (personales: solo los lee la fachada Legacy).
ALTER TABLE dbo.SFEP_Inscripciones ADD
    FechaInscripcion  datetime      NULL,
    ModFecha          datetime      NULL,
    Wilcard_CS        char(1)       NULL,
    PtPareja          decimal(10, 2) NULL,
    PtJug1            decimal(10, 2) NULL,
    PtJug2            decimal(10, 2) NULL,
    Jug1_Nombre varchar(100) NULL, Jug1_Apellido1 varchar(100) NULL, Jug1_DNI varchar(20) NULL, Jug1_Telf varchar(20) NULL,
    Jug1_Email varchar(200) NULL, Jug1_FechaNac varchar(10) NULL,
    Jug2_Nombre varchar(100) NULL, Jug2_Apellido1 varchar(100) NULL, Jug2_DNI varchar(20) NULL, Jug2_Telf varchar(20) NULL,
    Jug2_Email varchar(200) NULL, Jug2_FechaNac varchar(10) NULL,
    idSunpadJug1  varchar(20) NULL,
    SunpadJug1    varchar(20) NULL,
    idSunpadJug2  varchar(20) NULL,
    SunpadJug2    varchar(20) NULL,
    IDTPV         varchar(50) NULL,
    PagoTPV       varchar(10) NULL,
    Coach         int         NULL,
    AceptaLOPDCoach  varchar(10) NULL,
    AceptaCOVIDCoach varchar(50) NULL;
GO

-- Ficha de cada licencia (Coach_Autorizados une licencia y ficha por IdFicha).
ALTER TABLE dbo.SFEP_Licencia ADD IdFicha int NULL;
GO

-- Tamaños de los cuadros (Listado_Insc de la federación 1004). Cat2 ya existe (045).
ALTER TABLE dbo.SFEP_Torneos_Desglose ADD
    Cat1 int NULL, Cat1Byes int NULL, Cat1Letras int NULL,
    Cat2Byes int NULL, Cat3 int NULL, Cat3Byes int NULL, Cat4 int NULL, Cat4Byes int NULL, Cat5 int NULL, Cat5Byes int NULL,
    Cat6 int NULL, Cat6Byes int NULL, Cat7 int NULL, Cat7Byes int NULL, Cat8 int NULL, Cat8Byes int NULL,
    Cat9 int NULL, Cat9Byes int NULL, Cat10 int NULL, Cat10Byes int NULL,
    CatPrevia int NULL, CatPreviaByes int NULL, CatPreviaLetras int NULL, CatPrePrevia int NULL, CatPrePreviaByes int NULL;
GO

-- Orden del sorteo de previas. SUPUESTO: IdTorneo guarda el IdPrueba (así lo consulta el ASP).
CREATE TABLE dbo.SFEP_Torneos_SorteoPrevias (
    Id         int         NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_SorteoPrevias PRIMARY KEY,
    IdTorneo   int         NOT NULL,
    Posicion   int         NULL,
    IdInsc     int         NOT NULL,
    Genero     char(1)     NULL,
    Categoria  varchar(50) NULL,
    Wildcard   char(1)     NULL,
    Aleatorio  varchar(20) NULL
);
GO
