-- =====================================================================================================================
-- Datos INVENTADOS para licencias (lectura): fichas 900101–900104 con licencias del año 2030 (para no cambiar los
-- recuentos de 2026 de pruebas anteriores) y tarifas de la federación 1 para 2030. Ningún nombre, DNI, teléfono, email,
-- tarjeta sanitaria ni cuenta bancaria es real.
-- =====================================================================================================================

INSERT INTO dbo.SFEP_Fichas (LicenciaJugador, Nombre, Apellido1, Apellido2, NombreCompleto, Genero, FechaNac, DNI, Provincia, NumTerritorial,
                             Email, Movil, Domicilio, Localidad, CP, Nacionalidad, SegundaNacionalidad, Discapacitado, Foto, NumSIP,
                             IBAN, Banco, Oficina, DC, Cuenta) VALUES
    (900101, 'Lucía ', 'Licencia', 'Prueba', 'Lucía Licencia Prueba', 'F', '20/02/2012', 'X0000101A', 28, '50101',
     'lucia@ejemplo.test', '600000101', 'C/ Falsa & 1', 'Madrid', '28001', 1, NULL, 'S', 'S', 'SIP-PRUEBA',
     'ES00', '0000', '0000', '00', '0000000000'),
    (900102, 'Topacio', 'Ensayo', NULL, 'Topacio Ensayo', 'M', '01/06/1990', 'X0000102B', 28, NULL,
     NULL, NULL, NULL, NULL, NULL, 1, 2, 'N', 'N', NULL,
     NULL, NULL, NULL, NULL, NULL),
    (900103, 'Sin', 'Licencia', 'Año', 'Sin Licencia Año', 'M', '10/10/2000', 'X0000103C', 8, '50103',
     NULL, NULL, NULL, NULL, NULL, 1, NULL, NULL, NULL, NULL,
     NULL, NULL, NULL, NULL, NULL),
    (900104, 'Otra', 'Provincia', NULL, 'Otra Provincia', 'F', '05/05/1980', NULL, 99, NULL,   -- provincia inexistente
     NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL,
     NULL, NULL, NULL, NULL, NULL);
GO

-- 900101: jugadora de 2030 de la federación 14 (tarjeta SIP), club nacional distinto. 900102: semanal, sin tramitar,
-- federación 1, club nacional inexistente. 900103: licencia de 2029 (no del año). 900104: 2030 pero provincia inexistente.
INSERT INTO dbo.SFEP_Licencia (IdLicencia, [Año], Tipo, Tramitado, ClubLicencia, ClubNacional, Federacion, ClubLicenciaOriginal, Precio, TorneoAut, FechaFinLicencia1) VALUES
    (900101, 2030, 'J', 'S', '0280001', '0280002', 14, NULL, 45.50, NULL, NULL),
    (900102, 2030, 'J', 'N', '0280002', '9999999', 1, '0280001', 20, 'AUT', '2030-03-15'),
    (900103, 2029, 'J', 'S', '0280001', NULL, 1, NULL, 30, NULL, NULL),
    (900104, 2030, 'J', 'S', '0280001', NULL, 1, NULL, 30, NULL, NULL);
GO

-- Rankings de 900101: uno visible con posición y puntos ≥ 1000, uno oculto y uno de suma (no salen).
INSERT INTO dbo.SFEP_Ranking_Tipos (TipoRanking, IdFederacion, Ranking, Visible, Borrado, SumaDeRankings) VALUES
    (8101, 14, 'Ranking Licencias Prueba', 'S', 'N', 'N'),
    (8102, 14, 'Ranking Oculto', 'N', 'N', 'N'),
    (8103, 14, 'Ranking Suma', 'S', 'N', 'S');
GO

INSERT INTO dbo.SFEP_RankingFinal (IdFederacion, TipoRanking, NumLicencia, Posicion, Puntos) VALUES
    (14, 8101, 900101, 1234, 1230.5),
    (14, 8102, 900101, 1, 10),
    (14, 8103, 900101, 2, 20);
GO

-- Tarifas de la federación 1 en 2030: dos de jugador (desordenadas por año), una de técnico, una de árbitro y una con
-- un tipo desconocido (en Tarifas repite el tipo anterior).
INSERT INTO dbo.SFEP_TarifasLicencia (IdFederacion, Ano, Texto, Tipo, AnoInicial, AnoFinal, Precio) VALUES
    (1, '2030', 'Licencia menor 1/2', 'J', 2012, 2030, 20),
    (1, '2030', 'Licencia adulto', 'J', 1900, 2011, 45.5),
    (1, '2030', 'Técnico', 'T', 1900, 2012, 60),
    (1, '2030', 'Otra', 'x', 1900, 2030, 5),
    (1, '2030', 'Árbitro', 'A', 1900, 2012, 30);
GO
