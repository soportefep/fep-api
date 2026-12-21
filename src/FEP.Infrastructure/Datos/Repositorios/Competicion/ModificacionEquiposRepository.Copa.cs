using System.Data.Common;
using System.Globalization;
using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Copa. Origen: Camp_Equipos_Copa_Nuevo.asp (los clubes renovados de la comunidad de la federación) y
/// Camp_Equipos_Copa_Intro1.asp / Intro1b.asp (club, categoría en <c>PuntosInicio</c>, nombre y federación en <c>Grupo2</c>) y
/// Intro5.asp (<c>Aceptado = 'S'</c>). Aquí todo se guarda de una vez al final; el ASP insertaba el equipo en el primer paso.
/// </summary>
internal sealed partial class ModificacionEquiposRepository
{
    public async Task<IReadOnlyList<ClubCopaFila>> ClubesCopaAsync(int comunidad, CancellationToken ct)
    {
        var sql = $"""
            SELECT {Texto("c.IdClub", 20)} AS IdClub, {Texto("c.Club", 300)} AS Club
            FROM SFEP_Clubes AS c
            WHERE c.Renovado = 'S' AND c.Comunidad = @Comunidad AND COALESCE({Texto("c.Independiente", 1)}, N'N') <> N'S'   -- «Independiente» no es un club
            ORDER BY {Texto("c.Club", 300)};
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaClubCopa>(new CommandDefinition(sql, new { Comunidad = comunidad }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Where(f => !string.IsNullOrWhiteSpace(f.IdClub)).Select(f => new ClubCopaFila(f.IdClub!, f.Club))];
    }

    /// <summary>Copa: el club, la federación, la categoría y el nombre del equipo, ya aceptado. Fuera de la Copa no hace nada.</summary>
    private static async Task GuardarCopaAsync(DbConnection conexion, DbTransaction tx, GuardadoEquipo g, CancellationToken ct)
    {
        if (g.Copa is not { } copa)
        {
            return;
        }

        await conexion.ExecuteAsync(new CommandDefinition("""
            UPDATE SFEP_Inscripciones_Equipos
            SET Equipo = @Club, Grupo2 = @Federacion, PuntosInicio = @Categoria, NombreEquipo = @Nombre, Aceptado = 'S'
            WHERE IdEquipo = @Id AND Borrado = 'N';
            """, new
        {
            g.Id, copa.Club, Federacion = copa.Federacion.ToString(CultureInfo.InvariantCulture), copa.Categoria, Nombre = copa.NombreEquipo,
        }, tx, cancellationToken: ct)).ConfigureAwait(false);
    }

    private sealed class FilaClubCopa
    {
        public string? IdClub { get; set; }
        public string? Club { get; set; }
    }
}
