namespace FEP.Infrastructure.Datos;

/// <summary>
/// Lectura tolerante de columnas de la BD antigua cuyo tipo real no se conoce (número o fecha guardados como texto, a
/// veces vacíos o con basura). La BD real está en compatibilidad 100 (SQL 2008): no hay <c>TRY_CONVERT</c>, así que se
/// comprueba el texto antes de convertirlo y lo que no es válido sale NULL. Las mismas expresiones que ya usan
/// TorneoCompeticionRepository y CertificadosRepository en producción.
/// </summary>
internal static class SqlTolerante
{
    private static string Texto(string columna) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))";

    /// <summary>Entero (también negativo) de hasta 9 cifras; si no, NULL.</summary>
    public static string Entero(string columna) =>
        $"(CASE WHEN {Texto(columna)} <> '' AND LEN({Texto(columna)}) <= 9 AND ({Texto(columna)} NOT LIKE '%[^0-9]%' OR ({Texto(columna)} LIKE '-_%' AND SUBSTRING({Texto(columna)}, 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, {Texto(columna)}) END)";

    /// <summary>Número con decimales (coma o punto) en decimal(18, 4); si no, NULL.</summary>
    public static string Decimal(string columna)
    {
        var v = $"REPLACE({Texto(columna)}, ',', '.')";
        return $"(CASE WHEN {v} LIKE '%[0-9]%' AND {v} NOT LIKE '%[^0-9.-]%' AND {v} NOT LIKE '%.%.%' AND {v} NOT LIKE '_%-%' AND LEN({v}) <= 18 THEN CONVERT(decimal(18, 4), {v}) END)";
    }

    /// <summary>Fecha (datetime, o texto dd/mm/aaaa como lo guarda la gestión); si no es una fecha, NULL.</summary>
    public static string Fecha(string columna) =>
        $"(CASE WHEN ISDATE(CAST({columna} AS nvarchar(60))) = 1 THEN CONVERT(datetime, {columna}, 103) END)";

    /// <summary>
    /// Sanción de SFEP_Sanciones que inhabilita hoy a nivel nacional: marcada y sin fecha de fin, o con ella sin pasar (ese día
    /// aún cuenta). SFEP solo quita la marca de las terminadas cuando alguien abre su portada (gestion/Index.asp). El nombre de
    /// la columna de la fecha está así en la base. Pide <c>SET DATEFORMAT dmy</c>.
    /// </summary>
    public static string InhabilitacionNacionalVigente(string alias)
    {
        var fin = Fecha($"{alias}.FechaInhabiltaNacional");
        return $"({alias}.InhabilitaNacional = 'S' AND ({fin} IS NULL OR DATEDIFF(day, GETDATE(), {fin}) >= 0))";
    }
}
