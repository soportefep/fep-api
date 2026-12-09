using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Certificados de participación de los torneos por equipos. Origen: Camp_Equipos_Certificado_Acceso.asp y
/// gestion/Certificado_Torneo_Equipos_PDF.asp (jugador, su DNI y licencia, el torneo, su temporada y fechas y el club
/// organizador con su localidad). Lectura tolerante (números y fechas sin TRY_CONVERT: la BD está en compatibilidad 100)
/// y todo con parámetros.
/// </summary>
internal sealed class CertificadosRepository(IDbConnectionFactory conexiones) : ICertificadosRepository
{
    private static string Entero(string columna) =>
        $"(CASE WHEN LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) <= 9 AND LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) NOT LIKE '%[^0-9]%' THEN CONVERT(int, LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) END)";

    private static string Fecha(string columna) =>
        $"(CASE WHEN ISDATE(CAST({columna} AS nvarchar(60))) = 1 THEN CONVERT(datetime, {columna}, 103) END)";

    public async Task<JugadorCertificadoFila?> JugadorAsync(int id, CancellationToken ct)
    {
        var sql = $"""
            SELECT TOP (1) {Entero("j.IdTJ")} AS Id, {Entero("j.NumLicencia")} AS Licencia,
                   CAST(j.Nombre AS nvarchar(200)) AS Nombre, CAST(j.Apellido1 AS nvarchar(200)) AS Apellido1,
                   CAST(j.Apellido2 AS nvarchar(200)) AS Apellido2, CAST(j.DNI AS nvarchar(40)) AS Dni,
                   CAST(CASE WHEN j.FechaAceptacion IS NULL OR LTRIM(RTRIM(CAST(j.FechaAceptacion AS nvarchar(60)))) = N'' THEN 0 ELSE 1 END AS bit) AS Aceptado,
                   {Entero("t.IdPrueba")} AS IdTorneo, CAST(t.Torneo AS nvarchar(400)) AS Torneo, {Entero("t.[Año]")} AS Anio,
                   {Fecha("t.FechaInicio")} AS FechaInicio, {Fecha("t.FechaFin")} AS FechaFin, {Fecha("t.FechaInscripcion")} AS FinInscripcion,
                   c.Club, c.Localidad
            FROM SFEP_Inscripciones_Equipos_Jugadores AS j
            INNER JOIN SFEP_Inscripciones_Equipos AS e ON e.IdEquipo = j.IdEquipo
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
            OUTER APPLY (SELECT TOP (1) CAST(cl.Club AS nvarchar(400)) AS Club, CAST(cl.Localidad AS nvarchar(200)) AS Localidad
                         FROM SFEP_Clubes AS cl WHERE cl.IdClub = t.Club) AS c
            WHERE j.IdTJ = @Id AND j.Borrado = 'N' AND e.Borrado = 'N' AND t.Borrado = 'N';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<Fila>(new CommandDefinition(sql, new { Id = id }, cancellationToken: ct)).ConfigureAwait(false);
        return f is not { Id: { } idTj, IdTorneo: { } idTorneo } ? null : new JugadorCertificadoFila(
            idTj, f.Licencia, f.Nombre, f.Apellido1, f.Apellido2, f.Dni, f.Aceptado, idTorneo, f.Torneo, f.Anio,
            f.FechaInicio, f.FechaFin, f.FinInscripcion, f.Club, f.Localidad);
    }

    public async Task<bool> ClaveCorrectaAsync(int licencia, string clave, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await ClavePersonal.CorrectaAsync(conexion, licencia, clave, ct).ConfigureAwait(false);
    }

    private sealed class Fila
    {
        public int? Id { get; set; }
        public int? Licencia { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? Dni { get; set; }
        public bool Aceptado { get; set; }
        public int? IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public int? Anio { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public DateTime? FinInscripcion { get; set; }
        public string? Club { get; set; }
        public string? Localidad { get; set; }
    }
}
