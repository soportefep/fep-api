using FEP.Infrastructure.Datos;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace FEP.Infrastructure.Salud;

/// <summary>Comprueba que la BD acepta conexiones (lo usa <c>/health/ready</c>).</summary>
internal sealed class BaseDatosHealthCheck(IDbConnectionFactory conexiones) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        // Sin cadena configurada no se intenta conectar a nada.
        if (!conexiones.Configurada)
        {
            return HealthCheckResult.Unhealthy("Cadena de conexión sin configurar.");
        }

        try
        {
            await using var conexion = await conexiones.AbrirAsync(cancellationToken).ConfigureAwait(false);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Sin el detalle de la excepción: podría incluir el nombre del servidor o del usuario de BD.
            return HealthCheckResult.Unhealthy("No se puede conectar con la base de datos.");
        }
    }
}
