-- =====================================================================================================================
-- Esquema de PRUEBAS de licencias (lectura). Reconstrucción con SOLO las columnas que usan Datos_Ficha, Info_Jugador,
-- Jugadores, Precios_Licencias, Tarifas, API_NumFEP_Cat y usuarioRegistrado (docs/api-antigua/licencias.md). Tipos
-- SUPUESTOS. Datos personales y bancarios: solo valores inventados.
-- =====================================================================================================================

ALTER TABLE dbo.SFEP_Fichas ADD
    Email                varchar(200) NULL,
    Domicilio            varchar(300) NULL,
    Localidad            varchar(150) NULL,
    CP                   varchar(10)  NULL,
    Nacionalidad         int          NULL,
    SegundaNacionalidad  int          NULL,
    Discapacitado        char(1)      NULL,
    Foto                 char(1)      NULL,
    NumSIP               varchar(30)  NULL,
    IBAN                 varchar(10)  NULL,
    Banco                varchar(10)  NULL,
    Oficina              varchar(10)  NULL,
    DC                   varchar(5)   NULL,
    Cuenta               varchar(20)  NULL;
GO

-- Club original (lo rellenaba Ficha.asp al consultar: la fachada no escribe), precio, autorización de torneo y fin de
-- la licencia semanal.
ALTER TABLE dbo.SFEP_Licencia ADD
    ClubLicenciaOriginal  char(7)       NULL,
    Precio                decimal(10, 2) NULL,
    TorneoAut             varchar(20)   NULL,
    FechaFinLicencia1     datetime      NULL;
GO

-- Tarifas de licencia por federación y año (Tipo J jugador, T técnico, A árbitro).
CREATE TABLE dbo.SFEP_TarifasLicencia (
    IdTarifa      int           NOT NULL IDENTITY(1, 1) CONSTRAINT PK_SFEP_TarifasLicencia PRIMARY KEY,
    IdFederacion  int           NOT NULL,
    Ano           varchar(4)    NULL,
    Texto         varchar(200)  NULL,
    Tipo          char(1)       NULL,
    AnoInicial    int           NULL,
    AnoFinal      int           NULL,
    Precio        decimal(10, 2) NULL
);
GO
