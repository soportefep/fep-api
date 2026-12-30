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
        var d = Desglose(("VerPrimera", "S"), ("VerSegunda", "N "), ("VerLiguilla", "N"), ("VerGrupoA", "S"), ("VerGrupoB", "N"), ("Consola1", 1), ("VerTerceraC", "S"), ("Consola6", 1));

        Assert.True(ConsultarCompeticionTorneo.Visible(null, "Final", 2));            // sin desglose, se muestra
        Assert.True(ConsultarCompeticionTorneo.Visible(d, "Final", 1));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Final", 2));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Liguilla", 1));          // solo «LIGUILLA» usa VerLiguilla
        Assert.True(ConsultarCompeticionTorneo.Visible(d, "GrupoA", 1));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "GrupoB", 1));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Consola", 1));            // sin publicar (VerPrimeraC vacío)
        Assert.True(ConsultarCompeticionTorneo.Visible(d, "Consola", 3));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Consola", 6));            // consolación espejo de un nivel sin Ver…C
        Assert.True(ConsultarCompeticionTorneo.Visible(d, "Final", 201));             // niveles sin columna: visibles
        Assert.False(ConsultarCompeticionTorneo.Visible(Desglose(("VerCuadros", "N")), "Final", 1));
    }

    /// <summary>Equipos: grupos sin cuadro final (27761, masculino). Camp_Equipos.asp los enseña solo con su VerGrupo….</summary>
    [Fact]
    public void Por_equipos_los_grupos_no_dependen_del_cuadro_final()
    {
        var d = Desglose(("VerPrimera", "N"), ("VerGrupoA", "S"), ("VerGrupoB", "N"), ("VerLiguilla", "N"));

        Assert.True(ConsultarCompeticionTorneo.Visible(d, "GrupoA", 1, equipos: true));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "GrupoB", 1, equipos: true));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Final", 1, equipos: true));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Liguilla", 1, equipos: true));
    }

    /// <summary>Parejas: Camp_Parejas*.asp enseña cada grupo solo con su VerGrupo… = «S», haya cuadro final o no (18500).</summary>
    [Fact]
    public void Por_parejas_los_grupos_dependen_de_su_casilla_y_no_del_cuadro_final()
    {
        var d = Desglose(("VerPrimera", "N"), ("VerSegunda", "N"), ("VerGrupoA", "S"), ("VerGrupoB", "N"), ("VerGrupoC", "n"));

        Assert.True(ConsultarCompeticionTorneo.Visible(d, "GrupoA", 1));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "GrupoB", 1));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "GrupoC", 1));   // hay alguna «n» en minúscula (24135)
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "GrupoD", 1));   // sin marcar: aún no publicado
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Final", 1));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "GrupoA", 2));   // los de otros niveles, además, con el suyo
        Assert.False(ConsultarCompeticionTorneo.Visible(Desglose(("VerPrimera", "S"), ("VerGrupoA", "N")), "GrupoA", 1));
        Assert.False(ConsultarCompeticionTorneo.Visible(Desglose(("VerCuadros", "N"), ("VerGrupoA", "S")), "GrupoA", 1));
    }

    /// <summary>Copa de Ligas de Veteranos (28854): liguillas de los niveles 2–4 y consolaciones por equipos con Ver…C.</summary>
    [Fact]
    public void Por_equipos_salen_las_liguillas_de_cada_nivel_y_las_consolaciones_con_su_VerC()
    {
        var d = Desglose(("VerPrimera", "S"), ("VerCuarta", "N"), ("VerLiguilla", "N"), ("VerLiguilla2", "S"), ("VerLiguilla3", "N"),
            ("VerPrimeraC", "S"), ("VerSegundaC", "N"), ("VerCuartaC", "S"), ("Consola1", 1), ("Consola4", 1));

        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Liguilla", 1, equipos: true));
        Assert.True(ConsultarCompeticionTorneo.Visible(d, "Liguilla", 2, equipos: true));   // antes la tapaba VerLiguilla
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Liguilla", 3, equipos: true));
        Assert.True(ConsultarCompeticionTorneo.Visible(d, "Consola", 1, equipos: true));     // VerPrimeraC = S aunque sea «espejo»
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Consola", 2, equipos: true));
        Assert.True(ConsultarCompeticionTorneo.Visible(d, "Consola", 4, equipos: true));     // aunque el cuadro final (VerCuarta) esté oculto
    }

    /// <summary>Parejas (28412, 28518, 28612): la consolación sale con Ver…C = «S», aunque sea «espejo», y nunca sin publicar.</summary>
    [Fact]
    public void Por_parejas_la_consolacion_sale_solo_si_esta_publicada()
    {
        var d = Desglose(("VerPrimera", "S"), ("VerSegunda", "N"), ("VerPrimeraC", "S "), ("VerSegundaC", "S"), ("VerTerceraC", "N"),
            ("VerPreviaC", "S"), ("Consola1", 1), ("Consola2", 1), ("ConsolaPrevia", 1));

        Assert.True(ConsultarCompeticionTorneo.Visible(d, "Consola", 1));
        Assert.True(ConsultarCompeticionTorneo.Visible(d, "Consola", 2));                    // aunque el cuadro final esté oculto
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Consola", 3));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Consola", 4));                   // sin marcar: aún no publicada
        Assert.True(ConsultarCompeticionTorneo.Visible(d, "Consola", 21));
        Assert.False(ConsultarCompeticionTorneo.Visible(d, "Consola", 31));
    }

    [Theory]
    [InlineData("Consola", false, true)]      // vacía y partida en A y B: no se enseña
    [InlineData("Consola", true, false)]
    [InlineData("ConsolaA", false, false)]
    [InlineData("FinalA", false, false)]
    public void La_consolacion_vacia_partida_en_A_y_B_no_se_ensena(string fase, bool conParejas, bool oculta)
    {
        Assert.Equal(oculta, ConsultarCompeticionTorneo.ConsolacionPartidaVacia(fase, ["FinalA", "FinalB", "Consola   ", "ConsolaA ", "ConsolaB"], conParejas));
        Assert.False(ConsultarCompeticionTorneo.ConsolacionPartidaVacia(fase, ["Final", "Consola"], conParejas));   // sin partir, sí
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

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=L34o95OpQMo", "L34o95OpQMo")]
    [InlineData("https://www.youtube.com/watch?feature=share&v=L34o95OpQMo&t=10", "L34o95OpQMo")]
    [InlineData("https://youtu.be/L34o95OpQMo?si=abc", "L34o95OpQMo")]
    [InlineData("https://www.youtube.com/live/L34o95OpQMo", "L34o95OpQMo")]
    [InlineData("<iframe src=\"https://www.youtube-nocookie.com/embed/L34o95OpQMo?si=x\"></iframe>", "L34o95OpQMo")]
    [InlineData("https://www.youtube.com/@FedEspPadel", null)]
    [InlineData("https://vimeo.com/12345678901", null)]
    [InlineData("   ", null)]
    public void El_video_de_la_gestion_se_reduce_a_un_enlace_de_YouTube(string texto, string? id) =>
        Assert.Equal(id is null ? null : "https://www.youtube.com/watch?v=" + id, ConsultarFichaTorneo.VideoYoutube(texto));
}
