-- =====================================================================================================================
-- Esquema de PRUEBAS para el máximo de jugadores por equipo (TorneoCompeticionRepository.EquiposAsync).
-- Camp_Equipos_Equipo.asp pinta NumJugMax filas de jugador y avisa del mínimo NumJugMin (SFEP_Torneos_Desglose).
-- SUPUESTO: int, como NumJugMin/NumJugMax de SFEP_Torneos_Ligas (070-ligas.sql); la consulta los lee con Entero().
-- =====================================================================================================================

ALTER TABLE dbo.SFEP_Torneos_Desglose ADD NumJugMin int NULL, NumJugMax int NULL;
GO

-- Categoría (1–6) de cada equipo en las copas por categorías (Camp_Equipos_Copa_Intro*.asp la guarda en el INSERT de
-- SFEP_Inscripciones_Equipos). La lee EquiposAsync. SUPUESTO: int; la consulta la lee con Entero(), así que vale también
-- si en la BD real es texto. Solo si falta, para no chocar con otro fichero de esquema que la añada.
IF COL_LENGTH('dbo.SFEP_Inscripciones_Equipos', 'PuntosInicio') IS NULL
    ALTER TABLE dbo.SFEP_Inscripciones_Equipos ADD PuntosInicio int NULL;
GO
