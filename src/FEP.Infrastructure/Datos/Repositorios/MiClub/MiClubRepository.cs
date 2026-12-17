using System.Data.Common;
using System.Globalization;
using Dapper;
using FEP.Application.MiClub;
using FEP.Application.MiPortal;

namespace FEP.Infrastructure.Datos.Repositorios.MiClub;

/// <summary>
/// Mi Club sobre <c>SFEP_Clubes</c>, <c>SFEP_Clubes_Licencia</c>, <c>SFEP_Clubes_HistorialCambios</c> y los equipos de
/// <c>SFEP_Inscripciones_Equipos</c> (con <c>SFEP_TorneosEquipos_Acesso</c> y <c>SFEP_Inscripciones_Equipos_Jugadores</c>).
/// Columnas comprobadas en docs/bd/catalogo-tablas.csv. Todo con parámetros y compatible con SQL 2008 (sin TRY_CONVERT ni
/// CONCAT): números y fechas con <see cref="SqlTolerante"/>, como el resto de repositorios que ya funcionan en producción.
/// </summary>
internal sealed class MiClubRepository(IDbConnectionFactory conexiones) : IMiClubRepository
{
    private const string ClaveIgual = "LTRIM(RTRIM(CAST(c.ClaveMod AS nvarchar(100)))) COLLATE Latin1_General_BIN IN @Claves";

    /// <summary>Columnas de <c>SFEP_Clubes</c> que el club puede cambiar (ninguna otra se escribe nunca desde aquí).</summary>
    internal static readonly IReadOnlySet<string> Editables = new HashSet<string>(StringComparer.Ordinal)
    {
        "Club", "Direccion", "Localidad", "CP", "Telefono", "Telefono2", "Fax", "Email", "Web", "Contacto", "Presidente", "CIF", "NumRegistro",
        "PistasCubCristal", "PistasCubMuro", "PistasDesCristal", "PistasDesMuro", "PistasInd",
        "ReservaWeb", "ReservaSMS", "ReservaTelf", "Clases", "OrganizaPartidos", "Latitud", "Longitud",
        "RespNombre", "RespApellidos", "RespDni", "RespTelefono", "RespEmail",
    };

