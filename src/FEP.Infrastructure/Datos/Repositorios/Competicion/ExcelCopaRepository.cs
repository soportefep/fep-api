using Dapper;
using FEP.Application.Competicion;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Excel de posibles clasificados de la Copa. Origen: Camp_Equipos_Copa_Mandar.asp (la clave <c>CodigoAcceso</c> de la
/// federación en <c>SFEP_TorneosEquipos_Acesso</c>) y Camp_Equipos.asp (el enlace, con el circuito COPA1). Solo lee: el
/// Excel no se anota en la base de datos (el ASP lo ponía en <c>Resguardo1</c>, que es el justificante de la preinscripción).
/// Lectura tolerante (sin TRY_CONVERT: la BD está en compatibilidad 100) y todo con parámetros.
/// </summary>
internal sealed class ExcelCopaRepository(IDbConnectionFactory conexiones) : IExcelCopaRepository
{
    private static string Txt(string columna, int largo) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar({largo}))))";

    public async Task<ExcelCopaTorneoFila?> TorneoAsync(int idTorneo, CancellationToken ct)
    {
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            SELECT CAST(t.Torneo AS nvarchar(400)) AS Torneo, CAST(t.Visible AS nvarchar(10)) AS Visible,
                   {Fecha("t.FechaInscripcion")} AS FinInscripcion,
                   CAST(CASE WHEN t.IdPrueba IN ({TorneosCopa.Numeros}) OR {Txt("t.Circuito", 60)} IN (N'COPA', N'COPA1') THEN 1 ELSE 0 END AS bit) AS Copa
            FROM SFEP_Torneos AS t
            WHERE t.IdPrueba = @Id AND t.Borrado = 'N';

            SELECT a.IdAcceso, {Entero("a.IdFederacion")} AS IdFederacion, {Txt("f.Federacion", 200)} AS Federacion,
                   {Txt("a.CodigoAcceso", 100)} AS Clave, {Txt("a.Email", 200)} AS Email
            FROM SFEP_TorneosEquipos_Acesso AS a
            LEFT JOIN SFEP_Federaciones AS f ON f.IdFederacion = {Entero("a.IdFederacion")}
            WHERE a.IdPrueba = @Id AND a.Borrado = 'N' AND {Entero("a.IdFederacion")} > 0;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
        var t = (await lector.ReadAsync<FilaTorneo>().ConfigureAwait(false)).FirstOrDefault();
        var accesos = (await lector.ReadAsync<FilaAcceso>().ConfigureAwait(false))
            .Select(a => new ExcelCopaAccesoFila(a.IdAcceso, a.IdFederacion, a.Federacion, a.Clave, a.Email)).ToList();
        return t is null ? null : new(t.Torneo, t.Visible, t.FinInscripcion, t.Copa, accesos);
    }

    private sealed record FilaTorneo(string? Torneo, string? Visible, DateTime? FinInscripcion, bool Copa);

    private sealed record FilaAcceso(int IdAcceso, int IdFederacion, string? Federacion, string? Clave, string? Email);
}
