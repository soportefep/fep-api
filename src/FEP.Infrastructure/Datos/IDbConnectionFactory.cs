using System.Data.Common;

namespace FEP.Infrastructure.Datos;

/// <summary>Abre conexiones a la BD FEP. Los repositorios la usan con Dapper y SQL siempre parametrizado.</summary>
public interface IDbConnectionFactory
{
    /// <summary>Hay cadena de conexión configurada (user-secrets o variable de entorno).</summary>
    bool Configurada { get; }

    /// <summary>Abre una conexión nueva. Quien la pide la cierra (<c>await using</c>).</summary>
    Task<DbConnection> AbrirAsync(CancellationToken ct = default);
}
