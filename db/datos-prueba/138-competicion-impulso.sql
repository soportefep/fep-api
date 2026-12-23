-- Datos INVENTADOS del Programa Impulso: dos de la FEP de años distintos (uno con página en otra web) y uno oculto, que no sale.
-- El 2010 (100-…) es de otra federación y tampoco sale.
-- Son de EQUIPOS para no contar entre los finalizados de parejas de las demás pruebas.
INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Empresas, ProgramaImpulso, LinkCuadros) VALUES
    (90011, 0, 'Impulso Santander Prueba', '2017-06-05', '2017-06-07', '2017-06-01T20:00:00', 'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'S', 2017, 'N', 'S', ''),
    (90012, 0, 'Impulso Castellón Prueba', '2025-05-25', '2025-05-31', '2025-05-20T20:00:00', 'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'S', 2025, 'N', 'S', 'ejemplo.test/torneos/impulso'),
    (90013, 0, 'Impulso Oculto', '2024-05-05', '2024-05-07', '2024-05-01T20:00:00', 'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'N', 2024, 'N', 'S', '');
GO
