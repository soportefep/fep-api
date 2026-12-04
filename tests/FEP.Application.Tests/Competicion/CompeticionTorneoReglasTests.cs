using FEP.Application.Comun;
using FEP.Application.Competicion;

namespace FEP.Application.Tests.Competicion;

/// <summary>Reglas de los cuadros públicos: nombres de ronda y jornada, visibilidad por el desglose y hora de Madrid.</summary>
public sealed class CompeticionTorneoReglasTests
{
    private static DesgloseFila Desglose(params (string Columna, object? Valor)[] columnas) =>
        new(columnas.ToDictionary(c => c.Columna, c => c.Valor, StringComparer.OrdinalIgnoreCase));

    [Theory]
    [InlineData(1, 3, "Jornada 1")]
    [InlineData(5, 3, "Jornada 5")]
    [InlineData(3, 4, "Jornada 2")]
    [InlineData(13, 4, "Partido 13")]   // fuera del rango de 4 parejas
    [InlineData(10, 5, "Jornada 5")]
    [InlineData(4, 6, "Jornada 2")]
    [InlineData(2, 8, "Partido 2")]
    public void Las_jornadas_de_grupo_siguen_la_regla_de_Cuadro_asp(int avance, int parejas, string esperado) =>
        Assert.Equal(esperado, ConsultarCompeticionTorneo.NombreJornada(avance, parejas));

    [Theory]
    [InlineData(1, "Final")]
    [InlineData(3, "Cuartos")]
    [InlineData(5, "Dieciseisavos")]
    [InlineData(12, "Ronda 12")]
    public void Las_rondas_tienen_su_nombre(int avance, string esperado) =>
        Assert.Equal(esperado, ConsultarCompeticionTorneo.NombreRonda(avance));

    [Fact]
    public void La_visibilidad_sigue_los_flags_del_desglose()
    {
        var d = Desglose(("VerPrimera", "S"), ("VerSegunda", "N "), ("VerLiguilla", "N"), ("VerGrupoB", "N"), ("Consola1", 1), ("Consola3", "0"));

        Assert.True(ConsultarCompeticionTorneo.Visible(null, "Final", 2));            // sin desglose, se muestra
        Assert.True(ConsultarCompeticionTorneo.Visible(d, "Final", 1));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Final", 2));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Liguilla", 1));          // solo «LIGUILLA» usa VerLiguilla
        Assert.True(ConsultarCompeticionTorneo.Visible(d, "GrupoA", 1));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "GrupoB", 1));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Consola", 1));            // consolación espejo
        Assert.True(ConsultarCompeticionTorneo.Visible(d, "Consola", 3));
        Assert.True(ConsultarCompeticionTorneo.Visible(d, "Final", 201));             // niveles sin columna: visibles
        Assert.False(ConsultarCompeticionTorneo.Visible(Desglose(("VerCuadros", "N")), "Final", 1));
    }

    [Fact]
    public void Las_horas_de_la_BD_llevan_el_desfase_de_Madrid_de_ese_dia()
    {
        Assert.Equal(TimeSpan.FromHours(1), HoraMadrid.ConDesfase(new DateTime(2027, 1, 12, 18, 30, 0)).Offset);
        Assert.Equal(TimeSpan.FromHours(2), HoraMadrid.ConDesfase(new DateTime(2027, 7, 11, 10, 0, 0)).Offset);
        Assert.Equal(new DateTime(2027, 7, 11, 10, 0, 0), HoraMadrid.ConDesfase(new DateTime(2027, 7, 11, 10, 0, 0, DateTimeKind.Utc)).DateTime);
    }

    [Theory]
    [InlineData("ABSOLUTO", "M", "Absoluta masculina")]
    [InlineData("Cat45", "F", "Categoría +45 años femenina")]
    [InlineData("SUB23", "X", "SUB23 mixta")]
    public void Los_nombres_de_categoria_son_legibles(string categoria, string genero, string esperado) =>
        Assert.Equal(esperado, ConsultarCompeticionTorneo.NombreCategoria(categoria, genero));
}
