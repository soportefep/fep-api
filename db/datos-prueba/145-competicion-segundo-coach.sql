-- =====================================================================================================================
-- Datos INVENTADOS para el segundo coach de una pareja (esquema 145): torneo de menores por parejas 7245. La técnica
-- 990345 es primera coach de una pareja y segunda de otra; el 990346, solo segundo coach (de dos parejas y de una
-- borrada); el 990347, solo segundo coach de la borrada.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], Club) VALUES
    (7245, 7450, 0, 'TyC Segundo Coach Prueba', '2031-07-12', '2031-07-14', '2031-07-01T12:00:00', 'MENORES', 'PAREJAS', 'N', 'N', 'S', 2031, '0280001');
GO

INSERT INTO dbo.SFEP_Fichas (LicenciaJugador, Nombre, Apellido1, Apellido2, Genero, FechaNac, NombreCompleto, LicenciaTecnico, LicenciaArbitro, DNI, ClaveMod) VALUES
    (NULL, 'Primera', 'Coach', 'Prueba', 'F', '01/01/1980', 'Primera Coach Prueba', 990345, NULL, NULL, NULL),
    (NULL, 'Segundo', 'Coach', 'Prueba', 'M', '01/01/1981', 'Segundo Coach Prueba', 990346, NULL, NULL, NULL),
    (NULL, 'Tercero', 'Coach', 'Prueba', 'M', '01/01/1982', 'Tercero Coach Prueba', 990347, NULL, NULL, NULL);
INSERT INTO dbo.SFEP_Licencia (IdLicencia, [Año], Tipo, Tramitado, ClubLicencia, ClubNacional, Federacion, IdFicha)
SELECT f.LicenciaTecnico, 2031, 'T', 'S', '0280001', NULL, NULL, f.IdFicha FROM dbo.SFEP_Fichas AS f WHERE f.LicenciaTecnico IN (990345, 990346, 990347);
GO

SET IDENTITY_INSERT dbo.SFEP_Inscripciones ON;
INSERT INTO dbo.SFEP_Inscripciones (IdInsc, IdPrueba, Jug1_Licencia, Jug2_Licencia, Aleatorio, Borrado, Coach, Coach2) VALUES
    (724501, 7245, 990201, 0, 'SC01', 'N', 0,      990346),
    (724502, 7245, 990202, 0, 'SC02', 'N', 0,      990345),
    (724503, 7245, 990203, 0, 'SC03', 'N', 990345, NULL),
    (724504, 7245, 990204, 0, 'SC04', 'S', 990345, 990347),
    (724505, 7245, 990205, 0, 'SC05', 'N', 990345, 990346);
SET IDENTITY_INSERT dbo.SFEP_Inscripciones OFF;
-- El segundo coach envió el formulario de la web actual sin elegir nada: no ha firmado.
UPDATE dbo.SFEP_Inscripciones SET AceptaLOPDCoach2 = '-', AceptaCOVIDCoach2 = '-', AceptaFotosCoach2 = '-' WHERE IdInsc = 724501;
GO
