-- =====================================================================================================================
-- Esquema de PRUEBAS para los pagos de los torneos por equipos (PagosEquiposRepository): el pedido de la pasarela
-- (Camp_Liga_TPV.asp) y el justificante de la transferencia (Copa_AbonoFed_Subir.asp) de cada equipo.
-- SUPUESTO: FechaPago es texto, como FechaMod; el repositorio mira su tipo y escribe texto o fecha según sea.
-- =====================================================================================================================
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'IdTPV') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD IdTPV int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'Importe') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD Importe decimal(10, 2) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'ResultadoTPV') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD ResultadoTPV varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'ArchivoTransferencia') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD ArchivoTransferencia varchar(300) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'FechaPago') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD FechaPago varchar(30) NULL;
GO
