-- =====================================================================================================================
-- Datos INVENTADOS del buscador de licencias. Usa las fichas de 010 y 030: «Ejemplo» (900001, 900002 y 900005, de la
-- federación 13), Marta Ñúñez (900003, árbitro 700003) y Luis (900002, que también es técnico).
-- =====================================================================================================================

UPDATE dbo.SFEP_Fichas SET LicenciaTecnico = 900002 WHERE LicenciaJugador = 900002;
GO
