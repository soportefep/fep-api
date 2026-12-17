-- =====================================================================================================================
-- Esquema de PRUEBAS para «Consultar tu licencia» (ConsultaLicenciaRepository): lo que leían Licencias_TuLicenciaOk.asp y
-- guardaba Licencias_TuLicenciaAct.asp. SUPUESTO: sin esquema documentado; las fechas, como texto. Cada columna solo si falta.
-- =====================================================================================================================

IF COL_LENGTH('dbo.SFEP_Fichas', 'LicenciaTecnico') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [LicenciaTecnico] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'LicenciaArbitro') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [LicenciaArbitro] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'LicenciaSilla') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [LicenciaSilla] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'DNI') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [DNI] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Domicilio') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Domicilio] varchar(200) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'CP') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [CP] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Localidad') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Localidad] varchar(100) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Provincia') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Provincia] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Comunidad') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Comunidad] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Telefono') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Telefono] varchar(20) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Movil') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Movil] varchar(20) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Email') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Email] varchar(150) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'EnvioEmail') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [EnvioEmail] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Foto') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Foto] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'FP') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [FP] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'IBAN') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [IBAN] varchar(4) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Banco') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Banco] varchar(4) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Oficina') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Oficina] varchar(4) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'DC') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [DC] varchar(2) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Cuenta') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Cuenta] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'ModFecha') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [ModFecha] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'ClaveMod') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [ClaveMod] varchar(50) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Licencia', 'IdFicha') IS NULL
    ALTER TABLE dbo.SFEP_Licencia ADD [IdFicha] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Licencia', 'Federacion') IS NULL
    ALTER TABLE dbo.SFEP_Licencia ADD [Federacion] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Licencia', 'Categoria') IS NULL
    ALTER TABLE dbo.SFEP_Licencia ADD [Categoria] varchar(50) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Licencia', 'TorneoNac') IS NULL
    ALTER TABLE dbo.SFEP_Licencia ADD [TorneoNac] varchar(20) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Licencia', 'TipoTecnico') IS NULL
    ALTER TABLE dbo.SFEP_Licencia ADD [TipoTecnico] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Licencia', 'Prelicencia') IS NULL
    ALTER TABLE dbo.SFEP_Licencia ADD [Prelicencia] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Federaciones', 'Abreviatura') IS NULL
    ALTER TABLE dbo.SFEP_Federaciones ADD [Abreviatura] varchar(50) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'Baja') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [Baja] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'Renovado') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [Renovado] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'Independiente') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [Independiente] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'Localidad') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [Localidad] varchar(100) NULL;
GO
IF OBJECT_ID('dbo.SFEP_Sanciones') IS NULL
CREATE TABLE dbo.SFEP_Sanciones (IdFicha int NULL);
GO
IF COL_LENGTH('dbo.SFEP_Sanciones', 'IdFicha') IS NULL
    ALTER TABLE dbo.SFEP_Sanciones ADD [IdFicha] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Sanciones', 'IdSancion') IS NULL
    ALTER TABLE dbo.SFEP_Sanciones ADD [IdSancion] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Sanciones', 'IdPrueba') IS NULL
    ALTER TABLE dbo.SFEP_Sanciones ADD [IdPrueba] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Sanciones', 'FechaSancion') IS NULL
    ALTER TABLE dbo.SFEP_Sanciones ADD [FechaSancion] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Sanciones', 'InhabilitaNacional') IS NULL
    ALTER TABLE dbo.SFEP_Sanciones ADD [InhabilitaNacional] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Sanciones', 'InhabilitaProvincial') IS NULL
    ALTER TABLE dbo.SFEP_Sanciones ADD [InhabilitaProvincial] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos', 'IdTorneo') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD [IdTorneo] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos', 'FechaInicio') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD [FechaInicio] datetime NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos', 'FechaInscripcion') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD [FechaInscripcion] datetime NULL;
GO
IF OBJECT_ID('dbo.SFEP_TiposSanciones') IS NULL
CREATE TABLE dbo.SFEP_TiposSanciones (IdSancion int NOT NULL, Sancion varchar(200) NULL);
GO
IF OBJECT_ID('dbo.SFEP_FormasPago') IS NULL
CREATE TABLE dbo.SFEP_FormasPago (FP char(1) NOT NULL, FormaPago varchar(50) NULL);
GO
IF OBJECT_ID('dbo.SFEP_HistorialCambios') IS NULL
CREATE TABLE dbo.SFEP_HistorialCambios (
    Id            int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_HistorialCambios PRIMARY KEY,
    IdFicha       int           NULL,
    Campo         varchar(50)   NULL,
    DatoAnterior  varchar(20)   NULL,
    DatoNuevo     varchar(20)   NULL,
    modFecha      varchar(30)   NULL,
    ModQuien      int           NULL
);
GO
