-- =====================================================================================================================
-- Tarifas de la licencia de jugador de La Rioja (federación 19) para 2027. PARA SISTEMAS: ejecutar en la BD real ANTES
-- del 1 de enero de 2027.
--
-- Precios: los de 2023 (tarifas 891, 893 y 894). Los años de nacimiento se adelantan cuatro para que cada precio siga
-- siendo para las mismas edades que en 2023:
--
--                     2023            2027            Precio
--   SENIOR            1930 - 2005     1930 - 2009     46 EUR   (18 años o más en la temporada)
--   CADETE-JUNIOR     2006 - 2009     2010 - 2013     35 EUR   (de 14 a 17)
--   ALEVIN-BENJAMIN   2010 - 2023     2014 - 2027     29 EUR   (13 o menos)
--
-- La web solo enseña y cobra las tarifas de la temporada exacta: sin estas filas, el alta y la renovación de La Rioja
-- avisan de que el precio está pendiente y no dejan pagar. No cambia ninguna fila existente.
-- =====================================================================================================================

-- 1) Las que ya haya de 2027. Tiene que salir vacío; si sale algo, el paso 2 no añade nada: revisarlas antes.
SELECT IdTarifa, IdFederacion, Ano, Texto, Tipo, AnoInicial, AnoFinal, Precio, Discapacitado
FROM dbo.SFEP_TarifasLicencia
WHERE IdFederacion = 19 AND Ano = '2027' AND Tipo = 'J';

-- 2) Las de 2027. Se puede ejecutar dos veces sin duplicarlas.
IF NOT EXISTS (SELECT 1 FROM dbo.SFEP_TarifasLicencia WHERE IdFederacion = 19 AND Ano = '2027' AND Tipo = 'J')
    INSERT INTO dbo.SFEP_TarifasLicencia (IdFederacion, Ano, Texto, Tipo, AnoInicial, AnoFinal, Precio, Discapacitado)
    VALUES (19, '2027', 'SENIOR',          'J', 1930, 2009, 46, 'N'),
           (19, '2027', 'CADETE-JUNIOR',   'J', 2010, 2013, 35, 'N'),
           (19, '2027', 'ALEVIN-BENJAMIN', 'J', 2014, 2027, 29, 'N');

-- 3) Comprobación: tienen que salir las tres.
SELECT IdTarifa, IdFederacion, Ano, Texto, Tipo, AnoInicial, AnoFinal, Precio, Discapacitado
FROM dbo.SFEP_TarifasLicencia
WHERE IdFederacion = 19 AND Ano = '2027' AND Tipo = 'J'
ORDER BY AnoInicial;

-- Para deshacerlo (solo si hiciera falta):
-- DELETE FROM dbo.SFEP_TarifasLicencia WHERE IdFederacion = 19 AND Ano = '2027' AND Tipo = 'J';
