using FEP.Application.Competicion;

namespace FEP.Application.Tests.Competicion;

/// <summary>
/// Reglas de los jugadores, capitán/a y técnicos/as de un equipo (datoobs.asp, datocategoria.asp, datotecnicoobs.asp y
/// datocapitanobs.asp de la web actual), que ahora se comprueban en el servidor.
/// </summary>
public sealed class ReglasEquipoTests
{
    private const int Anio = 2026;
    private static readonly ReglasDesglose SinRestricciones = ReglasEquipo.Desglose([new(3, 20, 4, 0, 0, "S", "S", "S")]);

    private static FichaJugadorFila Ficha(
        int? anioLicencia = Anio, string? tramitado = "S", bool enOtroEquipo = false, DateTime? fechaNac = null, string genero = "M",
        bool sancionado = false, string espanol = "S", string autorizado = "N", string comunitario = "N", string residente = "N",
        string? clubLicencia = "0901001", string? clubNacional = null, int? comunidadClub = 9, bool vinculado = false,
        string? clubVinculado = null) =>
        new(123456, "ANA", "PRUEBA", null, "00000000T", fechaNac ?? new DateTime(1985, 3, 2), genero, null, null, "ESP", espanol,
            autorizado, comunitario, residente, anioLicencia, tramitado, clubLicencia, clubNacional, comunidadClub, vinculado,
            clubVinculado, sancionado, enOtroEquipo, null);

    private static string? Error(FichaJugadorFila? f, string genero = "M", ReglasDesglose? d = null, string clase = "CLUBES",
        string club = "0901001", int? comunidadFed = null, bool empresas = false) =>
        ReglasEquipo.ErrorJugador(f, Anio, genero, d ?? SinRestricciones, clase, club, comunidadFed, empresas);

    [Fact]
    public void Un_jugador_con_licencia_de_este_anio_del_club_del_equipo_vale() => Assert.Null(Error(Ficha()));

    [Fact]
    public void Licencia_que_no_existe_o_no_renovada()
    {
        Assert.Equal("No existe esta licencia", Error(null));
        Assert.Equal("No existe esta licencia", Error(Ficha(anioLicencia: null)));
        Assert.Equal("Licencia No Renovada", Error(Ficha(anioLicencia: Anio - 1)));
        Assert.Equal("Licencia No Renovada", Error(Ficha(tramitado: "N")));
    }

    [Fact]
    public void En_otro_equipo_sin_fecha_de_nacimiento_o_sancionado()
    {
        Assert.Equal("Inscrito en otro equipo", Error(Ficha(enOtroEquipo: true)));
        Assert.Equal("Fecha Nacimiento no disponible", Error(Ficha() with { FechaNac = null }));
        Assert.Equal("Jugador Sancionado", Error(Ficha(sancionado: true)));
    }

    [Theory]
    [InlineData("M", "F", "Error de género")]
    [InlineData("F", "M", "Error de género")]
    [InlineData("X", "F", null)]
    [InlineData("M", "M", null)]
    public void El_genero_del_jugador_tiene_que_ser_el_del_equipo(string equipo, string jugador, string? error) =>
        Assert.Equal(error, Error(Ficha(genero: jugador), genero: equipo));

    [Fact]
    public void Nacionalidad_y_autorizacion_de_la_FEP()
    {
        var sinComunitarios = ReglasEquipo.Desglose([new(null, null, null, null, null, "N", "S", "S")]);
        var sinExtranjeros = ReglasEquipo.Desglose([new(null, null, null, null, null, "S", "S", "N")]);
        Assert.Equal("Error de Nacionalidad", Error(Ficha(espanol: "N", comunitario: "S", autorizado: "S"), d: sinComunitarios));
        Assert.Equal("Error de Nacionalidad", Error(Ficha(espanol: "N", autorizado: "S"), d: sinExtranjeros));
        Assert.Null(Error(Ficha(espanol: "N", residente: "S", autorizado: "S"), d: sinExtranjeros));
        Assert.Equal("No autorizado FEP", Error(Ficha(espanol: "N", autorizado: "N")));
        Assert.Null(Error(Ficha(espanol: "N", autorizado: "S")));
    }

