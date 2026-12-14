-- =====================================================================================================================
-- Esquema de PRUEBAS para el alta de inscripciones de parejas con pago (AltaInscripcionesRepository): lo que escribía
-- Camp_Parejas_intro.asp en SFEP_Inscripciones y lo que leía de torneos, desglose, fichas, clubes, ranking y sanciones,
-- y el contador de pedidos de la pasarela (SFEP_Federaciones.ContadorPasarela). SUPUESTO: tipos como los que escribe y
-- lee el ASP; las fechas de la inscripción como texto dd/mm/aaaa (el repositorio mira el tipo real y escribe según él).
-- Cada columna solo si falta, para no chocar con otro fichero de esquema que la añada.
-- =====================================================================================================================

IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug1_Nombre') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug1_Nombre] varchar(100) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug1_Apellido1') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug1_Apellido1] varchar(100) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug1_Apellido2') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug1_Apellido2] varchar(100) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug1_FechaNac') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug1_FechaNac] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug1_Telf') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug1_Telf] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug1_Email') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug1_Email] varchar(150) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug1_DNI') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug1_DNI] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug2_Nombre') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug2_Nombre] varchar(100) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug2_Apellido1') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug2_Apellido1] varchar(100) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug2_Apellido2') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug2_Apellido2] varchar(100) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug2_FechaNac') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug2_FechaNac] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug2_Telf') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug2_Telf] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug2_Email') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug2_Email] varchar(150) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug2_DNI') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug2_DNI] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'EstadoInscripcion') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [EstadoInscripcion] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'FechaInscripcion') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [FechaInscripcion] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Genero') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Genero] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'PtJug1') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [PtJug1] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'PtJug2') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [PtJug2] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'PtPareja') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [PtPareja] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Categoria') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Categoria] varchar(50) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Observaciones') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Observaciones] varchar(2000) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug1_Talla') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug1_Talla] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug2_Talla') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug2_Talla] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Coach') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Coach] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'IdTPV') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [IdTPV] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'PagoTPV') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [PagoTPV] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'reubicar') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [reubicar] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'AceptaFotosJug1') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [AceptaFotosJug1] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'AceptaFotosJug2') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [AceptaFotosJug2] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'AceptaLOPDJug1') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [AceptaLOPDJug1] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'AceptaLOPDJug2') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [AceptaLOPDJug2] varchar(10) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'AceptaCOVIDJug1') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [AceptaCOVIDJug1] varchar(50) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'AceptaCOVIDJug2') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [AceptaCOVIDJug2] varchar(50) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos', 'Año') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD [Año] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos', 'TipoTorneo') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD [TipoTorneo] varchar(50) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos', 'Circuito') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD [Circuito] varchar(50) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos', 'Liga') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD [Liga] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos', 'FechaInscripcion') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD [FechaInscripcion] datetime NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos', 'InscripcionSolo') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD [InscripcionSolo] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos', 'ObsInscripcion') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD [ObsInscripcion] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos', 'NumCaracteresObs') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD [NumCaracteresObs] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos', 'InfoInscripcion') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD [InfoInscripcion] varchar(max) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos', 'infFormulario') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD [infFormulario] varchar(max) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'Genero') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD [Genero] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'Tipo') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD [Tipo] varchar(50) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'Cuota') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD [Cuota] decimal(10,2) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'AnoMin') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD [AnoMin] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'AnoMax') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD [AnoMax] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'ResidenciaAutonomia') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD [ResidenciaAutonomia] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'ResidenciaProvincia') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD [ResidenciaProvincia] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'ClubAutonomia') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD [ClubAutonomia] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'ClubProvincia') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD [ClubProvincia] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'Comunitarios') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD [Comunitarios] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'Residentes') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD [Residentes] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'Extranjeros') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD [Extranjeros] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'RankingSorteo') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD [RankingSorteo] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Torneos_Desglose', 'Borrado') IS NULL
    ALTER TABLE dbo.SFEP_Torneos_Desglose ADD [Borrado] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'DNI') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [DNI] varchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Comunidad') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Comunidad] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Provincia') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Provincia] int NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Espanol') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Espanol] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Comunitario') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Comunitario] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Fichas', 'Residente') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD [Residente] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Federaciones', 'ContadorPasarela') IS NULL
    ALTER TABLE dbo.SFEP_Federaciones ADD [ContadorPasarela] int NULL;
GO

IF OBJECT_ID(N'dbo.SFEP_Sanciones') IS NULL
    CREATE TABLE dbo.SFEP_Sanciones (
        IdSancion           int     NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Sanciones PRIMARY KEY,
        IdFicha             int     NOT NULL,
        IdPrueba            int     NULL,
        InhabilitaNacional  char(1) NULL
    );
GO
