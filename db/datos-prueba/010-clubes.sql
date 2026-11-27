-- =====================================================================================================================
-- Datos INVENTADOS para los tests del módulo Clubes. Ninguna persona, club ni dato es real.
-- Cada fila existe para probar un caso concreto (comentado al lado).
-- =====================================================================================================================

-- Provincias (la 0 es la fila «sin provincia» que el ASP excluía).
INSERT INTO dbo.SFEP_Provincias (IdProvincia, Provincia, IdComunidad) VALUES
    (0,  '-',         NULL),
    (28, 'Madrid',    13),
    (41, 'Sevilla',   1),
    (29, 'Málaga',    1),     -- tilde en el nombre de la provincia
    (50, 'Zaragoza',  2);
GO

-- Federaciones: 0 FEP, dos autonómicas y una fuera del rango 1–22 (no debe salir en los filtros).
INSERT INTO dbo.SFEP_Federaciones (IdFederacion, Abreviatura, Comunidad, Web) VALUES
    (0,   'FEP', 0,    'https://www.padelfederacion.es'),
    (1,   'AND', 1,    'https://federacion-andaluza.example'),
    (13,  'MAD', 13,   'https://federacion-madrid.example'),
    (150, 'XXX', 99,   NULL);
GO

-- Clubes.
INSERT INTO dbo.SFEP_Clubes (IdClub, Club, Presidente, Direccion, CP, Localidad, Provincia, Comunidad, Telefono, Telefono2, Email, Web) VALUES
    ('0280001', 'Club de Pádel Ejemplo',      'Presidencia Ejemplo', 'Calle Inventada 1', '28001', 'Madrid',          28, 13, '900000001', NULL,        'club1@ejemplo.test', 'https://club1.example'),
    ('0280002', 'PADEL CENTRO PRUEBA',        NULL,                  NULL,                '28100', 'Alcobendas',      28, 13, '900000002', '900000003', NULL,                 NULL),
    ('0280003', 'Club No Renovado',           NULL,                  NULL,                NULL,    'Madrid',          28, 13, NULL,        NULL,        NULL,                 NULL),   -- sin afiliación del año
    ('0410001', 'Pádel Sevilla Ñandú',        NULL,                  NULL,                '41001', 'Sevilla',         41, 1,  NULL,        NULL,        NULL,                 NULL),   -- ñ y tilde
    ('0290001', 'Club Málaga 100% Pádel',     NULL,                  NULL,                '29001', 'Málaga',          29, 1,  NULL,        NULL,        NULL,                 NULL),   -- % en el nombre (escapar LIKE)
    ('0500001', 'Club Sin Federación',        NULL,                  NULL,                '50001', 'Zaragoza',        50, 2,  NULL,        NULL,        NULL,                 NULL);   -- comunidad sin federación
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
