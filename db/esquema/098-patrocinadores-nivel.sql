-- =====================================================================================================================
-- Esquema de PRUEBAS: columna Nivel de SFEP_Patrocinadores (franja de la portada nueva). Es la misma sentencia que
-- docs/sql/patrocinadores-nivel.sql para la BD real.
-- =====================================================================================================================

ALTER TABLE dbo.SFEP_Patrocinadores ADD Nivel tinyint NULL;   -- 1 principal, 2 patrocinador, 3 producto homologado
GO
