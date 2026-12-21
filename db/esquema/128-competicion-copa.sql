-- Copa (datoobsCELA.asp): las licencias de opción C y S no valen para jugar. SUPUESTO: OpcionLicencia texto corto, como Tipo.
IF COL_LENGTH('dbo.SFEP_Licencia', 'OpcionLicencia') IS NULL
    ALTER TABLE dbo.SFEP_Licencia ADD OpcionLicencia varchar(5) NULL;
GO