    [Fact]
    public void Anio_de_nacimiento_dentro_del_desglose()
    {
        var veteranos = ReglasEquipo.Desglose([new(null, null, null, 1920, 1986, "S", "S", "S")]);
        Assert.Null(Error(Ficha(fechaNac: new DateTime(1986, 12, 31)), d: veteranos));
        Assert.Equal("Error de Edad", Error(Ficha(fechaNac: new DateTime(1987, 1, 1)), d: veteranos));
    }

    [Fact]
    public void En_clubes_juega_por_su_club_nacional_o_el_de_su_licencia()
    {
        Assert.Equal("Club Competición distinto", Error(Ficha(clubLicencia: "0902002")));
        Assert.Equal("Club no disponible", Error(Ficha(clubLicencia: "--")));
        Assert.Null(Error(Ficha(clubLicencia: "0902002", clubNacional: "0901001")));
        Assert.Equal("Club Nacional distinto", Error(Ficha(clubNacional: "0903003")));
        Assert.Equal("Vinculado a otro club", Error(Ficha(vinculado: true, clubVinculado: "0904004")));
        Assert.Null(Error(Ficha(vinculado: true, clubVinculado: "0901001")));
    }

    [Fact]
    public void En_ligas_de_federaciones_el_club_de_su_licencia_tiene_que_ser_de_la_comunidad_de_la_federacion()
    {
        Assert.Null(Error(Ficha(comunidadClub: 9), clase: "AUTONOMICA", comunidadFed: 9));
        Assert.Equal("Licencia por otra Federación", Error(Ficha(comunidadClub: 13), clase: "AUTONOMICA", comunidadFed: 9));
    }

    [Fact]
    public void En_torneos_de_empresas_basta_con_que_exista()
    {
        Assert.Null(Error(Ficha(tramitado: "N", genero: "F"), empresas: true));
        Assert.Equal("No existe esta licencia", Error(null, empresas: true));
    }

    [Fact]
    public void El_desglose_junta_sus_filas()
    {
        var d = ReglasEquipo.Desglose(
        [
            new(3, 10, 6, 2010, 2017, "N", "S", "N"),
            new(5, 12, null, 2008, 2016, "N", "N", "S"),
        ]);
        Assert.Equal((5, 12, 6, 2008, 2017), (d.Minimo, d.Maximo, d.Puntuan, d.AnoMin, d.AnoMax));
        Assert.False(d.Comunitarios);
        Assert.True(d.Residentes);
        Assert.True(d.Extranjeros);

        var vacio = ReglasEquipo.Desglose([]);
        Assert.Equal((null, null, 0, null, null), (vacio.Minimo, vacio.Maximo, vacio.Puntuan, vacio.AnoMin, vacio.AnoMax));
        Assert.Null(ReglasEquipo.Desglose([new(null, null, null, 0, 2000, null, null, null), new(null, null, null, 1990, 2001, null, null, null)]).AnoMin);
    }

    [Theory]
    [InlineData(1992, null, "SEN")]
    [InlineData(1991, null, "CAT35")]
    [InlineData(1986, null, "CAT40")]
    [InlineData(1981, null, "CAT45")]
    [InlineData(1976, null, "CAT50")]
    [InlineData(1960, null, "CAT55")]
    [InlineData(2012, "INF", "INF")]
    public void Categoria_por_menores_o_por_edad(int nacido, string? menores, string categoria) =>
        Assert.Equal(categoria, ReglasEquipo.Categoria(new DateTime(nacido, 6, 1), menores, Anio));

    [Fact]
    public void Capitan_y_tecnicos()
    {
        Assert.Equal("No existe esta licencia", ReglasEquipo.ErrorPersona(null, tecnico: false));
        Assert.Equal("No existe ningún técnico con este número", ReglasEquipo.ErrorPersona(null, tecnico: true));
        Assert.Equal("Licencia no renovada", ReglasEquipo.ErrorPersona(new(5, "T", "LUIS", false, true), tecnico: true));
        Assert.Equal("No está inscrito en el Registro Nacional de Técnicos", ReglasEquipo.ErrorPersona(new(5, "T", "LUIS", true, false), tecnico: true));
        Assert.Null(ReglasEquipo.ErrorPersona(new(5, "J", "LUIS", true, false), tecnico: false));
    }
}
