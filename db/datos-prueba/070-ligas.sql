-- =====================================================================================================================
-- Datos INVENTADOS para las ligas por equipos: liga 7001 (federación 1, temporada 2027, por equipos y de liga, para no
-- cambiar los listados de torneos anteriores). Ningún nombre, DNI, teléfono, email ni clave es real.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], InfoInscripcion) VALUES
    (7001, 701, 1, 'Liga Prueba Equipos ', '2027-02-01', '2027-06-01', '2027-01-20T20:00:00', 'PADEL', 'EQUIPOS', 'S', 'N', 'S', 2027,
     N'Hasta el 09/01.' + CHAR(13) + CHAR(10) + N'Pago "online".');
GO

-- Grupos: dos visibles (femenino y masculino, fases 1 y 2), uno oculto y uno con género desconocido (arrastra).
SET IDENTITY_INSERT dbo.SFEP_Torneos_Ligas ON;
INSERT INTO dbo.SFEP_Torneos_Ligas (IdCat, IdPrueba, Categoria, Genero, Visible, Borrado, TipoCuadro, Fase, NumJugMin, NumJugMax) VALUES
    (701, 7001, '1ª Masculina ', 'M', 'S', 'N', 'N', 1, 4, 8),
    (702, 7001, '1ª Femenina',   'F', 'S', 'N', 'S', 2, 4, 8),
    (703, 7001, 'Oculto',        'M', 'N', 'N', 'N', 1, 4, 8),
    (704, 7001, 'Sin Genero',    'Z', 'S', 'N', 'N', 9, 4, 8);   -- fase sin nombre: no sale con fases
SET IDENTITY_INSERT dbo.SFEP_Torneos_Ligas OFF;
GO

INSERT INTO dbo.SFEP_Torneos_Ligas_Fases (IdPrueba, Orden, Fase) VALUES (7001, 1, 'Fase regular'), (7001, 2, 'Fase final');
GO

-- Equipos: dos del grupo femenino (uno sin aceptar), uno masculino, uno borrado y uno de un club inexistente.
INSERT INTO dbo.SFEP_Inscripciones_Equipos (IdEquipo, IdPrueba, Grupo, Equipo, NombreEquipo, Aceptado, Borrado, Genero, Capitan, Telefono, Email, Aleatorio, Puntos) VALUES
    (45000, 7001, 702, '0280001', 'Equipo Uno ', 'S', 'N', 'F', 'Capitana Uno', '600000011', 'uno@ejemplo.test', 'CLAVE-PRUEBA-1', 12),
    (45001, 7001, 702, '0280002', NULL,          'N', 'N', 'F', 'Capitana Dos', NULL,        NULL,               'CLAVE-PRUEBA-2', NULL),
    (45002, 7001, 701, '0280003', 'Equipo Tres', 'S', 'N', 'M', 'Capitán Tres', NULL,        NULL,               'CLAVE-PRUEBA-3', 5),
    (45003, 7001, 702, '0280001', 'Borrado',     'S', 'S', 'F', NULL,           NULL,        NULL,               NULL,             0),
    (45004, 7001, 701, '9999999', 'Sin Club',    'S', 'N', 'M', NULL,           NULL,        NULL,               NULL,             0);
GO

INSERT INTO dbo.SFEP_Inscripciones_Equipos_Jugadores (IdEquipo, NumLicencia, Nombre, Apellido1, Apellido2, Categoria, Puntos, DNI, Telefono, Email, FechaNac, Borrado) VALUES
    (45000, 900001, 'Ana', 'Ejemplo', 'Prueba', 'ALEVIN',   10.5, 'X0000001A', '600000001', 'ana@ejemplo.test', '15/03/2010', 'N'),
    (45000, 900003, 'Marta', 'Ñúñez', NULL,     'ABSOLUTO', 3,    'X0000003C', NULL,        NULL,               NULL,         'N'),
    (45000, 900004, 'Baja', 'Borrada', NULL,    'ABSOLUTO', 0,    NULL,        NULL,        NULL,               NULL,         'S');
GO

INSERT INTO dbo.SFEP_Torneos_Liguilla (IdPrueba, Genero, [Categoría], Nivel, Posicion, NumPareja, Pareja, Puntos, EG, EE, EP, PG, PP, SetG, SetP, JG, JP) VALUES
    (7001, 'F', '702', NULL, 2, 45001, 'Equipo Dos',  3, 1, 1, 1, 4, 5, 9, 11, 60, 70),
    (7001, 'F', '702', NULL, 1, 45000, 'Equipo Uno ', 7, 2, 1, 0, 7, 2, 14, 5, 80, 50);
GO

INSERT INTO dbo.SFEP_Torneos_Adjuntos (IdTorneo, Archivo, Link, Icono) VALUES (7001, 'Normativa liga.pdf', 'Normativa', 'pdf.png');
GO
