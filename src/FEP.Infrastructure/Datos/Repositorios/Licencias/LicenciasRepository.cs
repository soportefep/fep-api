using System.Text;
using Dapper;
using FEP.Application.Licencias;

namespace FEP.Infrastructure.Datos.Repositorios.Licencias;

/// <summary>
/// Origen: Ficha.asp (Datos_Ficha), Info_Jugador, Jugadores, Precios_Licencias, tarifas.asp, API_NumFEP_Cat y
/// usuarioRegistrado de la API antigua (ver docs/api-antigua/licencias.md). Mismos filtros con parámetros (el ASP
/// concatenaba el SQL; en Jugadores, sin limpiar nada); desempate estable donde el ASP no ordenaba. NO escribe: el
/// <c>UPDATE</c> de <c>ClubLicenciaOriginal</c> que hacía Ficha.asp al consultar no se reproduce (decisión del 30/11/2026).
/// </summary>
/// <remarks>
/// <c>FechaNac</c> se lee con una conversión tolerante (estilo 103): vale tanto si la columna es fecha como si es texto
/// dd/mm/aaaa; una fecha imposible queda en <c>NULL</c>.
/// </remarks>
internal sealed class LicenciasRepository(IDbConnectionFactory conexiones) : ILicenciasRepository
{
    private const string FechaNac = "(CASE WHEN ISDATE(CAST(f.FechaNac AS nvarchar(60))) = 1 THEN CONVERT(datetime, f.FechaNac, 103) END)";

