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
