-- =====================================================================================================================
-- Datos INVENTADOS para los inscritos y cuadros públicos. Reutiliza los torneos 5001 (inscritos, 055) y 6001 (cuadro,
-- 060) y añade el desglose de 5001 y un torneo oculto. No cambia los resultados de los tests anteriores.
-- =====================================================================================================================

UPDATE dbo.SFEP_Inscripciones SET Jug1_Apellido2 = 'Prueba' WHERE IdInsc = 9001;
GO

-- 5001: inscripciones masculinas visibles; las femeninas, ocultas (como Camp_Parejas, sin fila visible del género).
INSERT INTO dbo.SFEP_Torneos_Desglose (IdPrueba, Tipo, Genero, Visible, Borrado) VALUES
    (5001, 'ABSOLUTO', 'M', 'S', 'N'),
    (5001, 'ABSOLUTO', 'F', 'N', 'N');
GO

-- 6002: torneo no visible (inscritos y cuadros → no existe).
INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año]) VALUES
    (6002, 602, 1, 'Open Oculto', '2027-02-10', '2027-02-12', '2027-02-01T20:00:00', 'PADEL', 'PAREJAS', 'N', 'N', 'N', 2027);
GO
