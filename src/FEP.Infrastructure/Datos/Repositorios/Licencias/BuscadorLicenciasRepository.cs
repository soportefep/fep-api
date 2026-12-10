using System.Globalization;
using Dapper;
using FEP.Application.Licencias;

namespace FEP.Infrastructure.Datos.Repositorios.Licencias;

/// <summary>
/// Origen: Licencias_Buscar.asp (web actual). Mismas tablas y filtros, con parámetros: el ASP metía el texto en el SQL.
/// <list type="bullet">
/// <item>Jugador: ficha + licencia de su último año (<c>JugadorUltimoAno</c>) de la federación indicada.</item>
/// <item>Silla: igual con <c>SillaUltimoAno</c> y <c>LicenciaSilla</c> (el ASP mezclaba <c>LicenciaJugador</c> en una
/// de sus ramas; aquí se usa siempre la de silla).</item>
/// <item>Técnico y árbitro: fichas con <c>LicenciaTecnico</c> o <c>LicenciaArbitro</c>, sin federación.</item>
/// </list>
/// Cada palabra debe aparecer en <c>NombreCompleto</c>, sin distinguir mayúsculas ni tildes («pena» encuentra «Peña»;
/// el ASP sí las distinguía). La fecha se compara con una conversión tolerante (estilo 103),
/// que vale tanto si la columna es fecha como si es texto dd/mm/aaaa.
/// </summary>
internal sealed class BuscadorLicenciasRepository(IDbConnectionFactory conexiones) : IBuscadorLicenciasRepository
{
    public async Task<IReadOnlyList<LicenciaEncontradaFila>> BuscarAsync(FiltroBusquedaLicencias filtro, CancellationToken ct)
    {
        // Solo trozos fijos de SQL; todo lo que escribe el usuario va en parámetros.
        var (licencia, origen) = filtro.Tipo switch
        {
            TipoLicenciaBuscada.Jugador => ("f.LicenciaJugador", """
                SFEP_Fichas AS f
                INNER JOIN JugadorUltimoAno AS u ON f.LicenciaJugador = u.LicenciaJugador
                INNER JOIN SFEP_Licencia AS l ON u.Ano = l.[Año] AND u.Tipo = l.Tipo AND u.LicenciaJugador = l.IdLicencia
                """),
            TipoLicenciaBuscada.Silla => ("f.LicenciaSilla", """
                SFEP_Fichas AS f
                INNER JOIN SillaUltimoAno AS u ON f.LicenciaSilla = u.LicenciaSilla
                INNER JOIN SFEP_Licencia AS l ON u.Ano = l.[Año] AND u.Tipo = l.Tipo AND u.LicenciaSilla = l.IdLicencia
                """),
            TipoLicenciaBuscada.Tecnico => ("f.LicenciaTecnico", "SFEP_Fichas AS f"),
            _ => ("f.LicenciaArbitro", "SFEP_Fichas AS f"),
        };

        var parametros = new DynamicParameters();
        parametros.Add("Tomar", filtro.Limite + 1);
        List<string> condiciones = [$"{licencia} IS NOT NULL"];
        if (filtro.IdFederacion is { } federacion)
        {
            condiciones.Add("l.Federacion = @Federacion");
            parametros.Add("Federacion", federacion);
        }

        for (var i = 0; i < filtro.Palabras.Count; i++)
        {
            var nombre = string.Create(CultureInfo.InvariantCulture, $"P{i}");
            condiciones.Add($"f.NombreCompleto COLLATE Latin1_General_CI_AI LIKE @{nombre} ESCAPE '\\'");
            parametros.Add(nombre, "%" + Escapar(filtro.Palabras[i]) + "%");
        }

        if (filtro.Nacimiento is { } nacimiento)
        {
            condiciones.Add("(CASE WHEN ISDATE(CAST(f.FechaNac AS nvarchar(60))) = 1 THEN CONVERT(date, f.FechaNac, 103) END) = @Nacimiento");
            parametros.Add("Nacimiento", nacimiento.ToDateTime(TimeOnly.MinValue));
        }

        var sql = $"""
            SELECT DISTINCT TOP (@Tomar) CAST({licencia} AS int) AS Licencia, f.Nombre, f.Apellido1, f.Apellido2
            FROM {origen}
            WHERE {string.Join(" AND ", condiciones)}
            ORDER BY f.Apellido1, f.Apellido2, f.Nombre, Licencia;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<Fila>(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new LicenciaEncontradaFila(f.Licencia, f.Nombre, f.Apellido1, f.Apellido2))];
    }

    /// <summary>Los comodines de LIKE escritos por el usuario se buscan tal cual.</summary>
    private static string Escapar(string texto) => texto
        .Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal)
        .Replace("_", "\\_", StringComparison.Ordinal).Replace("[", "\\[", StringComparison.Ordinal);

    private sealed class Fila
    {
        public int Licencia { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
    }
}
