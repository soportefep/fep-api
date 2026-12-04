-- =====================================================================================================================
-- Datos INVENTADOS del listado de campeonatos: el 2004 es de silla de ruedas (Circuito SILLA) y tres torneos que el
-- listado no enseña (FIP, empresas y programa Impulso). Terminan después del 30/11/2026 para no cambiar los finalizados.
-- =====================================================================================================================

UPDATE dbo.SFEP_Torneos SET Circuito = 'SILLA' WHERE IdPrueba = 2004;
GO

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Empresas, ProgramaImpulso, TorneoLigadoFEP) VALUES
    (2008, 13, 'FIP Prueba',      '2026-12-20', '2026-12-22', '2026-12-15T20:00:00', 'ABSOLUTO', 'PAREJAS', 'N', 'N', 'S', 2026, 'N', 'N', 19721),
    (2009, 13, 'Torneo Empresas', '2026-12-20', '2026-12-22', '2026-12-15T20:00:00', 'ABSOLUTO', 'PAREJAS', 'N', 'N', 'S', 2026, 'S', 'N', 0),
    (2010, 13, 'Torneo Impulso',  '2026-12-20', '2026-12-22', '2026-12-15T20:00:00', 'ABSOLUTO', 'PAREJAS', 'N', 'N', 'S', 2026, 'N', 'S', 0);
GO

-- Marcadores del 4001: uno activo, uno oculto y uno borrado; y su vídeo, visible.
INSERT INTO dbo.SFEP_Torneos_Arbitraje (IdPrueba, IdPartido, Aleatorio, Visible, Borrado) VALUES
    (4001, 7, 'ABC123   ', 'S', 'N'),
    (4001, 8, 'OCULTO',    'N', 'N'),
    (4001, 9, 'BORRADO',   'S', 'S');
GO

UPDATE dbo.SFEP_Torneos SET VisibleVideo = 'S', Youtube = 'https://youtu.be/L34o95OpQMo' WHERE IdPrueba = 4001;
GO
