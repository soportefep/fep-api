-- =====================================================================================================================
-- Esquema de PRUEBAS de los certificados de participación de los torneos por equipos (CertificadosRepository).
-- El ASP (Camp_Equipos_Certificado_Acceso.asp, Camp_Equipos_Integrantes.asp) usa IdTJ como número del jugador inscrito
-- y FechaAceptacion (vacía hasta firmar las autorizaciones en Camp_Equipos_Firmar_Acceso.asp). Aquí IdTJ es la misma
-- identidad Id de la tabla de pruebas. SUPUESTO: FechaAceptacion datetime.
-- =====================================================================================================================

ALTER TABLE dbo.SFEP_Inscripciones_Equipos_Jugadores ADD IdTJ AS Id, FechaAceptacion datetime NULL;
GO

-- Parejas (SFEP_Inscripciones): Aceptar_Clausulas.asp guarda la respuesta de cada jugador a las cláusulas (LOPD, que solo
-- admite «S», cesión de imágenes y COVID). Firmado = AceptaLOPDJugN = 'S'. SUPUESTO: char(1).
ALTER TABLE dbo.SFEP_Inscripciones ADD
    AceptaLOPDJug1 char(1) NULL, AceptaFotosJug1 char(1) NULL,
    AceptaLOPDJug2 char(1) NULL, AceptaFotosJug2 char(1) NULL;
GO

-- Firma de las autorizaciones de los equipos (Camp_Equipos_Firmar.asp): LOPD («S»), cesión de imágenes (S/N) y, en
-- menores, nombre y DNI del padre, la madre o el tutor. SUPUESTO: tipos como los maxlength del formulario del ASP.
ALTER TABLE dbo.SFEP_Inscripciones_Equipos_Jugadores ADD
    AceptaLOPDJug char(1) NULL, AceptaFotosJug char(1) NULL, AceptaTutor varchar(50) NULL, AceptaDNITutor varchar(20) NULL;
GO

-- «Solicita tu clave» (Licencias_SolicitaClave.asp) busca la ficha por la licencia de jugador, técnico o árbitro.
-- El buscador de licencias (097-licencias-buscador.sql) ya la añade: solo si falta (dos ADD de la misma columna
-- impedían crear la BD de pruebas y fallaban todos los tests de FEP.Infrastructure en la CI).
IF COL_LENGTH('dbo.SFEP_Fichas', 'LicenciaTecnico') IS NULL
    ALTER TABLE dbo.SFEP_Fichas ADD LicenciaTecnico int NULL;
GO

-- Eliminar la inscripción de una pareja desde la web (Camp_Parejas_ModInscripcionOK.asp escribía ModQuien = 48).
ALTER TABLE dbo.SFEP_Inscripciones ADD ModQuien int NULL;
GO
