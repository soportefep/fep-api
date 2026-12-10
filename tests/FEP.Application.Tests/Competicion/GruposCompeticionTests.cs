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

    /// <summary>Torneos reales de la FEP de 2026 (ModalidadTorneo y nombre, tal como están en la BD).</summary>
    [Theory]
    [InlineData("ABSOLUTO", "CAMPEONATO DE ESPAÑA ABSOLUTO POR PAREJAS EN SILLA 👨‍🦽", "silla")]
    [InlineData("ABSOLUTO", "II OPEN NACIONAL PSR CIUDAD DE MÁLAGA", "silla")]
    [InlineData("ABSOLUTO", "VIII OPEN NACIONAL CIUTAT DE GAVÀ DE PÀDEL EN CADIRA 2026", "silla")]
    [InlineData("ABSOLUTO", "CAMPEONATO DE ESPAÑA SSAA 2026 PADEL EN SILLA", "silla")]
    [InlineData("ABSOLUTO", "I COPA DE ESPAÑA DE LIGAS AUTONÓMICAS PLATA - HEAD", "absoluto")]
    [InlineData("ABSOLUTO", "FIP SILVER ALCALÁ DE GUADAIRA", "absoluto")]
    [InlineData("MENORES", "MASTER FINAL MENORES BABOLAT", "menores")]
    [InlineData("VETERANOS", "I COPA DE LIGAS AUTONÓMICAS DE VETERANOS", "veteranos")]
    [InlineData("SEL_ABS", "XX CTO. DE ESPAÑA POR SELECCIONES AUTONÓMICAS ABSOLUTAS", "absoluto")]
    [InlineData("SEL_MEN", "XXIII CTO. ESPAÑA POR  SELECCIONES AUTONÓMICAS DE MENORES", "menores")]
    [InlineData("SEL_VET", "XIX CTO. ESPAÑA SELECCIONES AUTONÓMICAS DE VETERANOS 1ª y 2ª CAT.", "veteranos")]
    [InlineData("PADEL", "Open de un club", "")]
    [InlineData("ABSOLUTO", "Open Sillas Altas", "absoluto")]   // «silla» tiene que ser una palabra entera
    public void Los_torneos_reales_caen_en_su_grupo_por_modalidad_y_nombre(string modalidad, string nombre, string esperado) =>
        Assert.Equal(esperado.Split(',', StringSplitOptions.RemoveEmptyEntries), GruposCompeticion.DeTorneo(modalidad, nombre));

    /// <summary>X Open Fekoor Bizkaia: el nombre no lo dice, pero su circuito es SILLA (lo que mira Campeonatos.asp).</summary>
    [Theory]
    [InlineData("SILLA", "silla")]
    [InlineData("SILLA ", "silla")]
    [InlineData(null, "absoluto")]
    [InlineData("", "absoluto")]
    public void El_circuito_SILLA_manda_sobre_la_modalidad(string? circuito, string esperado) =>
        Assert.Equal([esperado], GruposCompeticion.DeTorneo("ABSOLUTO", "X OPEN FEKOOR BIZKAIA", circuito));
}
