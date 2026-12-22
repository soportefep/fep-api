-- =====================================================================================================================
-- Datos INVENTADOS para la Copa sin pagar: torneo 7501 de la FEP (crear equipos hasta el 20/09/2031 a las 12:00). Equipos de
-- la federación 13 con el pedido 75010: uno sin pagar (rechazado 0190), uno pagado (0000) y uno con justificante (no
-- cuentan como sin pagar). Otro de la federación 13 ya eliminado con el pedido 75011 rechazado; otro eliminado sin pedido
-- (eliminado por la federación, no por el pago) y uno de la federación 1 eliminado con pago rechazado. Emails inventados.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Club, ClaseEquipos) VALUES
    (7501, 7501, 0, 'Copa Sin Pagar Prueba', '2031-10-01', '2031-10-03', '2031-09-20T12:00:00', 'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'S', 2031, '0280001', 'AUTONOMICA');
GO

-- 7501 es de la Copa por su circuito (la Copa se reconoce por el torneo, no por Grupo2).
UPDATE dbo.SFEP_Torneos SET Circuito = 'COPA' WHERE IdPrueba = 7501;
GO

INSERT INTO dbo.SFEP_Inscripciones_Equipos (IdEquipo, IdPrueba, Equipo, NombreEquipo, Aceptado, Borrado, Genero, Aleatorio, NumEquipo, Grupo2, Email, PuntosInicio, IdTPV, Importe, ResultadoTPV, ArchivoTransferencia) VALUES
    (75011, 7501, '0280001', 'Madrid Sin Pagar',  'S', 'N', 'M', '75011-M-1111', 0, '13', 'equipo75011@ejemplo.test', 2, 75010, 160, '0190', NULL),
    (75012, 7501, '0280001', 'Madrid Pagado',     'S', 'N', 'F', '75012-F-2222', 0, '13', NULL, 1, 75010, 160, '0000', NULL),
    (75013, 7501, '0280001', 'Madrid Justificante','S', 'N', 'M', '75013-M-3333', 0, '13', NULL, 3, 75010, 160, '0190', 'justificante.pdf'),
    (75014, 7501, '0280001', 'Madrid Eliminado',  'S', 'S', 'F', '75014-F-4444', 0, '13', NULL, 4, 75011, 160, '9915', NULL),
    (75015, 7501, '0280001', 'Madrid Lo Quito',   'S', 'S', 'M', '75015-M-5555', 0, '13', NULL, 1, NULL, NULL, NULL, NULL),
    (75016, 7501, '0280001', 'Andalucia Fuera',   'S', 'S', 'M', '75016-M-6666', 0, '1',  NULL, 1, 75012, 160, '0190', NULL);
GO
