-- =====================================================================================================================
-- Esquema de PRUEBAS del listado de campeonatos como Campeonatos.asp: fuera los torneos de empresas, del programa Impulso
-- y los ligados al FIP, y el circuito (SILLA = silla de ruedas). Tipos SUPUESTOS.
-- =====================================================================================================================

ALTER TABLE dbo.SFEP_Torneos ADD
    Empresas        char(1)     NULL CONSTRAINT DF_SFEP_Torneos_Empresas DEFAULT 'N',
    ProgramaImpulso char(1)     NULL CONSTRAINT DF_SFEP_Torneos_ProgramaImpulso DEFAULT 'N',
    TorneoLigadoFEP int         NULL CONSTRAINT DF_SFEP_Torneos_TorneoLigadoFEP DEFAULT 0,
    Circuito        varchar(20) NULL;
GO

-- Marcadores on-line (ArbitrajeCtoFep.asp?Id=<Aleatorio>) y vídeo del torneo que se guarda en la gestión (Torneos_Video.asp).
CREATE TABLE dbo.SFEP_Torneos_Arbitraje (
    IdArbitraje int          NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_Torneos_Arbitraje PRIMARY KEY,
    IdPrueba    int          NOT NULL,
    IdPartido   int          NULL,
    Aleatorio   varchar(50)  NULL,
    Visible     char(1)      NOT NULL CONSTRAINT DF_SFEP_Torneos_Arbitraje_Visible DEFAULT 'S',
    Borrado     char(1)      NOT NULL CONSTRAINT DF_SFEP_Torneos_Arbitraje_Borrado DEFAULT 'N'
);
GO

ALTER TABLE dbo.SFEP_Torneos ADD VisibleVideo char(1) NULL, Youtube nvarchar(max) NULL;
GO
