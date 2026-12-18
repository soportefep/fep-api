using Dapper;
using FEP.Application.Gestion;

namespace FEP.Infrastructure.Datos.Repositorios.Gestion;

/// <summary>
/// Usuarios de la gestión antigua (<c>SFEP_Usuarios</c> y <c>SFEP_Usuarios_Permisos</c>, columnas en docs/bd/catalogo-tablas.csv).
/// Hace lo mismo que ControlAcceso.asp (usuario, clave y <c>Activo = 'S'</c>) pero con parámetros, comparando la clave
/// con mayúsculas y minúsculas exactas y descartando los borrados. Solo lectura.
/// </summary>
internal sealed class UsuariosGestionRepository(IDbConnectionFactory conexiones) : IUsuariosGestionRepository
{
    private sealed record Fila(int IdUsuario, string? Nombre, string? Usuario, string? Email, int? Federacion);

    public async Task<UsuarioGestion?> AccesoAsync(string usuario, IReadOnlyList<string> claves, CancellationToken ct)
    {
        var sql = $"""
            SELECT TOP (2) CAST(u.IdUsuario AS int) AS IdUsuario, CAST(u.NombreUsuario AS nvarchar(200)) AS Nombre,
                   CAST(u.usuario AS nvarchar(100)) AS Usuario, CAST(u.email AS nvarchar(200)) AS Email,
                   {SqlTolerante.Entero("u.Federacion")} AS Federacion
            FROM SFEP_Usuarios AS u
            WHERE LTRIM(RTRIM(CAST(u.usuario AS nvarchar(100)))) = @Usuario
              AND UPPER(LTRIM(RTRIM(CAST(u.activo AS nvarchar(5))))) = 'S'
              AND UPPER(LTRIM(RTRIM(ISNULL(CAST(u.bORRADO AS nvarchar(5)), 'N')))) <> 'S'
              AND u.clave IS NOT NULL AND LTRIM(RTRIM(CAST(u.clave AS nvarchar(100)))) <> N''
              AND LTRIM(RTRIM(CAST(u.clave AS nvarchar(100)))) COLLATE Latin1_General_BIN IN @Claves;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = (await conexion.QueryAsync<Fila>(new CommandDefinition(sql, new { Usuario = usuario, Claves = claves }, cancellationToken: ct))
            .ConfigureAwait(false)).ToList();
        // Dos usuarios con el mismo nombre y la misma clave: no se sabe quién es, no entra ninguno.
        if (filas.Count != 1 || filas[0].Federacion is not { } federacion)
        {
            return null;
        }

        var f = filas[0];
        var opciones = (await conexion.QueryAsync<string>(new CommandDefinition("""
            SELECT DISTINCT LTRIM(RTRIM(CAST(p.IdOpcion AS nvarchar(20))))
            FROM SFEP_Usuarios_Permisos AS p
            WHERE p.IdUsuario = @Id AND UPPER(LTRIM(RTRIM(CAST(p.Permiso AS nvarchar(5))))) = 'S';
            """, new { Id = f.IdUsuario }, cancellationToken: ct)).ConfigureAwait(false)).ToList();

        var nombre = string.IsNullOrWhiteSpace(f.Nombre) ? f.Usuario?.Trim() ?? usuario : f.Nombre.Trim();
        return new UsuarioGestion(f.IdUsuario, nombre, f.Email?.Trim(), federacion, opciones);
    }
}
