using FEP.Application.Integraciones;

namespace FEP.Application.Tests.Integraciones;

/// <summary>Reglas de la fachada Legacy de competición: variante F de limpiar(), formato de fecha y hora y números.</summary>
public sealed class CompeticionLegacyTests
{
    [Theory]
    [InlineData("1ª Categoría", VarianteLimpiar.F, "1 CATEGORIA")]   // F quita ª y º
    [InlineData(" ligas ", VarianteLimpiar.F, " LIGAS ")]            // F no recorta: « ligas » no es LIGAS
    [InlineData("A & B", VarianteLimpiar.F, "A  AND  B")]
    [InlineData("1ª Categoría", VarianteLimpiar.D, "1ª CATEGORIA")]
    public void La_variante_F_es_la_D_sin_ordinales(string entrada, VarianteLimpiar variante, string esperado)
    {
        Assert.Equal(esperado, LimpiarAsp.Aplicar(entrada, variante));
    }

    [Theory]
    [InlineData("A & B", "A & B")]                // G no cambia el &
    [InlineData(" final ", " FINAL ")]              // ni recorta
    public void La_variante_G_es_la_D_sin_cambiar_el_ampersand(string entrada, string esperado)
    {
        Assert.Equal(esperado, LimpiarAsp.Aplicar(entrada, VarianteLimpiar.G));
    }

    [Theory]
    [InlineData("Final", 1, 3, null, "1ª Categoría", true)]
    [InlineData("Final", 1, 0, null, "Cuadro Final", true)]
    [InlineData("Final", 1, null, null, "Cuadro Final", true)]
    [InlineData("Consola", 31, 0, 0, "ConsolaciónCuadro Pre-Previa", true)]   // sin espacio, como el ASP
    [InlineData("Consola", 2, 0, 1, "Consolación 2ª Categoría", false)]       // espejo: no se muestra
    [InlineData("Consola", 7, 0, null, "Consolación 7ª Categoría", true)]
    [InlineData("Liguilla", 3, 0, null, "Liguilla 3ª Categoría", true)]
    [InlineData("Liguilla", 6, 0, null, null, true)]                          // sin texto: hereda
    [InlineData("GrupoB   ", 1, 0, null, "GrupoB", true)]
    [InlineData("final", 1, 0, null, null, true)]                             // Left() distingue mayúsculas
    public void La_descripcion_de_cada_cuadro_es_la_del_ASP(string cuadro, int nivel, int? cat2, int? consola, string? texto, bool visible)
    {
        Assert.Equal((texto, visible), FEP.Application.Competicion.ReglasCuadros.Descripcion(cuadro, nivel, cat2, consola));
    }

    [Theory]
    [InlineData(1, "Primera")]
    [InlineData(3, "Segunda")]
    [InlineData(4, "Segunda")]
    [InlineData(5, "Tercera")]
    [InlineData(6, "Quinta")]
    [InlineData(7, "Quinta")]
    [InlineData(8, "Sexta")]     // la Sexta se decide con el tamaño de la Quinta (2): 8 y 9
    [InlineData(9, "Sexta")]
    [InlineData(10, null)]       // la Sexta tiene 5 parejas pero solo se reconocen 2: hereda la anterior
    [InlineData(12, null)]
    [InlineData(13, "Séptima")]
    public void El_cuadro_de_cada_posicion_del_sorteo_es_el_del_ASP(int pos, string? esperado)
    {
        // Primera 2, sin previas, Segunda 2, Tercera 1, Cuarta 0, Quinta 2, Sexta 5, Séptima 1.
        var desglose = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Cat1"] = 2, ["Cat2"] = 3, ["Cat2Byes"] = 1, ["Cat3"] = 1, ["Cat5"] = 2, ["Cat6"] = 5, ["Cat7"] = 1, ["CatPrevia"] = null,
        };

        Assert.Equal(esperado, FEP.Application.Competicion.ReglasInscritos.Cuadro(pos, desglose));
    }

    [Fact]
    public void Con_previa_la_primera_es_el_Cuadro_Final_y_luego_Previa_y_PrePrevia()
    {
        var desglose = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Cat1"] = 4, ["Cat1Byes"] = 1, ["Cat1Letras"] = 1, ["CatPrevia"] = 2, ["CatPrePrevia"] = 1,
        };

        Assert.Equal(["Cuadro Final", "Cuadro Final", "Previa", "Previa", "Pre-Previa"],
            Enumerable.Range(1, 5).Select(p => FEP.Application.Competicion.ReglasInscritos.Cuadro(p, desglose)));
    }

    [Fact]
    public void Fecha_y_hora_corta_como_FormatDateTime_2_y_4()
    {
        Assert.Equal("09/12/2026 09:05", FormatoVb.FechaHoraCorta(new DateTime(2026, 12, 9, 9, 5, 30)));
        Assert.Equal("", FormatoVb.FechaHoraCorta(null));
    }

    [Theory]
    [InlineData("2026", true, 2026)]
    [InlineData("2026 ", true, 2026)]     // variantes que no recortan: SQL Server lo acepta igual
    [InlineData("20 26", false, 0)]
    [InlineData("", false, 0)]
    public void Un_numero_admite_espacios_alrededor(string texto, bool valido, int numero)
    {
        Assert.Equal(valido, CompeticionLegacy.Numero(texto, out var n));
        Assert.Equal(numero, n);
    }
}
