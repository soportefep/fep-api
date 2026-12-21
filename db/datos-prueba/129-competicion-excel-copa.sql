-- =====================================================================================================================
-- Datos INVENTADOS para el Excel de posibles clasificados de la Copa: torneo 7491 (circuito COPA1, cierra el 15/09/2031)
-- con dos federaciones preinscritas (una con email), una borrada y la preinscripción de un club (sin federación, no cuenta).
-- Torneo 7492, de otro circuito (no es de la Copa). Claves y emails inventados.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Club, ClaseEquipos, Circuito) VALUES
    (7491, 7491, 0, 'Copa Excel Prueba', '2031-10-15', '2031-10-17', '2031-09-15T23:59:00', 'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'S', 2031, NULL, 'FEDERACIONES', ' copa1 '),
    (7492, 7492, 0, 'Liga Excel Prueba', '2031-10-15', '2031-10-17', '2031-09-15T23:59:00', 'ABSOLUTO', 'EQUIPOS', 'S', 'N', 'S', 2031, NULL, 'CLUBES', 'LIGA');
GO

INSERT INTO dbo.SFEP_TorneosEquipos_Acesso (IdPrueba, IdClub, NombreClub, IdFederacion, Email, CodigoAcceso, Borrado) VALUES
    (7491, NULL,      NULL,             13,   'madrid7491@ejemplo.test', ' CLAVE-EXCEL-MAD ', 'N'),
    (7491, NULL,      NULL,             1,    NULL,                      'CLAVE-EXCEL-AND',   'N'),
    (7491, NULL,      NULL,             1,    NULL,                      'CLAVE-EXCEL-BORRADA', 'S'),
    (7491, '0280001', 'Club de prueba', NULL, NULL,                      'CLAVE-EXCEL-CLUB',  'N'),
    (7492, NULL,      NULL,             13,   NULL,                      'CLAVE-EXCEL-LIGA',  'N');
GO
