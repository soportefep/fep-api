using System.Data.Common;
using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Selecciones autonómicas. Origen: datoobsSel.asp (los tres años de licencia por la federación) y
/// Camp_Equipos_Selecciones_Intro.asp (la opción de cada jugador/a en <c>ObsSelecciones</c> y, en menores, la categoría en la que
/// juega en <c>Categoria</c>).
/// </summary>
internal sealed partial class ModificacionEquiposRepository
{
    public async Task<IReadOnlyDictionary<int, int>> AniosLicenciaAsync(
        IReadOnlyCollection<int> licencias, int federacion, IReadOnlyList<int> anios, CancellationToken ct)
    {
        if (licencias.Count == 0 || anios.Count == 0)
        {
            return new Dictionary<int, int>();
        }

        // Como datoobsSel.asp: licencias de jugador tramitadas por esa federación en esos años. El ASP contaba filas; aquí, años
        // distintos, para que una licencia repetida en un año no cuente dos veces.
        var sql = $"""
            SELECT {Entero("f.LicenciaJugador")} AS Licencia, COUNT(DISTINCT {Entero("l.[Año]")}) AS Anios
            FROM SFEP_Licencia AS l
            INNER JOIN SFEP_Fichas AS f ON f.LicenciaJugador = l.IdLicencia
            WHERE f.LicenciaJugador IN @Licencias AND l.Tipo = 'J' AND l.Tramitado = 'S' AND l.Federacion = @Federacion
              AND {Entero("l.[Año]")} IN @Anios
            GROUP BY f.LicenciaJugador;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaAniosLicencia>(new CommandDefinition(
            sql, new { Licencias = licencias.ToArray(), Federacion = federacion, Anios = anios.ToArray() }, cancellationToken: ct)).ConfigureAwait(false);
        return filas.Where(f => f.Licencia is > 0).GroupBy(f => f.Licencia!.Value).ToDictionary(g => g.Key, g => g.Max(f => f.Anios));
    }

    /// <summary>Guarda la opción (y en menores la categoría de juego) de cada jugador/a de una selección, dentro de la transacción.</summary>
    private static async Task GuardarSeleccionAsync(DbConnection conexion, DbTransaction tx, GuardadoEquipo g, CancellationToken ct)
    {
        if (g.Selecciones is not { Count: > 0 } selecciones)
        {
            return;
        }

        const string sql = """
            UPDATE SFEP_Inscripciones_Equipos_Jugadores
            SET ObsSelecciones = @Opcion, Categoria = COALESCE(@Categoria, Categoria)
            WHERE IdEquipo = @Id AND NumLicencia = @Licencia AND Borrado = 'N';
            """;
        foreach (var s in selecciones)
        {
            await conexion.ExecuteAsync(new CommandDefinition(sql, new { g.Id, s.Licencia, s.Opcion, Categoria = s.CategoriaJuego },
                tx, cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    private sealed class FilaAniosLicencia
    {
        public int? Licencia { get; set; }
        public int Anios { get; set; }
    }
}
