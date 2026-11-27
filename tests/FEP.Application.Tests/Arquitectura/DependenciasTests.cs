using System.Reflection;

namespace FEP.Application.Tests.Arquitectura;

/// <summary>
/// Reglas de dependencia entre capas: Contracts no depende de ningún otro proyecto FEP; Application solo de
/// Contracts y nunca de SQL, Dapper ni ASP.NET. Si alguien añade una referencia prohibida, la CI falla.
/// </summary>
public sealed class DependenciasTests
{
    private static string[] Referencias(string ensamblado) => Assembly.Load(ensamblado).GetReferencedAssemblies()
        .Select(a => a.Name!)
        .ToArray();

    private static string[] ReferenciasFep(string ensamblado) =>
        Referencias(ensamblado).Where(n => n.StartsWith("FEP.", StringComparison.Ordinal)).ToArray();

    [Fact]
    public void Contracts_no_depende_de_otros_proyectos_FEP()
    {
        Assert.Empty(ReferenciasFep("FEP.Contracts"));
    }

    [Fact]
    public void Application_solo_depende_de_Contracts()
    {
        Assert.All(ReferenciasFep("FEP.Application"), r => Assert.Equal("FEP.Contracts", r));
    }

    [Theory]
    [InlineData("Dapper")]
    [InlineData("Microsoft.Data.SqlClient")]
    [InlineData("System.Data.SqlClient")]
    [InlineData("Microsoft.AspNetCore")]
    [InlineData("FEP.Infrastructure")]
    [InlineData("FEP.Api")]
    public void Application_no_usa_SQL_ni_ASP_NET_ni_capas_superiores(string prohibida)
    {
        var usadas = Referencias("FEP.Application")
            .Where(n => n.Equals(prohibida, StringComparison.Ordinal) ||
                        n.StartsWith(prohibida + ".", StringComparison.Ordinal));

        Assert.Empty(usadas);
    }
}
