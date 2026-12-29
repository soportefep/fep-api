-- =====================================================================================================================
-- Esquema de PRUEBAS para la inhabilitación nacional que impide inscribirse (SqlTolerante.InhabilitacionNacionalVigente): su
-- fecha de fin, que escribe gestion/Sanciones_Nueva.asp. El nombre de la columna está así en la base real. SUPUESTO: tipo
-- texto, como FechaSancion. En la base real ya existe.
-- =====================================================================================================================

IF COL_LENGTH('dbo.SFEP_Sanciones', 'FechaInhabiltaNacional') IS NULL
    ALTER TABLE dbo.SFEP_Sanciones ADD [FechaInhabiltaNacional] varchar(30) NULL;
GO

-- La consulta de jugadores de equipos (ModificacionEquiposRepository.JugadoresAsync), que mira la misma inhabilitación, lee
-- además el acrónimo del país y el último año y la abreviatura de la categoría de menores.
IF COL_LENGTH('dbo.SFEP_Paises', 'Acronimo') IS NULL
    ALTER TABLE dbo.SFEP_Paises ADD [Acronimo] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_CategoriasMenores', 'AnoFinal') IS NULL
    ALTER TABLE dbo.SFEP_CategoriasMenores ADD [AnoFinal] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_CategoriasMenores', 'Abreviatura') IS NULL
    ALTER TABLE dbo.SFEP_CategoriasMenores ADD [Abreviatura] varchar(20) NULL;
GO
