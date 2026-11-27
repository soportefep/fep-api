using System.Xml.Linq;

namespace FEP.Application.Tests.Arquitectura;

/// <summary>
/// Las librerías de la plataforma (Microsoft.Extensions.*, Microsoft.AspNetCore.*) de Directory.Packages.props tienen
/// la misma versión mayor que el .NET del proyecto (global.json). Evita mezclar, p. ej., librerías de .NET 11 en una
/// API de .NET 10 por una actualización automática.
/// </summary>
public sealed class PlataformaTests
{
    private static DirectoryInfo RaizRepositorio()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "FEP.Api.sln")))
        {
            dir = dir.Parent;
        }

        return dir ?? throw new InvalidOperationException("No se encuentra la raíz del repositorio (FEP.Api.sln).");
    }

    [Fact]
    public void Las_librerias_de_la_plataforma_van_con_la_version_de_NET_del_proyecto()
    {
        var raiz = RaizRepositorio().FullName;
        var sdk = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(raiz, "global.json")))
            .RootElement.GetProperty("sdk").GetProperty("version").GetString()!;
        var mayorNet = sdk.Split('.')[0];

        var desalineadas = XDocument.Load(Path.Combine(raiz, "Directory.Packages.props"))
            .Descendants("PackageVersion")
            .Select(p => (Paquete: (string)p.Attribute("Include")!, Version: (string)p.Attribute("Version")!))
            .Where(p => p.Paquete.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal) ||
                        p.Paquete.StartsWith("Microsoft.AspNetCore.", StringComparison.Ordinal))
            .Where(p => p.Version.Split('.')[0] != mayorNet)
            .Select(p => $"{p.Paquete} {p.Version} (debería ser {mayorNet}.x)")
            .ToList();

        Assert.Empty(desalineadas);
    }
}
