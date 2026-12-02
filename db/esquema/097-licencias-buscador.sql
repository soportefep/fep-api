-- =====================================================================================================================
-- Esquema de PRUEBAS del buscador de licencias de la web (Licencias_Buscar.asp). Completa SFEP_Fichas con las
-- licencias de técnico y de silla de ruedas, y la vista del último año de silla.
-- =====================================================================================================================

ALTER TABLE dbo.SFEP_Fichas ADD
    LicenciaTecnico  int  NULL,
    LicenciaSilla    int  NULL;
GO

-- Último año con licencia de silla de cada persona. En la BD real es una vista que Licencias_Buscar.asp une con
-- SFEP_Licencia por (LicenciaSilla, Ano, Tipo). SUPUESTO: como JugadorUltimoAno, con la licencia de tipo 'S'.
CREATE VIEW dbo.SillaUltimoAno AS
    SELECT l.IdLicencia AS LicenciaSilla, MAX(l.[Año]) AS Ano, l.Tipo
    FROM dbo.SFEP_Licencia AS l
    WHERE l.Tipo = 'S'
    GROUP BY l.IdLicencia, l.Tipo;
GO
