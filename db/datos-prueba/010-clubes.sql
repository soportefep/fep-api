-- =====================================================================================================================
-- Datos INVENTADOS para los tests del módulo Clubes. Ninguna persona, club ni dato es real.
-- Cada fila existe para probar un caso concreto (comentado al lado).
-- =====================================================================================================================

-- Provincias y federaciones: en 005-territorios.sql.

-- Clubes.
INSERT INTO dbo.SFEP_Clubes (IdClub, Club, Presidente, Direccion, CP, Localidad, Provincia, Comunidad, Telefono, Telefono2, Email, Web) VALUES
    ('0280001', 'Club de Pádel Ejemplo',      'Presidencia Ejemplo', 'Calle Inventada 1', '28001', 'Madrid',          28, 13, '900000001', NULL,        'club1@ejemplo.test', 'https://club1.example'),
    ('0280002', 'PADEL CENTRO PRUEBA',        NULL,                  NULL,                '28100', 'Alcobendas',      28, 13, '900000002', '900000003', NULL,                 NULL),
    ('0280003', 'Club No Renovado',           NULL,                  NULL,                NULL,    'Madrid',          28, 13, NULL,        NULL,        NULL,                 NULL),   -- sin afiliación del año
    ('0410001', 'Pádel Sevilla Ñandú',        NULL,                  NULL,                '41001', 'Sevilla',         41, 1,  NULL,        NULL,        NULL,                 NULL),   -- ñ y tilde
    ('0290001', 'Club Málaga 100% Pádel',     NULL,                  NULL,                '29001', 'Málaga',          29, 1,  NULL,        NULL,        NULL,                 NULL),   -- % en el nombre (escapar LIKE)
    ('0500001', 'Club Sin Federación',        NULL,                  NULL,                '50001', 'Zaragoza',        50, 2,  NULL,        NULL,        NULL,                 NULL),   -- comunidad sin federación
    ('0280004', 'Club Dado de Baja',          NULL,                  NULL,                '28002', 'Madrid',          28, 13, NULL,        NULL,        NULL,                 NULL),   -- baja: solo en Clubes_Cercanos y Localidades antiguos
    ('0280005', 'NO ELEGIR (prueba)',         NULL,                  NULL,                NULL,    'Madrid',          28, 13, NULL,        NULL,        NULL,                 NULL),   -- excluido por nombre en Clubes_Fed
    ('0280006', 'Club Independiente',         NULL,                  NULL,                NULL,    'Madrid',          28, 13, NULL,        NULL,        NULL,                 NULL),   -- excluido en Clubes_Listado
    ('0280007', 'Club Borrado Prueba',        NULL,                  NULL,                NULL,    'Madrid',          28, 13, NULL,        NULL,        NULL,                 NULL);   -- Borrado='S' pero Baja='N'
GO

-- Valores por defecto de las columnas de estado y servicios.
UPDATE dbo.SFEP_Clubes SET Baja = 'N', Borrado = 'N', Independiente = 'N', Renovado = 'N';
GO

-- Casos concretos.
UPDATE dbo.SFEP_Clubes SET Renovado = 'S', Latitud = '40.4168', Longitud = '-3.7038',
       Email = 'info@topclub.test',              -- «TOP» desaparece en la fachada (limpiar)
       EmailFiscal = 'facturas@ejemplo.test',
       Clases = 'S', TPV = 'S', ReservaWeb = 'S', ReservaSMS = 'N', ReservaTelf = 'S', OrganizaPartidos = 'N',
       PistasCubMuro = 2, PistasDesMuro = 0, PistasCubCristal = 4, PistasDesCristal = 1, PistasInd = 0, Logo = 'logo1.png'
