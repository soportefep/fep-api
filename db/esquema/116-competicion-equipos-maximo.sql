-- =====================================================================================================================
-- Esquema de PRUEBAS para el máximo de jugadores por equipo (TorneoCompeticionRepository.EquiposAsync).
-- Camp_Equipos_Equipo.asp pinta NumJugMax filas de jugador y avisa del mínimo NumJugMin (SFEP_Torneos_Desglose).
-- SUPUESTO: int, como NumJugMin/NumJugMax de SFEP_Torneos_Ligas (070-ligas.sql); la consulta los lee con Entero().
-- =====================================================================================================================

ALTER TABLE dbo.SFEP_Torneos_Desglose ADD NumJugMin int NULL, NumJugMax int NULL;
GO
