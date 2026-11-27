namespace FEP.Infrastructure.Tests.Soporte;

/// <summary>Indica si hay Docker en este equipo (necesario para el SQL Server temporal).</summary>
public static class Docker
{
    public static bool Disponible { get; } =
        !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DOCKER_HOST"))
        || File.Exists("/var/run/docker.sock")
        || (OperatingSystem.IsWindows() && File.Exists(@"\\.\pipe\docker_engine"));
}

/// <summary>
/// Test que necesita el SQL Server temporal. Sin Docker se marca como OMITIDO (no como superado), con el motivo, para
/// que quede claro que no se ha comprobado. En la CI de GitHub hay Docker y se ejecuta siempre.
/// </summary>
public sealed class FactConDockerAttribute : FactAttribute
{
    public FactConDockerAttribute()
    {
        if (!Docker.Disponible)
        {
            Skip = "Requiere Docker (SQL Server temporal). Se ejecuta en la CI de GitHub.";
        }
    }
}
