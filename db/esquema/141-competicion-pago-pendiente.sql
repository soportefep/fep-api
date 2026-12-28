-- =====================================================================================================================
-- Esquema de PRUEBAS para el pago de las parejas pendientes de los torneos «especiales» de menores
-- (AltaInscripcionesRepository.PendientesAsync): lo que lee Torneo_Inscritos.asp de la web del circuito y no estaba en
-- los anteriores. SUPUESTO: tipos como los que compara el ASP. Cada columna solo si falta.
-- =====================================================================================================================

IF COL_LENGTH('dbo.SFEP_Torneos', 'Especial') IS NULL
    ALTER TABLE dbo.SFEP_Torneos ADD [Especial] char(1) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Inscripciones', 'Newsletters') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones ADD [Newsletters] char(1) NULL;
GO
