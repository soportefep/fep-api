using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Origen: ProximosPartidos.asp de la API antigua (ver docs/api-antigua/competicion-cuadros.md). Mismas uniones y filtros
/// con parámetros (el ASP concatenaba la fecha como texto, dependiente de la configuración regional); el club del torneo
/// y la pareja contraria, que el ASP consultaba por fila, con OUTER APPLY. El ASP no ordenaba: aquí, por día.
/// </summary>
internal sealed class PartidosJugadorRepository(IDbConnectionFactory conexiones) : IPartidosJugadorRepository
{
    private static string Consulta(string pareja) => $"""
        SELECT CAST(t.IdPrueba AS int) AS IdPrueba, t.Torneo, h.Dia, CAST(h.Lugar AS nvarchar(300)) AS Lugar,
               CAST(h.Pista AS nvarchar(100)) AS Pista, cl.Club AS ClubTorneo, h.Cuadro, CAST(h.Nivel AS int) AS Nivel,
               CAST(h.Avance AS int) AS Avance,
               op.Jug1_Nombre AS OponenteJug1Nombre, op.Jug1_Apellido1 AS OponenteJug1Apellido1,
               op.Jug2_Nombre AS OponenteJug2Nombre, op.Jug2_Apellido1 AS OponenteJug2Apellido1,
               CAST(CASE WHEN op.IdInsc IS NULL THEN 0 ELSE 1 END AS bit) AS HayOponente
        FROM (SELECT DISTINCT h.Id, j.IdInsc
              FROM SFEP_Torneos_Jugadores AS j
              INNER JOIN SFEP_Torneos_Horarios AS h ON j.IdInsc = h.{pareja}
              INNER JOIN SFEP_Torneos AS t ON h.IdPrueba = t.IdPrueba
              WHERE t.TipoTorneo = 'PAREJAS' AND h.Dia > @Desde AND h.Visible = 'S' AND j.IdFicha = @IdFicha AND h.{pareja} > 0) AS x
        INNER JOIN SFEP_Torneos_Horarios AS h ON h.Id = x.Id
        INNER JOIN SFEP_Torneos AS t ON h.IdPrueba = t.IdPrueba
        OUTER APPLY (SELECT TOP (1) c.Club FROM SFEP_Clubes AS c WHERE c.IdClub = t.Club) AS cl
        -- La pareja contraria: la otra inscripción del partido (si la propia es la pareja 1, la 2; si no, la 1).
        OUTER APPLY (SELECT TOP (1) i.IdInsc, i.Jug1_Nombre, i.Jug1_Apellido1, i.Jug2_Nombre, i.Jug2_Apellido1
                     FROM SFEP_Inscripciones AS i
                     WHERE i.IdInsc = CASE WHEN x.IdInsc = h.Pareja1 THEN h.Pareja2 ELSE h.Pareja1 END) AS op
        ORDER BY h.Dia, t.IdPrueba, h.Id;
        """;

    public async Task<(IReadOnlyList<PartidoJugadorFila> ComoPareja2, IReadOnlyList<PartidoJugadorFila> ComoPareja1)> PartidosAsync(
        int idFicha, DateTime desde, CancellationToken ct)
    {
        var sql = Consulta("Pareja2") + "\n" + Consulta("Pareja1");
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { IdFicha = idFicha, Desde = desde }, cancellationToken: ct)).ConfigureAwait(false);
        var comoPareja2 = (await lector.ReadAsync<FilaPartido>().ConfigureAwait(false)).Select(f => f.ARecord()).ToList();
        var comoPareja1 = (await lector.ReadAsync<FilaPartido>().ConfigureAwait(false)).Select(f => f.ARecord()).ToList();
        return (comoPareja2, comoPareja1);
    }

    private sealed class FilaPartido
    {
        public int IdPrueba { get; set; }
        public string? Torneo { get; set; }
        public DateTime? Dia { get; set; }
        public string? Lugar { get; set; }
        public string? Pista { get; set; }
        public string? ClubTorneo { get; set; }
        public string? Cuadro { get; set; }
        public int? Nivel { get; set; }
        public int? Avance { get; set; }
        public string? OponenteJug1Nombre { get; set; }
        public string? OponenteJug1Apellido1 { get; set; }
        public string? OponenteJug2Nombre { get; set; }
        public string? OponenteJug2Apellido1 { get; set; }
        public bool HayOponente { get; set; }

        public PartidoJugadorFila ARecord() => new(
            IdPrueba, Torneo, Dia, Lugar, Pista, ClubTorneo, Cuadro, Nivel, Avance,
            OponenteJug1Nombre, OponenteJug1Apellido1, OponenteJug2Nombre, OponenteJug2Apellido1, HayOponente);
    }
}
