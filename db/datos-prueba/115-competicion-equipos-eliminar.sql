-- =====================================================================================================================
-- Datos INVENTADOS para eliminar un equipo y para los clubes preinscritos: torneo 7401 (CLUBES) con un equipo con
-- código y dos jugadores, un equipo ya borrado y uno de la Copa; tres preinscripciones (una borrada). Torneo 7408 de silla
-- (oculto), con un equipo. Códigos inventados.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Club, ClaseEquipos) VALUES
    (7401, 741, 0, 'Cto. Equipos Eliminar Prueba', '2031-06-08', '2031-06-10', '2031-05-20T12:00:00', 'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'S', 2031, '0280001', 'CLUBES'),
    (7408, 748, 0, 'Cto. Equipos Silla Prueba',    '2031-06-08', '2031-06-10', '2031-05-20T12:00:00', 'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'N', 2031, '0280001', 'CLUBES');
GO

-- 7408: circuito de silla de ruedas; sus jugadores/as van con la licencia de silla.
UPDATE dbo.SFEP_Torneos SET Circuito = 'SILLA' WHERE IdPrueba = 7408;
GO

INSERT INTO dbo.SFEP_Inscripciones_Equipos (IdEquipo, IdPrueba, Equipo, NombreEquipo, Aceptado, Borrado, Genero, Capitan, Aleatorio, NumEquipo, Grupo2) VALUES
    (74011, 7401, '0280001', NULL, 'S', 'N', 'M', 'Capitan Prueba', '74011-M-1234', 2, NULL),
    (74012, 7401, '0280001', NULL, 'S', 'S', 'F', 'Borrada Prueba', '74012-F-5678', 1, NULL),
    (74013, 7401, '0280001', NULL, 'S', 'N', 'M', 'Copa Prueba',    '74013-M-0000', NULL, '13'),
    (74014, 7401, '0280001', NULL, 'S', 'N', 'F', 'Para Eliminar',  '74014-F-4321', 3, NULL),    -- solo para el test de eliminar
    (74081, 7408, '0280001', NULL, 'S', 'N', 'X', 'Silla Prueba',   '74081-X-2468', 1, NULL);
GO

INSERT INTO dbo.SFEP_Inscripciones_Equipos_Jugadores (IdEquipo, NumLicencia, Nombre, Apellido1, Apellido2, Categoria, Puntos, Borrado) VALUES
    (74011, 990401, 'Rosa', 'Eliminar', 'Prueba', 'ABS', 10, 'N'),
    (74011, 990402, 'Luis', 'Eliminar', 'Prueba', 'ABS', 5,  'N'),
    (74014, 990403, 'Ana',  'Borrar',   'Prueba', 'ABS', 8,  'N'),
    (74014, 990404, 'Eva',  'Borrar',   'Prueba', 'ABS', 4,  'N');
GO

INSERT INTO dbo.SFEP_TorneosEquipos_Acesso (IdPrueba, IdClub, NombreClub, IdFederacion, DNI, Responsable, Email, Telefono, CodigoAcceso, EquiposMasc, EquiposFem, EquiposMix, MandadoMail, FechaMod, Borrado) VALUES
    (7401, '0280001', 'Club de Pádel Ejemplo', 13, '00000009X', 'Responsable Prueba', 'responsable@ejemplo.invalid', '600000000', 'CLUB-01012031-1', '2', '1', '', '04/03/2031 9:15:00', '02/03/2031 10:00:00', 'N'),
    (7401, '0280002', 'Club Sin Código',      12, '00000008J', 'Otro Prueba',        'otro@ejemplo.invalid',        '600000001', NULL,              '1', '0', '0', '', '05/03/2031 18:30:00', 'N'),
    (7401, '0280003', 'Club Borrado',         12, '00000007E', 'Borrado Prueba',     'borrado@ejemplo.invalid',     '600000002', NULL,              '3', '3', '0', NULL, '01/03/2031 09:00:00', 'S');
GO

-- Aviso al eliminar: el email del equipo y el responsable que lo creó (Quien = DNI de su preinscripción).
UPDATE dbo.SFEP_Inscripciones_Equipos SET Email = 'capitan@ejemplo.invalid', Quien = '00000009X' WHERE IdEquipo = 74011;
GO
