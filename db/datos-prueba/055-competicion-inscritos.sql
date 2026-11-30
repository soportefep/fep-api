-- =====================================================================================================================
-- Datos INVENTADOS para los inscritos de un torneo. Torneos de la federación 1 y temporada 2027 (no cambian los
-- listados ni los torneos de jugador anteriores). Ningún nombre, DNI, teléfono, email ni pago es real.
-- =====================================================================================================================

-- 5001: inscripción abierta (cierra el 20/12/2026). 5002: cerrada, con sorteo de previas.
INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año]) VALUES
    (5001, 501, 1, 'Open Inscritos', '2027-01-10', '2027-01-12', '2026-12-20T20:00:00', 'PADEL', 'PAREJAS', 'N', 'N', 'S', 2027),
    (5002, 502, 1, 'Open Sorteado',  '2026-11-10', '2026-11-12', '2026-10-01T20:00:00', 'PADEL', 'PAREJAS', 'N', 'N', 'S', 2027);
GO

-- Inscripciones de 5001: dos masculinas (una sin pareja), una femenina, una de liga y una borrada (pagada por TPV).
-- 900001 y 900005 tienen licencia de 2026 de la federación 13 (abreviatura MAD); 800007 no tiene licencia (federación «-»).
SET IDENTITY_INSERT dbo.SFEP_Inscripciones ON;
INSERT INTO dbo.SFEP_Inscripciones (IdInsc, IdPrueba, Jug1_Licencia, Jug2_Licencia, Aleatorio, Borrado, Categoria, Genero, CatLiga,
    FechaInscripcion, ModFecha, Wilcard_CS, PtPareja, PtJug1, PtJug2,
    Jug1_Nombre, Jug1_Apellido1, Jug1_DNI, Jug1_Telf, Jug1_Email, Jug1_FechaNac,
    Jug2_Nombre, Jug2_Apellido1, Jug2_DNI, Jug2_Telf, Jug2_Email, Jug2_FechaNac,
    idSunpadJug1, SunpadJug1, idSunpadJug2, SunpadJug2, IDTPV, PagoTPV, Coach) VALUES
    (9001, 5001, 900001, 900005, 'AA 01', 'N', 'ABSOLUTO', 'M', NULL, '2026-11-02T10:32:00', NULL, 'N', 150.5, 80, 70.5,
     'Ana', 'Ejemplo', 'X0000001A', '600000001', 'ana@ejemplo.test', '15/03/2010',
     'Óscar', 'Ejemplo', 'X0000005E', '600000005', 'oscar@ejemplo.test', '05/05/1995',
     '123', '345', 'ABC', NULL, NULL, NULL, 900002),
    (9002, 5001, 800007, 0, 'BB02', 'N', 'ABSOLUTO', 'M', NULL, '2026-11-03T09:00:00', NULL, 'S', 90, NULL, NULL,
     'Solo', 'Prueba', NULL, NULL, NULL, NULL,
     NULL, NULL, NULL, NULL, NULL, NULL,
     NULL, '', NULL, NULL, NULL, NULL, 0),
    (9003, 5001, 800008, 800009, 'CC03', 'N', 'ABSOLUTO', 'F', NULL, '2026-11-04T09:00:00', NULL, 'N', 200, 100, 100,
     'Eva', 'Prueba', NULL, NULL, NULL, NULL, 'Lía', 'Ensayo', NULL, NULL, NULL, NULL,
     NULL, NULL, NULL, NULL, NULL, NULL, NULL),
    (9004, 5001, 800010, 800011, 'DD04', 'N', 'Primera Equipos', 'X', 7, '2026-11-05T09:00:00', NULL, 'N', 10, 5, 5,
     'Liga', 'Uno', NULL, NULL, NULL, NULL, 'Liga', 'Dos', NULL, NULL, NULL, NULL,
     NULL, NULL, NULL, NULL, NULL, NULL, NULL),
    (9005, 5001, 800012, 800013, 'EE05 ', 'S', 'ABSOLUTO', 'M', NULL, '2026-11-01T09:00:00', '2026-11-06T12:00:00', 'N', 50, 25, 25,
     'Borrada', 'Uno', NULL, NULL, NULL, NULL, 'Borrada', 'Dos', NULL, NULL, NULL, NULL,
     NULL, NULL, NULL, NULL, 'TPV-PRUEBA-1', '0000', NULL),
    -- 5002: dos inscripciones; el sorteo las pone al revés y con su propio código y wildcard.
    (9011, 5002, 800020, 800021, 'S1', 'N', 'ABSOLUTO', 'M', NULL, '2026-09-01T09:00:00', NULL, 'N', 300, 150, 150,
     'Primera', 'Sorteo', NULL, NULL, NULL, NULL, 'Pareja', 'Uno', NULL, NULL, NULL, NULL,
     NULL, NULL, NULL, NULL, NULL, NULL, NULL),
    (9012, 5002, 800022, 800023, 'S2', 'N', 'ABSOLUTO', 'M', NULL, '2026-09-02T09:00:00', NULL, 'N', 100, 50, 50,
     'Segunda', 'Sorteo', NULL, NULL, NULL, NULL, 'Pareja', 'Dos', NULL, NULL, NULL, NULL,
     NULL, NULL, NULL, NULL, NULL, NULL, NULL);
SET IDENTITY_INSERT dbo.SFEP_Inscripciones OFF;
GO

INSERT INTO dbo.SFEP_Torneos_SorteoPrevias (IdTorneo, Posicion, IdInsc, Genero, Categoria, Wildcard, Aleatorio) VALUES
    (5002, 1, 9012, 'M', 'ABSOLUTO', 'S', 'SORTEO-2'),
    (5002, 2, 9011, 'M', 'ABSOLUTO', 'N', 'SORTEO-1');
GO

-- Tamaños del cuadro de 5002: 2 parejas en la Primera (4 − 1 bye − 1 letra) y 2 en la Previa.
INSERT INTO dbo.SFEP_Torneos_Desglose (IdPrueba, Tipo, Genero, Cat1, Cat1Byes, Cat1Letras, CatPrevia, CatPreviaByes, CatPreviaLetras) VALUES
    (5002, 'ABSOLUTO', 'M', 4, 1, 1, 2, 0, 0);
GO

-- Coach de 9001: 900002 con licencia de técnico tramitada del año del torneo (2027).
UPDATE dbo.SFEP_Licencia SET IdFicha = 2 WHERE IdLicencia = 900002;
INSERT INTO dbo.SFEP_Licencia (IdLicencia, [Año], Tipo, Tramitado, ClubLicencia, ClubNacional, Federacion, IdFicha) VALUES
    (900002, 2027, 'T', 'S', '0280001', NULL, 13, 2);
GO
