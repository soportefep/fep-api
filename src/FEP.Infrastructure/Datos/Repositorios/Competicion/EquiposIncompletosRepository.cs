using Dapper;
using FEP.Application.Competicion;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Equipos que no llegan al mínimo de jugadores/as al cierre de la inscripción (<see cref="CancelacionEquiposIncompletos"/>).
/// Lectura tolerante (sin TRY_CONVERT: la BD está en compatibilidad 100) y con parámetros.
/// </summary>
internal sealed class EquiposIncompletosRepository(IDbConnectionFactory conexiones) : IEquiposIncompletosRepository
{
    private static string Texto(string columna, int largo) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar({largo}))))";

    public async Task<IReadOnlyList<EquipoIncompletoFila>> IncompletosAsync(DateTime desde, DateTime hasta, CancellationToken ct)
    {
        // Primero los torneos que cerraron en el intervalo (pocos), después sus equipos con los jugadores/as que tienen y el
        // mínimo del desglose de su género (en menores hay una fila por categoría: vale el mayor, como al crear el equipo).
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            WITH torneos AS (
                SELECT t.IdPrueba, CAST(t.Torneo AS nvarchar(400)) AS Torneo, CAST(t.ClaseEquipos AS nvarchar(100)) AS ClaseEquipos,
                       {Fecha("t.FechaInscripcion")} AS FinInscripcion
                FROM SFEP_Torneos AS t
                WHERE t.Borrado = 'N'
            ),
            equipos AS (
                SELECT e.IdEquipo AS Id, t.IdPrueba AS IdTorneo, t.Torneo, t.FinInscripcion, CAST(e.Genero AS nvarchar(10)) AS Genero,
                       CAST(e.NombreEquipo AS nvarchar(200)) AS NombreEquipo, CAST(c.Club AS nvarchar(300)) AS Club,
                       CAST(fe.Federacion AS nvarchar(200)) AS Federacion, {Entero("e.NumEquipo")} AS NumEquipo, t.ClaseEquipos,
                       (SELECT COUNT(*) FROM SFEP_Inscripciones_Equipos_Jugadores AS j
                        WHERE j.IdEquipo = e.IdEquipo AND j.Borrado = 'N') AS Jugadores,
                       (SELECT MAX({Entero("d.NumJugMin")}) FROM SFEP_Torneos_Desglose AS d
                        WHERE d.IdPrueba = e.IdPrueba AND d.Borrado = 'N' AND d.Visible = 'S'
                          AND {Texto("d.Genero", 10)} = {Texto("e.Genero", 10)}) AS Minimo,
                       CAST(e.Email AS nvarchar(300)) AS Email,
                       (SELECT TOP (1) CAST(a.Email AS nvarchar(300)) FROM SFEP_TorneosEquipos_Acesso AS a
                        WHERE a.IdPrueba = e.IdPrueba AND a.Borrado = 'N' AND {Texto("a.DNI", 30)} = {Texto("e.Quien", 30)}) AS EmailResponsable
                FROM torneos AS t
                INNER JOIN SFEP_Inscripciones_Equipos AS e ON e.IdPrueba = t.IdPrueba
                LEFT JOIN SFEP_Clubes AS c ON c.IdClub = e.Equipo
                LEFT JOIN SFEP_Federaciones AS fe ON fe.IdFederacion = {Entero("e.Equipo")}
                WHERE t.FinInscripcion >= @Desde AND t.FinInscripcion < @Hasta AND e.Borrado = 'N'
            )
            SELECT Id, IdTorneo, Torneo, FinInscripcion, Genero, NombreEquipo, Club, Federacion, NumEquipo, ClaseEquipos,
                   Jugadores, Minimo, Email, EmailResponsable
            FROM equipos
            WHERE Minimo > 0 AND Jugadores < Minimo
            ORDER BY IdTorneo, Id;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<Fila>(
            new CommandDefinition(sql, new { Desde = desde, Hasta = hasta }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new EquipoIncompletoFila(
            f.Id, f.IdTorneo, f.Torneo, f.FinInscripcion, f.Genero, f.NombreEquipo, f.Club, f.Federacion, f.NumEquipo, f.ClaseEquipos,
            f.Jugadores, f.Minimo ?? 0, f.Email, f.EmailResponsable))];
    }

    private sealed class Fila
    {
        public int Id { get; set; }
        public int IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public DateTime? FinInscripcion { get; set; }
        public string? Genero { get; set; }
        public string? NombreEquipo { get; set; }
        public string? Club { get; set; }
        public string? Federacion { get; set; }
        public int? NumEquipo { get; set; }
        public string? ClaseEquipos { get; set; }
        public int Jugadores { get; set; }
        public int? Minimo { get; set; }
        public string? Email { get; set; }
        public string? EmailResponsable { get; set; }
    }
}
