-- =====================================================================================================================
-- Responsable del club para los torneos por equipos (Mi Club). PARA SISTEMAS: ejecutar en la BD real.
--
-- Qué hace: añade a SFEP_Clubes cinco columnas vacías (nombre, apellidos, DNI, teléfono y email del responsable). No cambia
-- ningún dato existente ni afecta a la web actual ni a la gestión: sus INSERT nombran sus columnas y sus lecturas usan
-- SELECT * leyendo por nombre.
-- La API ya está preparada: sin las columnas, Mi Club enseña «pendiente de activar» y no deja guardar el responsable;
-- con ellas, el club lo rellena y se usa para su preinscripción en los torneos por equipos. La API las detecta sola
-- (como mucho 10 minutos después); no hace falta reiniciarla.
-- Se puede ejecutar dos veces sin error.
-- =====================================================================================================================

IF COL_LENGTH('dbo.SFEP_Clubes', 'RespNombre') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD RespNombre nvarchar(100) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'RespApellidos') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD RespApellidos nvarchar(150) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'RespDni') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD RespDni nvarchar(15) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'RespTelefono') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD RespTelefono nvarchar(30) NULL;
GO
IF COL_LENGTH('dbo.SFEP_Clubes', 'RespEmail') IS NULL
    ALTER TABLE dbo.SFEP_Clubes ADD RespEmail nvarchar(150) NULL;
GO

-- Comprobación: tienen que salir las cinco.
SELECT c.name, TYPE_NAME(c.system_type_id) AS tipo, c.max_length
FROM sys.columns AS c
WHERE c.object_id = OBJECT_ID(N'dbo.SFEP_Clubes') AND c.name LIKE N'Resp%';
GO
