-- =====================================================================================================================
-- Datos INVENTADOS para «Busco pareja»: un torneo de menores (7101) y uno absoluto (7102), tres jugadores con su clave
-- personal y tres altas (dos en la lista y una ya inscrita). No cambia los resultados de los tests anteriores.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año]) VALUES
    (7101, 711, 1, 'Master Menores Prueba', '2031-03-10', '2031-03-12', '2031-03-01T20:00:00', 'MENORES',  'PAREJAS', 'N', 'N', 'S', 2031),
    (7102, 712, 1, 'Open Absoluto Prueba',  '2031-03-10', '2031-03-12', '2031-03-01T20:00:00', 'ABSOLUTO', 'PAREJAS', 'N', 'N', 'S', 2031);
GO

INSERT INTO dbo.SFEP_Fichas (LicenciaJugador, Nombre, Apellido1, Apellido2, Genero, FechaNac, ClaveMod) VALUES
    (990101, 'Pablo', 'Menor',  'Prueba', 'M', '10/04/2014', 'ClaveP1 '),   -- con espacio final, como CHAR antiguos
    (990102, 'Irene', 'Menor',  'Ensayo', 'F', '22/09/2013', 'ClaveI2'),
    (990103, 'Hugo',  'Sin',    'Clave',  'M', '01/01/2015', NULL);
GO

INSERT INTO dbo.SFEP_Torneos_BuscoPareja (Torneo, Licencia, Jugador, Genero, Categoria, Lado, Provincia, Email, Observaciones, Fecha, Estado, FechaEstado) VALUES
    (7101, 990101, 'PABLO MENOR PRUEBA', 'M', 'INFANTIL', 'DRIVE', 'TOLEDO', 'pablo@ejemplo.test', 'Nivel medio', '2031-02-01T10:00:00', 'P', '2031-02-01T10:00:00'),
    (7101, 990102, 'IRENE MENOR ENSAYO', 'F', 'ALEVIN',   'REVES', 'MADRID', 'irene@ejemplo.test', NULL,          '2031-02-02T10:00:00', 'V', '2031-02-05T10:00:00'),
    (7101, 990103, 'HUGO SIN CLAVE',     'M', 'BENJAMIN', 'AMBOS', 'MADRID', 'hugo@ejemplo.test',  NULL,          '2031-02-03T10:00:00', 'P', '2031-02-03T10:00:00');
GO
