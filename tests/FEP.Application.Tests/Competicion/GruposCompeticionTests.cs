using FEP.Application.Competicion;

namespace FEP.Application.Tests.Competicion;

/// <summary>Grupos de la competición deducidos de las categorías del calendario.</summary>
public sealed class GruposCompeticionTests
{
    /// <summary>Contenido real de <c>SFEP_Calendario_Categorias</c> a 01/12/2026 (Idcategoria, Categoria, TextoCategoria).</summary>
    [Theory]
    [InlineData(1, "Absoluta", "Absoluta", "absoluto")]
    [InlineData(2, "Absoluta", "Absoluta FFAA", "absoluto")]
    [InlineData(3, "Menores", "Menores", "menores")]
    [InlineData(4, "Menores", "Menores FFAA", "menores")]
    [InlineData(5, "Sub 23", "Sub 23", "")]
    [InlineData(6, "Veteranos", "Veteranos", "veteranos")]
    [InlineData(7, "Veteranos", "Veteranos FFAA", "veteranos")]
    [InlineData(8, "Autonómico", "Autonómico", "")]
    [InlineData(9, "Absoluta y Veteranos", "Absoluta y Veteranos", "absoluto,veteranos")]
    [InlineData(10, "SILLA", "SILLA RUEDAS", "silla")]
    public void Las_categorias_reales_caen_en_su_grupo(int id, string categoria, string texto, string esperados)
    {
        _ = id;
        var esperado = esperados.Split(',', StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(esperado, GruposCompeticion.DeCategoria(categoria, texto));
        // Las pruebas solo traen el texto largo: tiene que dar lo mismo.
        Assert.Equal(esperado, GruposCompeticion.DeCategoria(texto));
    }

    [Fact]
    public void Sin_categoria_no_hay_grupo() => Assert.Empty(GruposCompeticion.DeCategoria(null, "  "));

    [Fact]
    public void Una_categoria_nueva_se_clasifica_sola_sin_tildes_ni_mayusculas() =>
        Assert.Equal([GruposCompeticion.Menores], GruposCompeticion.DeCategoria("MENÓRES por equipos"));
}
