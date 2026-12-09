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

-- Arbitraje activo del 4001: uno activo con su vídeo, uno oculto (su vídeo sí cuenta) y uno borrado; y el vídeo del
-- torneo, visible. El partido del cuadro sale de los horarios (género, categoría, nivel, avance y posición; categoría
-- propia para no tocar los cuadros del 4001).
INSERT INTO dbo.SFEP_Torneos_Horarios (IdPrueba, IdPartido, Categoria, Cuadro, Avance, Genero, Posicion, Nivel, Visible) VALUES
    (4001, 71, 'DIRECTO', 'Final', 1, 'M', 1, 1, 'S'),
    (4001, 72, 'DIRECTO', 'Final', 1, 'M', 2, 1, 'S');
INSERT INTO dbo.SFEP_Torneos_Arbitraje (IdPrueba, Genero, Categoria, Nivel, Avance, Posicion, Aleatorio, Visible, Borrado, EnlaceYoutube) VALUES
    (4001, 'M', 'DIRECTO', 1, 1, 1, 'ABC123   ', 'S', 'N', 'https://www.youtube.com/live/AbCdEfGhIj1?si=x'),
    (4001, 'M', 'DIRECTO', 1, 1, 2, 'OCULTO',    'N', 'N', ' https://youtu.be/ZyXwVuTsRq2 '),
    (4001, 'M', 'DIRECTO', 1, 2, 1, 'BORRADO',   'S', 'S', NULL);
GO

UPDATE dbo.SFEP_Torneos SET VisibleVideo = 'S', Youtube = 'https://youtu.be/L34o95OpQMo' WHERE IdPrueba = 4001;
GO
