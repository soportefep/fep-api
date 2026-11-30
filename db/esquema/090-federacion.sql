-- =====================================================================================================================
-- Esquema de PRUEBAS de Federación: ficha y estadísticas de una federación (Datos_Federacion.asp;
-- docs/web-antigua/federacion.md, sección 3). Completa SFEP_Federaciones (005) y SFEP_Fichas (010).
-- =====================================================================================================================

ALTER TABLE dbo.SFEP_Federaciones ADD
    Presidente  varchar(200) NULL,
    Direccion   varchar(300) NULL,
    CP          varchar(10)  NULL,
    Localidad   varchar(150) NULL,
    Telefono1   varchar(30)  NULL,
    Telefono2   varchar(30)  NULL,
    Email       varchar(200) NULL;
GO

-- SUPUESTO: Comunidad entera (se compara con SFEP_Federaciones.Comunidad); ArbitroHabilitadoFEP 'S'/'N'.
ALTER TABLE dbo.SFEP_Fichas ADD
    Comunidad             int     NULL,
    ArbitroHabilitadoFEP  char(1) NULL;
GO

-- Licencias de jugador de años cerrados (la web pinta la evolución). SUPUESTO: las tres columnas enteras.
CREATE TABLE dbo.SFEP_Web_Historial (
    [Año]       int NOT NULL,
    Federacion  int NOT NULL,
    Licencia    int NULL
);
GO
