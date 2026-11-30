-- =====================================================================================================================
-- Datos INVENTADOS de Territorios y Federaciones. Las credenciales son de prueba y no existen en ningún sistema real.
-- =====================================================================================================================

-- Países, insertados desordenados para comprobar que la API ordena por identificador.
INSERT INTO dbo.SFEP_Paises (IdPais, Pais) VALUES
    (3, 'Portugal'),
    (1, 'España'),
    (2, 'Francia');
GO

-- Comunidades: la 25 (>= 20) no debe salir, como en la API antigua.
INSERT INTO dbo.SFEP_Comunidades (IdComunidad, Comunidad) VALUES
    (13, 'Madrid'),
    (1,  'Andalucía'),
    (2,  'Aragón'),
    (25, 'Extranjero (prueba)');
GO

-- Provincias (la 0 es la fila «sin provincia» que el ASP excluía).
INSERT INTO dbo.SFEP_Provincias (IdProvincia, Provincia, IdComunidad) VALUES
    (0,  '-',         NULL),
    (28, 'Madrid',    13),
    (41, 'Sevilla',   1),
    (29, 'Málaga',    1),     -- tilde en el nombre de la provincia
    (50, 'Zaragoza',  2);
GO

-- Federaciones: 0 FEP, dos autonómicas (una con credenciales de la API antigua) y una fuera del rango 1–99.
INSERT INTO dbo.SFEP_Federaciones (IdFederacion, Federacion, Abreviatura, Comunidad, Web, Org_id, Secret_Key) VALUES
    (0,   'Federación Española de Pádel (prueba)', 'FEP', 0,  'https://www.padelfederacion.es',         NULL,             NULL),
    (1,   'Federación Andaluza (prueba)',          'AND', 1,  'https://federacion-andaluza.example',    'ORG-PRUEBA-AND', 'clave-de-prueba-and'),
    (13,  'Federación de Madrid (prueba)',         'MAD', 13, 'https://federacion-madrid.example',      NULL,             NULL),
    (150, 'Fuera de rango (prueba)',               'XXX', 99, NULL,                                     NULL,             NULL);
GO
