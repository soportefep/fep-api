-- =====================================================================================================================
-- Esquema de PRUEBAS para la solicitud de certificados con pago (CertificadosLicenciaRepository): lo que escribía
-- Certificado_Intro.asp en SFEP_Certificados y lo que leía de fichas, licencias y clubes. SUPUESTO: sin esquema
-- documentado; aquí FechaSolicitud es datetime y FechaRanking/FechaPago texto, para probar las dos formas (el repositorio
-- mira el tipo real en sys.columns y escribe según él). Cada columna solo si falta.
-- =====================================================================================================================

IF COL_LENGTH('dbo.SFEP_Fichas', 'NombreCompleto') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD NombreCompleto varchar(200) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'LicenciaSilla') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD LicenciaSilla int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'LicenciaTecnico') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD LicenciaTecnico int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Federaciones', 'ContadorPasarela') IS NULL
    ALTER TABLE dbo.SFEP_Federaciones ADD ContadorPasarela int NULL;
GO

IF OBJECT_ID('dbo.SFEP_Certificados') IS NULL
CREATE TABLE dbo.SFEP_Certificados (
    Id               int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Certificados PRIMARY KEY,
    FechaSolicitud   datetime      NULL,
    TipoCertificado  varchar(50)   NULL,
    Anos             varchar(100)  NULL,
    FechaRanking     varchar(10)   NULL,
    Detalles         varchar(max)  NULL,
    TipoSolicitante  varchar(20)   NULL,
    NumLicencia      int           NULL,
    Jugador          varchar(200)  NULL,
    DNI              varchar(20)   NULL,
    Tutor            varchar(200)  NULL,
    Movil            varchar(20)   NULL,
    Email            varchar(150)  NULL,
    IdTPV            int           NULL,
    Importe          int           NULL,
    ResultadoTPV     varchar(10)   NULL,
    FechaPago        varchar(20)   NULL,
    idclub           varchar(7)    NULL,
    club             varchar(200)  NULL,
    Fed              int           NULL
);
GO
