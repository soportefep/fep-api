-- =====================================================================================================================
-- Esquema de PRUEBAS de los inscritos y cuadros públicos de un torneo (/api/v1/competicion/torneos/{id}/inscritos y
-- …/cuadros). Solo añade lo que no tenían los esquemas anteriores. Tipos SUPUESTOS.
-- =====================================================================================================================

-- Segundo apellido de cada jugador (el listado público muestra «Nombre Apellido1 Apellido2», como Camp_Parejas_Inscritos).
ALTER TABLE dbo.SFEP_Inscripciones ADD Jug1_Apellido2 varchar(100) NULL, Jug2_Apellido2 varchar(100) NULL;
GO
