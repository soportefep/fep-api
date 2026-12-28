-- =====================================================================================================================
-- Esquema de PRUEBAS para inscribir una pareja de silla (AltaInscripcionesRepository): la clasificación funcional de cada
-- jugador, que guardaba Camp_Silla_intro.asp. En la base real ya existen.
-- =====================================================================================================================

IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Jug1_Clasf_Func') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Jug1_Clasf_Func] int NULL, [Jug2_Clasf_Func] int NULL;
GO