WHERE IdClub = '0280001';
UPDATE dbo.SFEP_Clubes SET Latitud = '40.5400', Longitud = '-3.6400' WHERE IdClub = '0280002';   -- Alcobendas (~15 km)
UPDATE dbo.SFEP_Clubes SET Latitud = '37.3891', Longitud = '-5.9845' WHERE IdClub = '0410001';   -- Sevilla
UPDATE dbo.SFEP_Clubes SET Baja = 'S', Latitud = '40.4200', Longitud = '-3.7000' WHERE IdClub = '0280004';   -- a ~0,5 km del 0280001
UPDATE dbo.SFEP_Clubes SET Independiente = 'S' WHERE IdClub = '0280006';
UPDATE dbo.SFEP_Clubes SET Borrado = 'S' WHERE IdClub = '0280007';
GO

-- Fotos del club 0280001 (una borrada: no debe salir).
INSERT INTO dbo.SFEP_Clubes_Fotos (IdClub, Foto, Borrado) VALUES
    ('0280001', 'foto1.jpg',   'N'),
    ('0280001', 'foto2.jpg',   'N'),
    ('0280001', 'borrada.jpg', 'S');
GO

-- Afiliación anual: todos renovados en 2026 salvo 0280003; 0280002 además en 2025.
INSERT INTO dbo.SFEP_Clubes_Licencia (IdClub, [Año], Renovado) VALUES
    ('0280001', 2026, 'S'),
    ('0280002', 2025, 'S'),
    ('0280002', 2026, 'S'),
    ('0280003', 2026, 'N'),
    ('0410001', 2026, 'S'),
    ('0290001', 2026, 'S'),
    ('0500001', 2026, 'S');
GO

-- Personas inventadas. FechaNac como texto dd/mm/aaaa; una inválida para comprobar TRY_CONVERT.
INSERT INTO dbo.SFEP_Fichas (LicenciaJugador, Nombre, Apellido1, Apellido2, Genero, FechaNac) VALUES
    (900001, 'Ana',    'Ejemplo',  'Prueba',  'F', '15/03/2010'),   -- menor (categoría por edad)
    (900002, 'Luis',   'Ejemplo',  'Ensayo',  'M', '01/01/1990'),
    (900003, 'Marta',  'Ñúñez',    NULL,      'F', '31/12/1985'),   -- sin segundo apellido
    (900004, 'Pablo',  'Prueba',   'Error',   'M', '99/99/9999');   -- fecha inválida
GO

-- Licencias: autonómicas y nacionales, tramitadas o no, de otro año y de otro tipo.
INSERT INTO dbo.SFEP_Licencia (IdLicencia, [Año], Tipo, Tramitado, ClubLicencia, ClubNacional) VALUES
    (900001, 2026, 'J', 'S', '0280001', '0280001'),
    (900002, 2026, 'J', 'S', '0280001', NULL),
    (900003, 2026, 'J', 'N', '0280001', NULL),       -- no tramitada: no debe salir
    (900004, 2025, 'J', 'S', '0280001', NULL),       -- de otro año: no debe salir en 2026
    (900002, 2026, 'T', 'S', '0280001', NULL);       -- licencia de técnico: no es de jugador
GO

-- Torneos organizados por clubes.
INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdFederacion, Torneo, FechaFin, ModalidadTorneo, Club, Borrado, Visible) VALUES
    (1001, 0,  'Campeonato de Prueba',      '2026-06-15', 'PAREJAS', '0280001', 'N', 'S'),
    (1002, 13, 'Torneo Autonómico Prueba',  '2026-03-01', 'PAREJAS', '0280001', 'N', 'S'),
    (1003, 0,  'Torneo Borrado',            '2026-02-01', 'PAREJAS', '0280001', 'S', 'S'),   -- borrado
    (1004, 0,  'Torneo Sin Desglose',       '2026-01-01', 'PAREJAS', '0280001', 'N', 'S');   -- sin desglose
GO

INSERT INTO dbo.SFEP_Torneos_Desglose (IdPrueba) VALUES (1001), (1002), (1003);
GO
