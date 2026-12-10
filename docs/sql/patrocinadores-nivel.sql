-- =====================================================================================================================
-- Patrocinadores por niveles (portada nueva). PARA SISTEMAS: ejecutar en la BD real, en este orden.
--
-- Qué hace: añade a SFEP_Patrocinadores la columna Nivel (vacía en todas las filas). No cambia ningún dato existente ni
-- afecta a la web actual: todos sus INSERT nombran sus columnas y sus lecturas usan SELECT * leyendo por nombre.
-- La API ya está preparada: sin la columna, devuelve "nivel": null; con ella, el nivel de cada patrocinador.
--
--   1 = principal     (franja «Patrocinadores principales»)
--   2 = patrocinador  (franja «Patrocinadores»)
--   3 = homologado    (franja «Productos homologados»)
--   NULL = sin indicar (la web lo trata como 2)
-- =====================================================================================================================

-- 1) Columna nueva. Se puede ejecutar dos veces sin error.
IF COL_LENGTH('dbo.SFEP_Patrocinadores', 'Nivel') IS NULL
    ALTER TABLE dbo.SFEP_Patrocinadores ADD Nivel tinyint NULL;
GO

-- 2) Patrocinadores que ve hoy la portada (los de la FEP, visibles y no borrados), para decidir el nivel de cada uno.
SELECT IdPatrocinador, Patrocinador, Tipo, Orden, Logo, Link
FROM dbo.SFEP_Patrocinadores
WHERE Borrado = 'N' AND Ver = 'S' AND Federacion = 0
ORDER BY Orden, IdPatrocinador;
GO

-- 3) Niveles. PLANTILLA con el reparto de la maqueta de la portada: comprobar los Id con la consulta 2 y ajustar antes
--    de ejecutar. Lo que quede sin nivel sale en «Patrocinadores».
-- UPDATE dbo.SFEP_Patrocinadores SET Nivel = 1 WHERE IdPatrocinador IN (/* HEAD, Bullpadel, Babolat, Padel Pro Shop, CSD */);
-- UPDATE dbo.SFEP_Patrocinadores SET Nivel = 2 WHERE IdPatrocinador IN (/* CUPRA, Iberdrola, Rafa Nadal Academy, Padel Galis, JOMA, SIUX, Halcón Viajes, TacticBo, BVMPRS */);
-- UPDATE dbo.SFEP_Patrocinadores SET Nivel = 3 WHERE IdPatrocinador IN (/* Realturf, FieldTurf, NATURF */);

-- Para deshacerlo (solo si hiciera falta): ALTER TABLE dbo.SFEP_Patrocinadores DROP COLUMN Nivel;