    public async Task<(FichaCompletaFila? Ficha, LicenciaAnioFila? Licencia, IReadOnlyList<RankingFichaFila> Rankings)> FichaAsync(
        int licencia, int anio, CancellationToken ct)
    {
        const string sql = $"""
            SELECT TOP (1) CAST(f.LicenciaJugador AS int) AS LicenciaJugador, f.Nombre, f.Apellido1, f.Apellido2, f.DNI AS Dni,
                   {FechaNac} AS FechaNac, CAST(f.Genero AS nvarchar(10)) AS Genero, f.Domicilio, f.Localidad, f.CP,
                   CAST(f.Provincia AS int) AS Provincia, CAST(f.Nacionalidad AS int) AS Nacionalidad,
                   CAST(f.SegundaNacionalidad AS int) AS SegundaNacionalidad, CAST(f.Discapacitado AS nvarchar(10)) AS Discapacitado,
                   CAST(f.Foto AS nvarchar(10)) AS Foto, CAST(f.NumSIP AS nvarchar(50)) AS NumSip, f.IBAN AS Iban, f.Banco, f.Oficina,
                   f.DC, f.Cuenta, f.Movil, f.Email
            FROM SFEP_Fichas AS f
            WHERE f.LicenciaJugador = @Licencia
            ORDER BY f.IdFicha;

            SELECT TOP (1) CAST(l.Tramitado AS nvarchar(10)) AS Tramitado, CAST(l.ClubLicencia AS nvarchar(20)) AS ClubLicencia,
                   c.Club, CAST(l.ClubNacional AS nvarchar(20)) AS ClubNacional, cn.Club AS ClubNacionalNombre,
                   CAST(CASE WHEN cn.IdClub IS NULL THEN 0 ELSE 1 END AS bit) AS ClubNacionalExiste,
                   CAST(l.TorneoAut AS nvarchar(50)) AS TorneoAut, CAST(l.Federacion AS int) AS Federacion,
                   CAST(l.Precio AS decimal(18, 4)) AS Precio, CAST(l.FechaFinLicencia1 AS datetime) AS FechaFinLicencia1
            FROM SFEP_Licencia AS l
            INNER JOIN SFEP_Clubes AS c ON l.ClubLicencia = c.IdClub
            LEFT JOIN SFEP_Clubes AS cn ON cn.IdClub = l.ClubNacional
            WHERE l.IdLicencia = @Licencia AND l.Tipo = 'J' AND l.[Año] = @Anio
            ORDER BY l.Id;

            SELECT t.Ranking, CAST(r.Posicion AS decimal(18, 4)) AS Posicion, CAST(r.Puntos AS decimal(18, 4)) AS Puntos
            FROM SFEP_RankingFinal AS r
            INNER JOIN SFEP_Ranking_Tipos AS t ON r.TipoRanking = t.TipoRanking AND r.IdFederacion = t.IdFederacion
            WHERE r.NumLicencia = (SELECT TOP (1) f.LicenciaJugador FROM SFEP_Fichas AS f WHERE f.LicenciaJugador = @Licencia ORDER BY f.IdFicha)
              AND t.SumaDeRankings = 'N' AND t.Visible = 'S'
            ORDER BY r.IdFederacion, r.TipoRanking, r.Id;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(
            sql, new { Licencia = licencia, Anio = anio }, cancellationToken: ct)).ConfigureAwait(false);
        var ficha = await lector.ReadSingleOrDefaultAsync<FilaFicha>().ConfigureAwait(false);
        var lic = await lector.ReadSingleOrDefaultAsync<FilaLicencia>().ConfigureAwait(false);
        var rankings = await lector.ReadAsync<FilaRanking>().ConfigureAwait(false);
        return (
            ficha?.AFila(),
            lic is null ? null : new LicenciaAnioFila(lic.Tramitado, lic.ClubLicencia, lic.Club, lic.ClubNacional, lic.ClubNacionalNombre,
                lic.ClubNacionalExiste, lic.TorneoAut, lic.Federacion, lic.Precio, lic.FechaFinLicencia1),
            [.. rankings.Select(r => new RankingFichaFila(r.Ranking, r.Posicion, r.Puntos))]);
    }

    public async Task<(JugadorBasicoFila? Jugador, bool TieneFederacion, string? Federacion)> JugadorAsync(int licencia, CancellationToken ct)
    {
        // La federación de la última licencia; si tiene de varios tipos (el ASP no filtraba ni ordenaba), la de jugador.
        const string sql = $"""
            SELECT TOP (1) CAST(f.LicenciaJugador AS int) AS LicenciaJugador, f.Nombre, f.Apellido1, f.Apellido2, f.DNI AS Dni,
                   {FechaNac} AS FechaNac, f.Email, CAST(f.Genero AS nvarchar(10)) AS Genero
            FROM SFEP_Fichas AS f
            WHERE f.LicenciaJugador = @Licencia
            ORDER BY f.IdFicha;

            SELECT TOP (1) fe.Abreviatura
            FROM JugadorUltimoAno AS u
            INNER JOIN SFEP_Licencia AS l ON l.Tipo = u.Tipo AND l.[Año] = u.Ano AND l.IdLicencia = u.LicenciaJugador
            INNER JOIN SFEP_Federaciones AS fe ON l.Federacion = fe.IdFederacion
            WHERE u.LicenciaJugador = @Licencia
            ORDER BY CASE WHEN l.Tipo = 'J' THEN 0 ELSE 1 END, l.Tipo, l.Id;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Licencia = licencia }, cancellationToken: ct)).ConfigureAwait(false);
        var jugador = await lector.ReadSingleOrDefaultAsync<FilaJugador>().ConfigureAwait(false);
        var federaciones = (await lector.ReadAsync<string?>().ConfigureAwait(false)).ToList();
        return (
            jugador is null ? null : new JugadorBasicoFila(jugador.LicenciaJugador, jugador.Nombre, jugador.Apellido1, jugador.Apellido2,
                jugador.Dni, jugador.FechaNac, jugador.Email, jugador.Genero),
            federaciones.Count > 0, federaciones.Count > 0 ? federaciones[0] : null);
    }

    public async Task<(int Total, IReadOnlyList<JugadorListadoFila> Pagina)> JugadoresAsync(FiltroJugadores filtro, CancellationToken ct)
    {
        var parametros = new DynamicParameters();
        var donde = new StringBuilder("WHERE f.IdFicha > 0");
        if (filtro.Genero is not null)
        {
            donde.Append(" AND f.Genero = @Genero");
            parametros.Add("Genero", filtro.Genero);
        }

        if (filtro.FiltrarAnios)
        {
            // Como el ASP: si llega un extremo, el otro vacío cuenta como 0 (entre 2000 y 0: nada).
            donde.Append($" AND YEAR({FechaNac}) BETWEEN @AnioMin AND @AnioMax");
            parametros.Add("AnioMin", filtro.AnioMin ?? 0);
            parametros.Add("AnioMax", filtro.AnioMax ?? 0);
        }

        if (filtro.Provincias is { } provincias)
        {
            donde.Append(" AND f.Provincia IN @Provincias");
            parametros.Add("Provincias", provincias);
        }

        if (filtro.IdFederacion is { } federacion)
        {
            donde.Append(" AND l.Federacion = @Federacion");
            parametros.Add("Federacion", federacion);
        }

        if (filtro.Renovado is not null)
        {
            donde.Append(" AND u.Ano = @AnioActual AND l.Tramitado = @Renovado");
            parametros.Add("AnioActual", filtro.AnioActual);
            parametros.Add("Renovado", filtro.Renovado);
        }

        if (filtro.Busqueda is not null)
        {
            // Como el ASP, «%» y «_» de la búsqueda funcionan como comodines.
            donde.Append(" AND CONCAT(f.NombreCompleto, f.Email, p.Provincia, f.LicenciaJugador) LIKE '%' + @Busqueda + '%'");
            parametros.Add("Busqueda", filtro.Busqueda);
        }

        var direccion = filtro.Descendente ? " DESC" : string.Empty;
        string? orden = filtro.OrdenarPor switch
        {
            null => "f.Apellido1, f.Apellido2, f.Nombre",
            "NOMBRE" => "f.Nombre" + direccion,
            "EMAIL" => "f.Email" + direccion,
            "PROVINCIA" => "p.Provincia" + direccion,
            "RENOVADOJUG" => "l.Tramitado" + direccion,
            "LICJUGADOR" => "f.LicenciaJugador" + direccion,
            _ => null,   // el ASP no ordenaba
        };
        orden = orden is null ? "f.IdFicha, l.Id" : orden + ", f.IdFicha, l.Id";   // desempate estable para paginar
        parametros.Add("Saltar", (long)(filtro.Pagina - 1) * filtro.Limite);
        parametros.Add("Tomar", filtro.Limite);

        var desde = $"""
            FROM SFEP_Fichas AS f
            INNER JOIN SFEP_Provincias AS p ON f.Provincia = p.IdProvincia
            INNER JOIN JugadorUltimoAno AS u ON f.LicenciaJugador = u.LicenciaJugador
            INNER JOIN SFEP_Licencia AS l ON l.[Año] = u.Ano AND l.Tipo = u.Tipo AND l.IdLicencia = u.LicenciaJugador
            {donde}
            """;
        var sql = $"""
            SELECT COUNT(*) {desde};

            SELECT CAST(f.LicenciaJugador AS int) AS LicenciaJugador, f.Nombre, f.Apellido1, f.Apellido2, f.Email,
                   CAST(l.Tramitado AS nvarchar(10)) AS Tramitado, CAST(u.Ano AS int) AS Ano,
                   CAST(l.ClubLicencia AS nvarchar(20)) AS ClubLicencia, CAST(l.Federacion AS int) AS Federacion, f.DNI AS Dni,
                   {FechaNac} AS FechaNac, CAST(f.Genero AS nvarchar(10)) AS Genero, f.Domicilio, f.Localidad, f.CP,
                   p.Provincia
            {desde}
            ORDER BY {orden}
            OFFSET @Saltar ROWS FETCH NEXT @Tomar ROWS ONLY;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false);
        var total = await lector.ReadSingleAsync<int>().ConfigureAwait(false);
        var filas = await lector.ReadAsync<FilaJugadorListado>().ConfigureAwait(false);
        return (total, [.. filas.Select(j => new JugadorListadoFila(
            j.LicenciaJugador, j.Nombre, j.Apellido1, j.Apellido2, j.Email, j.Tramitado, j.Ano, j.ClubLicencia, j.Federacion, j.Dni,
            j.FechaNac, j.Genero, j.Domicilio, j.Localidad, j.CP, j.Provincia))]);
    }

    private const string ColumnasTarifa = """
        CAST(t.Texto AS nvarchar(200)) AS Texto, CAST(t.Tipo AS nvarchar(10)) AS Tipo, CAST(t.AnoInicial AS int) AS AnoInicial,
        CAST(t.AnoFinal AS int) AS AnoFinal, CAST(t.Precio AS decimal(18, 4)) AS Precio
        """;

    public Task<IReadOnlyList<TarifaLicenciaFila>> TarifasPorTipoAsync(int idFederacion, string anio, string tipo, CancellationToken ct) =>
        TarifasAsync($"""
            SELECT {ColumnasTarifa} FROM SFEP_TarifasLicencia AS t
            WHERE t.IdFederacion = @Federacion AND t.Ano = @Anio AND t.Tipo = @Tipo
            ORDER BY t.AnoInicial, t.IdTarifa;
            """, new { Federacion = idFederacion, Anio = anio, Tipo = tipo }, ct);

    public Task<IReadOnlyList<TarifaLicenciaFila>> TarifasAsync(int idFederacion, string anio, CancellationToken ct) =>
        TarifasAsync($"""
            SELECT {ColumnasTarifa} FROM SFEP_TarifasLicencia AS t
            WHERE t.IdFederacion = @Federacion AND t.Ano = @Anio
            ORDER BY t.IdTarifa;
            """, new { Federacion = idFederacion, Anio = anio }, ct);

    private async Task<IReadOnlyList<TarifaLicenciaFila>> TarifasAsync(string sql, object parametros, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaTarifa>(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(t => new TarifaLicenciaFila(t.Texto, t.Tipo, t.AnoInicial, t.AnoFinal, t.Precio))];
    }

    public async Task<IReadOnlyList<NumeroTerritorialFila>> NumerosTerritorialesAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(f.NumTerritorial AS nvarchar(50)) AS NumTerritorial, CAST(f.LicenciaJugador AS int) AS LicenciaJugador,
                   f.Nombre, f.Apellido1, f.Apellido2
            FROM SFEP_Fichas AS f
            WHERE f.NumTerritorial IS NOT NULL AND f.LicenciaJugador IS NOT NULL
            ORDER BY f.LicenciaJugador, f.IdFicha;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaNumero>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(n => new NumeroTerritorialFila(n.NumTerritorial, n.LicenciaJugador, n.Nombre, n.Apellido1, n.Apellido2))];
    }

    public async Task<bool> ExisteFichaAsync(string dni, DateTime fechaNacimiento, CancellationToken ct)
    {
        const string sql = $"""
            SELECT CASE WHEN EXISTS (SELECT 1 FROM SFEP_Fichas AS f WHERE f.DNI = @Dni AND {FechaNac} = @Fecha) THEN 1 ELSE 0 END;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql, new { Dni = dni, Fecha = fechaNacimiento }, cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    private sealed class FilaFicha
    {
        public int LicenciaJugador { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? Dni { get; set; }
        public DateTime? FechaNac { get; set; }
        public string? Genero { get; set; }
        public string? Domicilio { get; set; }
        public string? Localidad { get; set; }
        public string? CP { get; set; }
        public int? Provincia { get; set; }
        public int? Nacionalidad { get; set; }
        public int? SegundaNacionalidad { get; set; }
        public string? Discapacitado { get; set; }
        public string? Foto { get; set; }
        public string? NumSip { get; set; }
        public string? Iban { get; set; }
        public string? Banco { get; set; }
        public string? Oficina { get; set; }
        public string? DC { get; set; }
        public string? Cuenta { get; set; }
        public string? Movil { get; set; }
        public string? Email { get; set; }

        public FichaCompletaFila AFila() => new(
            LicenciaJugador, Nombre, Apellido1, Apellido2, Dni, FechaNac, Genero, Domicilio, Localidad, CP, Provincia, Nacionalidad,
            SegundaNacionalidad, Discapacitado, Foto, NumSip, Iban, Banco, Oficina, DC, Cuenta, Movil, Email);
    }

    private sealed class FilaLicencia
    {
        public string? Tramitado { get; set; }
        public string? ClubLicencia { get; set; }
        public string? Club { get; set; }
        public string? ClubNacional { get; set; }
        public string? ClubNacionalNombre { get; set; }
        public bool ClubNacionalExiste { get; set; }
        public string? TorneoAut { get; set; }
        public int? Federacion { get; set; }
        public decimal? Precio { get; set; }
        public DateTime? FechaFinLicencia1 { get; set; }
    }

    private sealed class FilaRanking
    {
        public string? Ranking { get; set; }
        public decimal? Posicion { get; set; }
        public decimal? Puntos { get; set; }
    }

    private sealed class FilaJugador
    {
        public int LicenciaJugador { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? Dni { get; set; }
        public DateTime? FechaNac { get; set; }
        public string? Email { get; set; }
        public string? Genero { get; set; }
    }

    private sealed class FilaJugadorListado
    {
        public int LicenciaJugador { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? Email { get; set; }
        public string? Tramitado { get; set; }
        public int? Ano { get; set; }
        public string? ClubLicencia { get; set; }
        public int? Federacion { get; set; }
        public string? Dni { get; set; }
        public DateTime? FechaNac { get; set; }
        public string? Genero { get; set; }
        public string? Domicilio { get; set; }
        public string? Localidad { get; set; }
        public string? CP { get; set; }
        public string? Provincia { get; set; }
    }

    private sealed class FilaTarifa
    {
        public string? Texto { get; set; }
        public string? Tipo { get; set; }
        public int? AnoInicial { get; set; }
        public int? AnoFinal { get; set; }
        public decimal? Precio { get; set; }
    }

    private sealed class FilaNumero
    {
        public string? NumTerritorial { get; set; }
        public int LicenciaJugador { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
    }
}
