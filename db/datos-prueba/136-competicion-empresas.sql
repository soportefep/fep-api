-- =====================================================================================================================
-- Datos INVENTADOS del histórico de torneos de empresas (antes Empresas.asp): dos de la FEP de años distintos y uno
-- oculto, que no sale. El 2009 (100-…) es de otra federación y tampoco sale.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Empresas) VALUES
    (90001, 0, 'Empresas Fase Prueba', '2015-10-16', '2015-10-18', '2015-10-10T20:00:00', 'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'S', 2015, 'S'),
    (90002, 0, 'Empresas Master Prueba', '2018-11-30', '2018-12-02', '2018-11-20T20:00:00', 'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'S', 2018, 'S'),
    (90003, 0, 'Empresas Oculto', '2017-05-05', '2017-05-07', '2017-05-01T20:00:00', 'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'N', 2017, 'S');
GO
