-- La ficha de las licencias de jugador/a que salen en los rankings. En la base real IdFicha es la primera columna de la
-- clave de SFEP_Licencia (PK_SFEP_LicenciaJugador: IdFicha, Año, IdLicencia, Tipo) y nunca está vacía; aquí se crearon
-- antes de que existiera la columna. La clasificación une la licencia también por ella, para usar el índice.
UPDATE l SET IdFicha = f.IdFicha
FROM dbo.SFEP_Licencia AS l INNER JOIN dbo.SFEP_Fichas AS f ON f.LicenciaJugador = l.IdLicencia
WHERE l.Tipo = 'J' AND l.IdFicha IS NULL AND l.IdLicencia IN (900001, 900004, 900005);
GO
