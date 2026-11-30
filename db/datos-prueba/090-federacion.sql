-- =====================================================================================================================
-- Datos INVENTADOS de Federación: ficha de las federaciones 1 y 13 y licencias del año 2031 (ningún otro script usa
-- ese año, así que los recuentos son solo de aquí). Ningún nombre, teléfono ni email es real.
-- =====================================================================================================================

UPDATE dbo.SFEP_Federaciones
SET Presidente = 'Presidencia de Prueba ', Direccion = 'Calle Inventada 13', CP = '28013', Localidad = 'Madrid',
    Telefono1 = '910000013', Telefono2 = ' ', Email = 'federacion@madrid.example'
WHERE IdFederacion = 13;
UPDATE dbo.SFEP_Federaciones SET Telefono2 = '950000001' WHERE IdFederacion = 1;
GO

-- 900201 F 16 años (menor), 900202 M 21 (sub-23, también técnico), 900203 M 41 (veterano, también árbitro habilitado),
-- 900204 F 31 (senior), 900205 M sin fecha válida, 900206 sin tramitar, 900207 F 46 sin federación en la licencia,
-- 900208 árbitro no habilitado, 900209 técnico de la federación 13 con ficha de la comunidad 1.
INSERT INTO dbo.SFEP_Fichas (LicenciaJugador, Nombre, Apellido1, Genero, FechaNac, Comunidad, ArbitroHabilitadoFEP) VALUES
    (900201, 'Estadística', 'Uno',    'F', '15/03/2015', 13, NULL),
    (900202, 'Estadística', 'Dos',    'M', '01/01/2010', 13, NULL),
    (900203, 'Estadística', 'Tres',   'M', '30/12/1990', 1,  'S'),
    (900204, 'Estadística', 'Cuatro', 'F', '05/05/2000', 1,  NULL),
    (900205, 'Estadística', 'Cinco',  'M', '31/02/1999', 1,  NULL),
    (900206, 'Estadística', 'Seis',   'M', '01/01/1995', 13, NULL),
    (900207, 'Estadística', 'Siete',  'F', '01/01/1985', NULL, NULL),
    (900208, 'Estadística', 'Ocho',   'M', '01/01/1980', 13, 'N'),
    (900209, 'Estadística', 'Nueve',  'M', '01/01/1975', 1,  NULL);
GO

INSERT INTO dbo.SFEP_Licencia (IdLicencia, [Año], Tipo, Tramitado, Federacion, IdFicha)
SELECT v.IdLicencia, 2031, v.Tipo, v.Tramitado, v.Federacion, f.IdFicha
FROM (VALUES
    (900201, 'J', 'S', 13),
    (900202, 'J', 'S', 13),
    (900202, 'T', 'S', 13),
    (900203, 'J', 'S', 1),
    (900203, 'A', 'S', 1),
    (900204, 'J', 'S', 1),
    (900205, 'J', 'S', 1),
    (900206, 'J', 'N', 13),
    (900207, 'J', 'S', NULL),
    (900208, 'A', 'S', 13),
    (900209, 'T', 'S', 13)
) AS v (IdLicencia, Tipo, Tramitado, Federacion)
INNER JOIN dbo.SFEP_Fichas AS f ON f.LicenciaJugador = v.IdLicencia;
GO

-- Clubes de 2031: dos de Madrid (13) y uno de Andalucía (1) renovados; uno sin renovar; uno de una comunidad sin
-- federación.
INSERT INTO dbo.SFEP_Clubes_Licencia (IdClub, [Año], Renovado) VALUES
    ('0280001', 2031, 'S'),
    ('0280002', 2031, 'S'),
    ('0280003', 2031, 'N'),
    ('0410001', 2031, 'S'),
    ('0500001', 2031, 'S');
GO

-- Histórico: el de 2031 (año en curso de las pruebas) no sale, se cuenta en vivo; el de valor NULL tampoco.
INSERT INTO dbo.SFEP_Web_Historial ([Año], Federacion, Licencia) VALUES
    (2030, 13, 120),
    (2012, 13, 50),
    (2029, 13, 100),
    (2031, 13, 999),
    (2028, 13, NULL),
    (2030, 1, 80);
GO