    public async Task<ClubSesion?> AccesoAsync(IReadOnlyList<string> codigos, IReadOnlyList<string> claves, CancellationToken ct)
    {
        var sql = $"""
            SELECT TOP (1) LTRIM(RTRIM(CAST(c.IdClub AS nvarchar(20)))) AS IdClub, CAST(c.Club AS nvarchar(300)) AS Club
            FROM SFEP_Clubes AS c
            WHERE c.IdClub IN @Codigos AND c.IdClub <> '0000000'
              AND c.ClaveMod IS NOT NULL AND LTRIM(RTRIM(CAST(c.ClaveMod AS nvarchar(100)))) <> N''
              AND {ClaveIgual};
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaAcceso>(new CommandDefinition(sql, new
        {
            Codigos = codigos,
            Claves = claves,
        }, cancellationToken: ct)).ConfigureAwait(false);
        return f?.IdClub is { Length: > 0 } id ? new ClubSesion(id, (f.Club ?? id).Trim()) : null;
    }

    public async Task<ClubFila?> ClubAsync(string idClub, int anio, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        // Las columnas que no use ya otra consulta de producción se leen solo si existen en este servidor (si no, NULL):
        // el catálogo no siempre acierta (SFEP_Clubes_Licencia no tiene «id» aunque el catálogo lo diga).
        var hay = await ColumnasAsync(conexion, "SFEP_Clubes", ct).ConfigureAwait(false);
        string T(string columna, int largo, string alias) =>
            (hay.Contains(columna) ? $"CAST(c.[{columna}] AS nvarchar({largo.ToString(CultureInfo.InvariantCulture)}))" : "CAST(NULL AS nvarchar(1))") + " AS " + alias;
        string N(string columna, string alias) =>
            (hay.Contains(columna) ? SqlTolerante.Entero($"c.[{columna}]") : "CAST(NULL AS int)") + " AS " + alias;

        var sql = $"""
            SELECT TOP (1) LTRIM(RTRIM(CAST(c.IdClub AS nvarchar(20)))) AS IdClub, CAST(c.Club AS nvarchar(300)) AS Club,
                   CAST(p.Provincia AS nvarchar(100)) AS Provincia, CAST(co.Comunidad AS nvarchar(100)) AS Comunidad,
                   {T("Baja", 5, "Baja")}, {T("Asamblea", 5, "Asamblea")},
                   (SELECT TOP (1) CAST(cl.Renovado AS nvarchar(5)) FROM SFEP_Clubes_Licencia AS cl
                    WHERE cl.IdClub = c.IdClub AND CAST(cl.[Año] AS nvarchar(10)) = @Anio
                    ORDER BY CASE WHEN cl.Renovado = 'S' THEN 0 ELSE 1 END) AS Renovado,
                   {T("Direccion", 300, "Direccion")}, {T("Localidad", 200, "Localidad")}, {T("CP", 20, "CP")},
                   {T("Telefono", 40, "Telefono")}, {T("Telefono2", 40, "Telefono2")}, {T("Fax", 40, "Fax")},
                   {T("Email", 200, "Email")}, {T("Web", 300, "Web")}, {T("Contacto", 200, "Contacto")},
                   {T("Presidente", 200, "Presidente")}, {T("CIF", 40, "Cif")}, {T("NumRegistro", 100, "NumRegistro")},
                   {N("PistasCubCristal", "PistasCubCristal")}, {N("PistasCubMuro", "PistasCubMuro")},
                   {N("PistasDesCristal", "PistasDesCristal")}, {N("PistasDesMuro", "PistasDesMuro")}, {N("PistasInd", "PistasInd")},
                   {T("ReservaWeb", 5, "ReservaWeb")}, {T("ReservaSMS", 5, "ReservaSms")}, {T("ReservaTelf", 5, "ReservaTelf")},
                   {T("Clases", 5, "Clases")}, {T("OrganizaPartidos", 5, "OrganizaPartidos")},
                   {T("Latitud", 40, "Latitud")}, {T("Longitud", 40, "Longitud")},
                   {T("RespNombre", 200, "RespNombre")}, {T("RespApellidos", 300, "RespApellidos")}, {T("RespDni", 30, "RespDni")},
                   {T("RespTelefono", 60, "RespTelefono")}, {T("RespEmail", 300, "RespEmail")}
            FROM SFEP_Clubes AS c
            LEFT JOIN SFEP_Provincias AS p ON p.IdProvincia = {SqlTolerante.Entero("c.Provincia")}
            LEFT JOIN SFEP_Comunidades AS co ON co.IdComunidad = {SqlTolerante.Entero("c.Comunidad")}
            WHERE c.IdClub = @Id;
            """;
        var c = await conexion.QueryFirstOrDefaultAsync<FilaClub>(new CommandDefinition(sql, new
        {
            Id = new DbString { Value = idClub, IsAnsi = true, Length = 20 },
            Anio = anio.ToString(CultureInfo.InvariantCulture),
        }, cancellationToken: ct)).ConfigureAwait(false);
        return c is null ? null : new ClubFila(
            c.IdClub ?? idClub, c.Club, c.Provincia, c.Comunidad, c.Baja, c.Renovado, c.Asamblea, c.Direccion, c.Localidad, c.CP, c.Telefono,
            c.Telefono2, c.Fax, c.Email, c.Web, c.Contacto, c.Presidente, c.Cif, c.NumRegistro, c.PistasCubCristal, c.PistasCubMuro,
            c.PistasDesCristal, c.PistasDesMuro, c.PistasInd, c.ReservaWeb, c.ReservaSms, c.ReservaTelf, c.Clases, c.OrganizaPartidos,
            c.Latitud, c.Longitud,
            global::FEP.Application.MiClub.MiClub.ColumnasResponsable.All(hay.Contains)
                ? new ResponsableFila(c.RespNombre, c.RespApellidos, c.RespDni, c.RespTelefono, c.RespEmail)
                : null);
    }

    public async Task<IReadOnlyList<PruebaAbiertaFila>> PruebasAbiertasAsync(string idClub, int anio, DateTime desde, CancellationToken ct)
    {
        // Torneos por equipos de clubes (como la preinscripción: visibles, CLUBES y no de empresas). Participa, como
        // PreinscripcionClub.Acceso: si algún participante es un club de verdad, solo esos; con «1111110» y sin «1111111», los
        // renovados este año; si no, todos.
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            SELECT x.* FROM (
                SELECT CAST(t.IdPrueba AS int) AS IdPrueba, CAST(t.Torneo AS nvarchar(400)) AS Torneo,
                       CAST(cs.Club AS nvarchar(300)) AS Sede, CAST(p.Provincia AS nvarchar(100)) AS Provincia,
                       {SqlTolerante.Fecha("t.FechaInicio")} AS FechaInicio, {SqlTolerante.Fecha("t.FechaFin")} AS FechaFin,
                       CAST(t.Preinscripcion AS nvarchar(10)) AS Preinscripcion,
                       {SqlTolerante.Fecha("t.FechaPreInscripcion")} AS FinPreinscripcion, {SqlTolerante.Fecha("t.FechaInscripcion")} AS FinInscripcion,
                       CASE
                           WHEN EXISTS (SELECT 1 FROM SFEP_Torneos_Equipos_Participantes AS pa INNER JOIN SFEP_Clubes AS cp ON cp.IdClub = pa.Equipo
                                        WHERE pa.IdPrueba = t.IdPrueba AND LTRIM(RTRIM(CAST(pa.Equipo AS nvarchar(60)))) NOT IN (N'1111111', N'1111110'))
                               THEN CASE WHEN EXISTS (SELECT 1 FROM SFEP_Torneos_Equipos_Participantes AS pa
                                                      WHERE pa.IdPrueba = t.IdPrueba AND LTRIM(RTRIM(CAST(pa.Equipo AS nvarchar(60)))) = @Club) THEN 1 ELSE 0 END
                           WHEN EXISTS (SELECT 1 FROM SFEP_Torneos_Equipos_Participantes AS pa
                                        WHERE pa.IdPrueba = t.IdPrueba AND LTRIM(RTRIM(CAST(pa.Equipo AS nvarchar(60)))) = N'1111110')
                                AND NOT EXISTS (SELECT 1 FROM SFEP_Torneos_Equipos_Participantes AS pa
                                                WHERE pa.IdPrueba = t.IdPrueba AND LTRIM(RTRIM(CAST(pa.Equipo AS nvarchar(60)))) = N'1111111')
                               THEN CASE WHEN EXISTS (SELECT 1 FROM SFEP_Clubes_Licencia AS l
                                                      WHERE l.IdClub = @Club AND LTRIM(RTRIM(CAST(l.[Año] AS nvarchar(10)))) = @Anio AND l.Renovado = 'S') THEN 1 ELSE 0 END
                           ELSE 1
                       END AS Participa
                FROM SFEP_Torneos AS t
                LEFT JOIN SFEP_Clubes AS cs ON cs.IdClub = t.Club
                LEFT JOIN SFEP_Provincias AS p ON p.IdProvincia = {SqlTolerante.Entero("t.Provincia")}
                WHERE t.Borrado = 'N' AND t.Visible = 'S' AND LTRIM(RTRIM(CAST(t.ClaseEquipos AS nvarchar(100)))) = N'CLUBES'
                  AND ISNULL(LTRIM(RTRIM(CAST(t.Empresas AS nvarchar(10)))), N'') <> N'S'
            ) AS x
            WHERE x.FinPreinscripcion >= @Desde OR x.FinInscripcion >= @Desde;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaPrueba>(new CommandDefinition(sql, new
        {
            Club = new DbString { Value = idClub, IsAnsi = false, Length = 60 },
            Anio = anio.ToString(CultureInfo.InvariantCulture),
            Desde = desde,
        }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new PruebaAbiertaFila(
            f.IdPrueba, f.Torneo, f.Sede, f.Provincia, f.FechaInicio, f.FechaFin, f.Preinscripcion, f.FinPreinscripcion, f.FinInscripcion, f.Participa == 1))];
    }

    public async Task<IReadOnlyList<PreinscripcionClubFila>> PreinscripcionesAsync(string idClub, IReadOnlyList<int> idsPrueba, CancellationToken ct)
    {
        if (idsPrueba.Count == 0)
        {
            return [];
        }
        var sql = $"""
            SELECT CAST(a.IdAcceso AS int) AS IdAcceso, CAST(a.IdPrueba AS int) AS IdPrueba,
                   LTRIM(RTRIM(CAST(a.CodigoAcceso AS nvarchar(100)))) AS Codigo, CAST(a.MandadoMail AS nvarchar(60)) AS MandadoMail,
                   CAST(a.CodigoPasarela AS nvarchar(100)) AS CodigoPasarela, CAST(a.FP AS nvarchar(10)) AS Fp,
                   {SqlTolerante.Decimal("a.Precio")} AS Precio,
                   {SqlTolerante.Entero("a.EquiposMasc")} AS EquiposMasc, {SqlTolerante.Entero("a.EquiposFem")} AS EquiposFem,
                   {SqlTolerante.Entero("a.Equiposmix")} AS EquiposMix,
                   (SELECT COUNT(*) FROM SFEP_Inscripciones_Equipos AS e
                    WHERE e.Borrado = 'N' AND {SqlTolerante.Entero("e.idacceso")} = a.IdAcceso) AS EquiposCreados
            FROM SFEP_TorneosEquipos_Acesso AS a
            WHERE a.IdClub = @Club AND a.Borrado = 'N' AND a.IdPrueba IN @Ids;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaPreinscripcion>(new CommandDefinition(sql, new
        {
            Club = new DbString { Value = idClub, IsAnsi = true, Length = 20 },
            Ids = idsPrueba,
        }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new PreinscripcionClubFila(
            f.IdAcceso, f.IdPrueba, f.Codigo, f.MandadoMail, f.CodigoPasarela, f.Fp, f.Precio, f.EquiposMasc, f.EquiposFem, f.EquiposMix, f.EquiposCreados))];
    }

