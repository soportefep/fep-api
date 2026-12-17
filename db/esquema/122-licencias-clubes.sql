-- =====================================================================================================================
-- Esquema de PRUEBAS para el alta y la renovación de clubes (AltaLicenciasRepository.Clubes): lo que escribían Clubes_Nuevo.asp
-- y Clubes_LIcenciaNueva.asp de la gestión. SUPUESTO: sin esquema documentado. El historial lleva la fecha como datetime y el
-- club como entero (el ASP lo escribe sin comillas), y la cuota la fecha como texto, para probar las dos formas. Cada columna
-- solo si falta.
-- =====================================================================================================================
IF COL_LENGTH('dbo.SFEP_Comunidades', 'CodigoClub') IS NULL
    ALTER TABLE dbo.SFEP_Comunidades ADD [CodigoClub] varchar(5) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'NumPistas') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [NumPistas] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'Pais') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [Pais] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'ModUsuario') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [ModUsuario] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'ProvinciaFiscal') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [ProvinciaFiscal] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'Contacto') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [Contacto] varchar(200) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'NombreFiscal') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [NombreFiscal] varchar(200) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'LocalidadFiscal') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [LocalidadFiscal] varchar(200) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'DireccionFiscal') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [DireccionFiscal] varchar(300) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'Fax') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [Fax] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'CIF') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [CIF] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'Ciffiscal') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [Ciffiscal] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'NumRegistro') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [NumRegistro] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'ModFecha') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [ModFecha] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'Isla') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [Isla] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'IBAN') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [IBAN] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'Banco') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [Banco] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'Oficina') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [Oficina] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'CPFiscal') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [CPFiscal] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'Cuenta') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [Cuenta] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'DC') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [DC] varchar(2) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'fp') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [fp] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'MailingFEP') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [MailingFEP] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'MailingProv') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD [MailingProv] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes_Licencia', 'Importe') IS NULL
    ALTER TABLE dbo.SFEP_Clubes_Licencia ADD [Importe] decimal(10, 2) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes_Licencia', 'Estado') IS NULL
    ALTER TABLE dbo.SFEP_Clubes_Licencia ADD [Estado] varchar(5) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes_Licencia', 'FP') IS NULL
    ALTER TABLE dbo.SFEP_Clubes_Licencia ADD [FP] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes_Licencia', 'IBAN') IS NULL
    ALTER TABLE dbo.SFEP_Clubes_Licencia ADD [IBAN] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes_Licencia', 'Banco') IS NULL
    ALTER TABLE dbo.SFEP_Clubes_Licencia ADD [Banco] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes_Licencia', 'Oficina') IS NULL
    ALTER TABLE dbo.SFEP_Clubes_Licencia ADD [Oficina] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes_Licencia', 'Cuenta') IS NULL
    ALTER TABLE dbo.SFEP_Clubes_Licencia ADD [Cuenta] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes_Licencia', 'DC') IS NULL
    ALTER TABLE dbo.SFEP_Clubes_Licencia ADD [DC] varchar(2) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes_Licencia', 'QuienMod') IS NULL
    ALTER TABLE dbo.SFEP_Clubes_Licencia ADD [QuienMod] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes_Licencia', 'FechaMod') IS NULL
    ALTER TABLE dbo.SFEP_Clubes_Licencia ADD [FechaMod] varchar(30) NULL;
GO
IF OBJECT_ID('dbo.SFEP_Clubes_HistorialCambios') IS NULL
CREATE TABLE dbo.SFEP_Clubes_HistorialCambios (
    Id            int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Clubes_HistorialCambios PRIMARY KEY,
    IdClub        int           NULL,
    Campo         varchar(50)   NULL,
    DatoAnterior  varchar(50)   NULL,
    DatoNuevo     varchar(50)   NULL,
    FechaMod      datetime      NULL,
    QuienMod      int           NULL
);
GO
