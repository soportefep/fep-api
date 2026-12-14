-- Datos INVENTADOS para la solicitud de certificados (118-licencias-certificados.sql). Licencias 9908xx.
INSERT INTO dbo.SFEP_Fichas (LicenciaJugador, Nombre, Apellido1, Apellido2, Genero, FechaNac, NombreCompleto, LicenciaSilla, LicenciaTecnico) VALUES
    (990801, 'Carla', 'Certificado', 'Prueba', 'F', '02/02/1990', 'CARLA  CERTIFICADO PRUEBA', NULL, 990803),
    (990802, 'Dani',  'Certificado', NULL,     'M', '10/10/2014', NULL,                         990804, NULL);
INSERT INTO dbo.SFEP_Licencia (IdLicencia, [Año], Tipo, Tramitado, ClubLicencia, ClubNacional) VALUES
    (990801, 2026, 'J', 'S', '0280001', NULL),
    (990801, 2025, 'J', 'S', '0280001', NULL),
    (990802, 2025, 'J', 'S', '0280001', NULL),     -- solo la del año pasado: no federado en 2026
    (990803, 2026, 'T', 'N', NULL, NULL);          -- técnico sin tramitar