    public async Task<IReadOnlyList<EquipoClubFila>> EquiposAsync(string idClub, CancellationToken ct)
    {
        // Equipos con el código del club (Equipo) o de una preinscripción suya (idacceso), como Camp_Equipos_Equipo.asp.
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        // ResponsableEquipo no la lee ninguna otra consulta de producción: solo si existe en este servidor.
        var responsable = (await ColumnasAsync(conexion, "SFEP_Inscripciones_Equipos", ct).ConfigureAwait(false)).Contains("ResponsableEquipo")
            ? "CAST(e.ResponsableEquipo AS nvarchar(300))"
            : "CAST(NULL AS nvarchar(1))";
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            SELECT TOP (400) e.IdEquipo, CAST(t.IdPrueba AS int) AS IdPrueba, CAST(t.Torneo AS nvarchar(400)) AS Torneo,
                   CAST(cs.Club AS nvarchar(300)) AS Sede, CAST(p.Provincia AS nvarchar(100)) AS Provincia,
                   {SqlTolerante.Fecha("t.FechaInicio")} AS FechaInicio, {SqlTolerante.Fecha("t.FechaFin")} AS FechaFin,
                   {SqlTolerante.Fecha("t.FechaInscripcion")} AS FinInscripcion,
                   CAST(e.NombreEquipo AS nvarchar(200)) AS NombreEquipo, {SqlTolerante.Entero("e.NumEquipo")} AS NumEquipo,
                   CAST(e.Categoria AS nvarchar(100)) AS Categoria, CAST(e.Genero AS nvarchar(10)) AS Genero,
                   LTRIM(RTRIM(CAST(e.Aleatorio AS nvarchar(100)))) AS Clave, CAST(e.Aceptado AS nvarchar(5)) AS Aceptado,
                   CAST(e.Capitan AS nvarchar(300)) AS Capitan, {SqlTolerante.Entero("e.LicenciaCapitan")} AS LicenciaCapitan,
                   CAST(e.Telefono AS nvarchar(40)) AS Telefono, CAST(e.Email AS nvarchar(200)) AS Email,
                   {responsable} AS Responsable,
                   {SqlTolerante.Entero("e.Coach")} AS Coach1, {SqlTolerante.Entero("e.Coach2")} AS Coach2, {SqlTolerante.Entero("e.Coach3")} AS Coach3,
                   {SqlTolerante.Entero("e.Coach4")} AS Coach4, {SqlTolerante.Entero("e.Coach5")} AS Coach5
            FROM SFEP_Inscripciones_Equipos AS e
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
            LEFT JOIN SFEP_Clubes AS cs ON cs.IdClub = t.Club
            LEFT JOIN SFEP_Provincias AS p ON p.IdProvincia = {SqlTolerante.Entero("t.Provincia")}
            WHERE e.Borrado = 'N' AND t.Borrado = 'N'
              AND (e.Equipo = @Club
                   OR {SqlTolerante.Entero("e.idacceso")} IN (SELECT a.IdAcceso FROM SFEP_TorneosEquipos_Acesso AS a
                                                            WHERE a.IdClub = @Club AND a.Borrado = 'N'))
            ORDER BY e.IdEquipo DESC;
            """;
        var filas = await conexion.QueryAsync<FilaEquipo>(new CommandDefinition(sql,
            new { Club = new DbString { Value = idClub, IsAnsi = true, Length = 20 } }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(e => new EquipoClubFila(
            e.IdEquipo, e.IdPrueba, e.Torneo, e.Sede, e.Provincia, e.FechaInicio, e.FechaFin, e.FinInscripcion, e.NombreEquipo, e.NumEquipo,
            e.Categoria, e.Genero, e.Clave, e.Aceptado, e.Capitan, e.LicenciaCapitan, e.Telefono, e.Email, e.Responsable,
            [.. new[] { e.Coach1, e.Coach2, e.Coach3, e.Coach4, e.Coach5 }.Where(l => l is > 0).Select(l => l!.Value)]))];
    }

    public async Task<IReadOnlyList<JugadorEquipoFila>> JugadoresAsync(IReadOnlyList<int> idsEquipo, CancellationToken ct)
    {
        var sql = $"""
            SELECT j.IdEquipo, {SqlTolerante.Entero("j.NumLicencia")} AS Licencia,
                   LTRIM(RTRIM(ISNULL(CAST(j.Nombre AS nvarchar(200)), N'') + N' ' + ISNULL(CAST(j.Apellido1 AS nvarchar(200)), N'')
                   + N' ' + ISNULL(CAST(j.Apellido2 AS nvarchar(200)), N''))) AS Nombre,
                   CAST(j.Categoria AS nvarchar(100)) AS Categoria, CAST(j.Genero AS nvarchar(10)) AS Genero
            FROM SFEP_Inscripciones_Equipos_Jugadores AS j
            WHERE j.IdEquipo IN @Ids AND j.Borrado = 'N'
            ORDER BY j.IdEquipo, j.IdTJ;
            """;
        var resultado = new List<JugadorEquipoFila>();
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        foreach (var lote in idsEquipo.Chunk(500))
        {
            var filas = await conexion.QueryAsync<FilaJugador>(new CommandDefinition(sql, new { Ids = lote }, cancellationToken: ct)).ConfigureAwait(false);
            resultado.AddRange(filas.Select(j => new JugadorEquipoFila(j.IdEquipo, j.Licencia, j.Nombre, j.Categoria, j.Genero)));
        }
        return resultado;
    }

    public async Task<IReadOnlyDictionary<int, string>> TecnicosAsync(IReadOnlyList<int> licencias, CancellationToken ct)
    {
        var sql = $"""
            SELECT {SqlTolerante.Entero("f.LicenciaTecnico")} AS Licencia,
                   LTRIM(RTRIM(ISNULL(CAST(f.Nombre AS nvarchar(100)), N'') + N' ' + ISNULL(CAST(f.Apellido1 AS nvarchar(100)), N'')
                   + N' ' + ISNULL(CAST(f.Apellido2 AS nvarchar(100)), N''))) AS Nombre
            FROM SFEP_Fichas AS f
            WHERE f.LicenciaTecnico IN @Licencias;
            """;
        var nombres = new Dictionary<int, string>();
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        foreach (var lote in licencias.Chunk(500))
        {
            var filas = await conexion.QueryAsync<FilaTecnico>(new CommandDefinition(sql, new { Licencias = lote }, cancellationToken: ct)).ConfigureAwait(false);
            foreach (var f in filas)
            {
                if (f.Licencia is { } l && !string.IsNullOrWhiteSpace(f.Nombre))
                {
                    nombres.TryAdd(l, f.Nombre.Trim());
                }
            }
        }
        return nombres;
    }

    public async Task GuardarDatosAsync(string idClub, DatosClubNuevos datos, IReadOnlyList<CambioHistorial> cambios, DateTime ahora, CancellationToken ct)
    {
        var columnas = datos.Columnas.Keys.Where(Editables.Contains).ToList();
        if (columnas.Count == 0)
        {
            return;
        }

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(ct).ConfigureAwait(false);
        var tipos = await TiposAsync(conexion, tx, "SFEP_Clubes", [.. columnas, "ModFecha"], ct).ConfigureAwait(false);

        var parametros = new DynamicParameters();
        parametros.Add("Id", new DbString { Value = idClub, IsAnsi = true, Length = 20 });
        parametros.Add("Quien", global::FEP.Application.MiClub.MiClub.QuienWeb);
        parametros.Add("Fecha", Fecha(tipos, "ModFecha", ahora));
        var asignaciones = new List<string>();
        for (var i = 0; i < columnas.Count; i++)
        {
            var columna = columnas[i];
            if (!tipos.TryGetValue(columna, out var tipo))
            {
                continue;   // la columna no existe en este servidor: no se toca
            }
            parametros.Add("v" + i.ToString(CultureInfo.InvariantCulture), Valor(datos.Columnas[columna], tipo));
            asignaciones.Add($"[{columna}] = @v{i.ToString(CultureInfo.InvariantCulture)}");
        }
        if (asignaciones.Count == 0)
        {
            await tx.RollbackAsync(ct).ConfigureAwait(false);
            return;
        }

        var sql = $"UPDATE SFEP_Clubes SET {string.Join(", ", asignaciones)}, ModFecha = @Fecha, ModUsuario = @Quien WHERE IdClub = @Id;";
        await conexion.ExecuteAsync(new CommandDefinition(sql, parametros, tx, cancellationToken: ct)).ConfigureAwait(false);
        await HistorialAsync(conexion, tx, idClub, cambios, ahora, ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task<bool> CambiarClaveAsync(string idClub, IReadOnlyList<string> actuales, string nueva, DateTime ahora, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(ct).ConfigureAwait(false);
        var tipos = await TiposAsync(conexion, tx, "SFEP_Clubes", ["ModFecha"], ct).ConfigureAwait(false);
        var sql = $"""
            UPDATE c SET ClaveMod = @Nueva, ModFecha = @Fecha, ModUsuario = @Quien
            FROM SFEP_Clubes AS c
            WHERE c.IdClub = @Id AND c.ClaveMod IS NOT NULL AND {ClaveIgual};
            """;
        var filas = await conexion.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = new DbString { Value = idClub, IsAnsi = true, Length = 20 },
            Claves = actuales,
            Nueva = new DbString { Value = nueva, IsAnsi = true, Length = 50 },
            Fecha = Fecha(tipos, "ModFecha", ahora),
            Quien = global::FEP.Application.MiClub.MiClub.QuienWeb,
        }, tx, cancellationToken: ct)).ConfigureAwait(false);
        if (filas == 0)
        {
            await tx.RollbackAsync(ct).ConfigureAwait(false);
            return false;
        }

        await HistorialAsync(conexion, tx, idClub, [new("Clave Acceso Web", "****", "****")], ahora, ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return true;
    }

    /// <summary>Una fila por cambio, con las columnas que usa la gestión (IdClub, Campo, DatoAnterior, DatoNuevo, QuienMod, FechaMod).</summary>
    private static async Task HistorialAsync(DbConnection conexion, DbTransaction tx, string idClub, IReadOnlyList<CambioHistorial> cambios, DateTime ahora, CancellationToken ct)
    {
        if (cambios.Count == 0)
        {
            return;
        }

        var tipos = await TiposAsync(conexion, tx, "SFEP_Clubes_HistorialCambios", ["FechaMod", "DatoAnterior", "DatoNuevo", "Campo"], ct).ConfigureAwait(false);
        const string sql = """
            INSERT INTO SFEP_Clubes_HistorialCambios (IdClub, Campo, DatoAnterior, DatoNuevo, QuienMod, FechaMod)
            VALUES (@Id, @Campo, @Anterior, @Nuevo, @Quien, @Fecha);
            """;
        foreach (var c in cambios)
        {
            await conexion.ExecuteAsync(new CommandDefinition(sql, new
            {
                Id = new DbString { Value = idClub, IsAnsi = true, Length = 20 },
                Campo = Recortar(c.Campo, tipos, "Campo"),
                Anterior = Recortar(c.Anterior, tipos, "DatoAnterior"),
                Nuevo = Recortar(c.Nuevo, tipos, "DatoNuevo"),
                Quien = global::FEP.Application.MiClub.MiClub.QuienWeb,
                Fecha = Fecha(tipos, "FechaMod", ahora),
            }, tx, cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <summary>Tipo y longitud de cada columna que existe (las que no existen no salen).</summary>
    private static async Task<Dictionary<string, (string Tipo, int Longitud)>> TiposAsync(
        DbConnection conexion, DbTransaction tx, string tabla, IReadOnlyList<string> columnas, CancellationToken ct)
    {
        const string sql = """
            SELECT c.name AS Nombre, TYPE_NAME(c.system_type_id) AS Tipo, CAST(c.max_length AS int) AS Longitud
            FROM sys.columns AS c
            WHERE c.object_id = OBJECT_ID(N'dbo.' + @Tabla) AND c.name IN @Columnas;
            """;
        var filas = await conexion.QueryAsync<FilaColumna>(new CommandDefinition(sql, new { Tabla = tabla, Columnas = columnas }, tx, cancellationToken: ct)).ConfigureAwait(false);
        var tipos = new Dictionary<string, (string, int)>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in filas)
        {
            var longitud = f.Longitud;
            if (f.Tipo is "nvarchar" or "nchar" && longitud > 0)
            {
                longitud /= 2;
            }
            tipos[f.Nombre!] = (f.Tipo ?? "", longitud);
        }
        // Mismo nombre que pide el código, aunque en la BD cambien mayúsculas.
        return columnas.Where(tipos.ContainsKey).ToDictionary(c => c, c => tipos[c], StringComparer.Ordinal);
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (IReadOnlySet<string> Columnas, DateTime Hasta)> ColumnasTabla =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Cada cuánto se vuelve a mirar <c>sys.columns</c>: así se notan las columnas nuevas sin reiniciar la API.</summary>
    private static readonly TimeSpan DuracionColumnas = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Columnas que tiene de verdad la tabla en este servidor (se lee <c>sys.columns</c> como mucho cada 10 minutos por tabla).
    /// </summary>
    private static async Task<IReadOnlySet<string>> ColumnasAsync(DbConnection conexion, string tabla, CancellationToken ct)
    {
        if (ColumnasTabla.TryGetValue(tabla, out var guardadas) && guardadas.Hasta > DateTime.UtcNow)
        {
            return guardadas.Columnas;
        }
        const string sql = "SELECT c.name FROM sys.columns AS c WHERE c.object_id = OBJECT_ID(N'dbo.' + @Tabla);";
        var nombres = await conexion.QueryAsync<string>(new CommandDefinition(sql, new { Tabla = tabla }, cancellationToken: ct)).ConfigureAwait(false);
        var columnas = new HashSet<string>(nombres, StringComparer.OrdinalIgnoreCase);
        if (columnas.Count > 0)
        {
            ColumnasTabla[tabla] = (columnas, DateTime.UtcNow + DuracionColumnas);
        }
        return columnas;
    }

    private static bool EsTexto(string tipo) => tipo is "char" or "nchar" or "varchar" or "nvarchar" or "text" or "ntext";

    /// <summary>El valor como lo espera la columna: número si es numérica, texto recortado a su longitud si es de texto.</summary>
    internal static object? Valor(object? valor, (string Tipo, int Longitud) columna)
    {
        if (EsTexto(columna.Tipo))
        {
            var texto = valor switch
            {
                null => "",
                int n => n.ToString(CultureInfo.InvariantCulture),
                _ => Convert.ToString(valor, CultureInfo.InvariantCulture) ?? "",
            };
            return columna.Longitud > 0 && texto.Length > columna.Longitud ? texto[..columna.Longitud] : texto;
        }
        if (columna.Tipo is "int" or "smallint" or "tinyint" or "bigint")
        {
            return valor switch
            {
                int n => n,
                string s when int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) => n,
                _ => 0,
            };
        }
        if (columna.Tipo is "decimal" or "numeric" or "float" or "real" or "money")
        {
            return valor switch
            {
                int n => (decimal)n,
                string s when decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) => d,
                _ => null,
            };
        }
        if (columna.Tipo is "bit")
        {
            return valor is "S";
        }
        return valor;
    }

    private static object Fecha(Dictionary<string, (string Tipo, int Longitud)> tipos, string columna, DateTime ahora) =>
        tipos.TryGetValue(columna, out var t) && EsTexto(t.Tipo) ? ahora.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture) : ahora;

    private static string Recortar(string s, Dictionary<string, (string Tipo, int Longitud)> tipos, string columna) =>
        tipos.TryGetValue(columna, out var t) && t.Longitud > 0 && s.Length > t.Longitud ? s[..t.Longitud] : s;

    private sealed class FilaAcceso
    {
        public string? IdClub { get; set; }
        public string? Club { get; set; }
    }

    private sealed class FilaColumna
    {
        public string? Nombre { get; set; }
        public string? Tipo { get; set; }
        public int Longitud { get; set; }
    }

    private sealed class FilaClub
    {
        public string? IdClub { get; set; }
        public string? Club { get; set; }
        public string? Provincia { get; set; }
        public string? Comunidad { get; set; }
        public string? Baja { get; set; }
        public string? Asamblea { get; set; }
        public string? Renovado { get; set; }
        public string? Direccion { get; set; }
        public string? Localidad { get; set; }
        public string? CP { get; set; }
        public string? Telefono { get; set; }
        public string? Telefono2 { get; set; }
        public string? Fax { get; set; }
        public string? Email { get; set; }
        public string? Web { get; set; }
        public string? Contacto { get; set; }
        public string? Presidente { get; set; }
        public string? Cif { get; set; }
        public string? NumRegistro { get; set; }
        public int? PistasCubCristal { get; set; }
        public int? PistasCubMuro { get; set; }
        public int? PistasDesCristal { get; set; }
        public int? PistasDesMuro { get; set; }
        public int? PistasInd { get; set; }
        public string? ReservaWeb { get; set; }
        public string? ReservaSms { get; set; }
        public string? ReservaTelf { get; set; }
        public string? Clases { get; set; }
        public string? OrganizaPartidos { get; set; }
        public string? Latitud { get; set; }
        public string? Longitud { get; set; }
        public string? RespNombre { get; set; }
        public string? RespApellidos { get; set; }
        public string? RespDni { get; set; }
        public string? RespTelefono { get; set; }
        public string? RespEmail { get; set; }
    }

    private sealed class FilaPrueba
    {
        public int IdPrueba { get; set; }
        public string? Torneo { get; set; }
        public string? Sede { get; set; }
        public string? Provincia { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public string? Preinscripcion { get; set; }
        public DateTime? FinPreinscripcion { get; set; }
        public DateTime? FinInscripcion { get; set; }
        public int Participa { get; set; }
    }

    private sealed class FilaPreinscripcion
    {
        public int IdAcceso { get; set; }
        public int IdPrueba { get; set; }
        public string? Codigo { get; set; }
        public string? MandadoMail { get; set; }
        public string? CodigoPasarela { get; set; }
        public string? Fp { get; set; }
        public decimal? Precio { get; set; }
        public int? EquiposMasc { get; set; }
        public int? EquiposFem { get; set; }
        public int? EquiposMix { get; set; }
        public int EquiposCreados { get; set; }
    }

    private sealed class FilaEquipo
    {
        public int IdEquipo { get; set; }
        public int IdPrueba { get; set; }
        public string? Torneo { get; set; }
        public string? Sede { get; set; }
        public string? Provincia { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public DateTime? FinInscripcion { get; set; }
        public string? NombreEquipo { get; set; }
        public int? NumEquipo { get; set; }
        public string? Categoria { get; set; }
        public string? Genero { get; set; }
        public string? Clave { get; set; }
        public string? Aceptado { get; set; }
        public string? Capitan { get; set; }
        public int? LicenciaCapitan { get; set; }
        public string? Telefono { get; set; }
        public string? Email { get; set; }
        public string? Responsable { get; set; }
        public int? Coach1 { get; set; }
        public int? Coach2 { get; set; }
        public int? Coach3 { get; set; }
        public int? Coach4 { get; set; }
        public int? Coach5 { get; set; }
    }

    private sealed class FilaJugador
    {
        public int IdEquipo { get; set; }
        public int? Licencia { get; set; }
        public string? Nombre { get; set; }
        public string? Categoria { get; set; }
        public string? Genero { get; set; }
    }

    private sealed class FilaTecnico
    {
        public int? Licencia { get; set; }
        public string? Nombre { get; set; }
    }
}
