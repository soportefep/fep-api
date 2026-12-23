-- Datos INVENTADOS de los clasificatorios de menores: el 90020 los agrupa y se tiene a sí mismo de padre, como en la gestión.
-- El 90023 no tiene padre: sale por ser el ligado del 90022. Oculto (90024), borrado (90025) y ligado de otra federación (90026), no.
-- Son de EQUIPOS y de 2017 para no contar en los listados y finalizados de las demás pruebas.
INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], TorneoPadre, TorneoLigado) VALUES
    (90020, 0,  'Clasificatorio Territorial Prueba', '2017-03-06', '2017-03-19', '2017-03-01T20:00:00', 'MENORES', 'EQUIPOS', 'N', 'N', 'S', 2017, 90020, 0),
    (90021, 1,  'Clasificatorio Andalucía Prueba',   '2017-03-10', '2017-03-12', '2017-03-06T20:00:00', 'MENORES', 'EQUIPOS', 'N', 'N', 'S', 2017, 90020, 90026),
    (90022, 13, 'Clasificatorio Madrid Prueba A',    '2017-03-10', '2017-03-12', '2017-03-06T20:00:00', 'MENORES', 'EQUIPOS', 'N', 'N', 'S', 2017, 90020, 90023),
    (90023, 13, 'Clasificatorio Madrid Prueba B',    '2017-03-17', '2017-03-19', '2017-03-06T20:00:00', 'MENORES', 'EQUIPOS', 'N', 'N', 'S', 2017, 0, 0),
    (90024, 13, 'Clasificatorio Oculto Prueba',      '2017-03-10', '2017-03-12', '2017-03-06T20:00:00', 'MENORES', 'EQUIPOS', 'N', 'N', 'N', 2017, 90020, 0),
    (90025, 13, 'Clasificatorio Borrado Prueba',     '2017-03-10', '2017-03-12', '2017-03-06T20:00:00', 'MENORES', 'EQUIPOS', 'N', 'S', 'S', 2017, 90020, 0),
    (90026, 13, 'Otra Federación Prueba',            '2017-03-10', '2017-03-12', '2017-03-06T20:00:00', 'MENORES', 'EQUIPOS', 'N', 'N', 'S', 2017, 0, 0);
GO
