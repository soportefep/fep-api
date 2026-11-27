using Dapper;
using FEP.Application.Formacion;

namespace FEP.Infrastructure.Datos.Repositorios.Formacion;

/// <summary>
/// Origen: <c>index.asp</c> (sql_monitor, sql_foco, sql_juez), migrado desde web-fep-002. El ASP repetía tres consultas
/// que solo cambiaban la categoría y comparaba <c>FechaInscripcion &gt; '" &amp; now() &amp; "'</c> como texto (dependía
/// del formato regional). Aquí: una consulta con <c>@Ahora</c> tipado e <c>IN @Categorias</c>, siempre parametrizada.
/// </summary>
internal sealed class ConvocatoriasRepository(IDbConnectionFactory conexiones) : IConvocatoriasRepository
{
    private const string Sql = """
        SELECT fc.Titulo, fc.Categoria, fc.FechaIni AS FechaInicio, fc.FechaFin, fc.Lugar, fc.Localidad, fc.FechaInscripcion
        FROM SFEP_Formacion_Calendario AS fc
        WHERE fc.AbiertaInscripcion = 'S'
          AND fc.FechaInscripcion > @Ahora
          AND fc.Borrado = 'N'
          AND fc.Federacion = 0
          AND fc.Categoria IN @Categorias
        ORDER BY fc.FechaInscripcion;
        """;

    public async Task<IReadOnlyList<ConvocatoriaFormacion>> ObtenerAbiertasAsync(
        IReadOnlyCollection<string> categoriasBd, DateTime ahoraMadrid, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<Fila>(new CommandDefinition(
            Sql,
            new { Ahora = ahoraMadrid, Categorias = categoriasBd },
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(f => new ConvocatoriaFormacion(
            f.Titulo, f.Categoria, f.FechaInicio, f.FechaFin, f.Lugar, f.Localidad, f.FechaInscripcion))];
    }

    // SUPUESTO (de web-fep-002): FechaIni, FechaFin y FechaInscripcion son datetime; Federacion entero; resto texto.
    private sealed class Fila
    {
        public string? Titulo { get; init; }
        public string? Categoria { get; init; }
        public DateTime? FechaInicio { get; init; }
        public DateTime? FechaFin { get; init; }
        public string? Lugar { get; init; }
        public string? Localidad { get; init; }
        public DateTime? FechaInscripcion { get; init; }
    }
}
