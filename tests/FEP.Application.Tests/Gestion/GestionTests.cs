using FEP.Application.Comun;
using FEP.Application.Gestion;

namespace FEP.Application.Tests.Gestion;

/// <summary>Reglas de la gestión que no necesitan BD: orden de las destacadas, permisos del SFEP y códigos de acceso.</summary>
public sealed class GestionTests
{
    private sealed class RelojMovil : IReloj
    {
        public DateTimeOffset AhoraUtc { get; set; } = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
        public DateTimeOffset AhoraMadrid => AhoraUtc;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(AhoraUtc.UtcDateTime);
    }

    private static readonly UsuarioGestion Ana = new(44, "Ana", "ana@ejemplo.es", 0, ["7-1"]);

    [Theory]
    [InlineData(1, new[] { 9, 1, 2, 3 })]
    [InlineData(2, new[] { 1, 9, 2, 3 })]
    [InlineData(4, new[] { 1, 2, 3, 9 })]
    [InlineData(40, new[] { 1, 2, 3, 9 })]
    [InlineData(0, new[] { 1, 2, 3 })]
    public void Colocar_pone_la_noticia_en_su_posicion_y_numera_el_resto(int posicion, int[] esperado) =>
        Assert.Equal(esperado, NoticiasGestion.Colocar([1, 2, 3], 9, posicion));

    [Fact]
    public void Colocar_no_repite_una_noticia_que_ya_estaba() =>
        Assert.Equal([2, 1, 3], NoticiasGestion.Colocar([1, 2, 3], 2, 1));

    [Fact]
    public void Solo_las_opciones_con_modulo_dan_permiso()
    {
        Assert.Equal(["portal"], PermisosSfep.DeOpciones(["7-1 ", "3-2", "7-1"]));
        Assert.Empty(PermisosSfep.DeOpciones(["7-2", "1-1"]));
    }

    [Theory]
    [InlineData(0, "FEP")]
    [InlineData(13, "CAN")]
    [InlineData(8, "GAL")]
    [InlineData(5, null)]
    public void Cada_federacion_tiene_su_web_de_noticias(int federacion, string? site) =>
        Assert.Equal(site, WebsNoticias.DeFederacion(federacion));

    [Fact]
    public void El_codigo_caduca_a_los_diez_minutos()
    {
        var reloj = new RelojMovil();
        var retos = new RetosGestion(reloj);
        var (reto, codigo, _) = retos.Crear(Ana);
        reloj.AhoraUtc += RetosGestion.Vida;
        Assert.Equal(EstadoSesionGestion.NoCoincide, retos.Comprobar(reto, codigo).Estado);
    }

    [Fact]
    public void Un_codigo_nuevo_anula_el_anterior_del_mismo_usuario()
    {
        var retos = new RetosGestion(new RelojMovil());
        var (primero, codigo1, _) = retos.Crear(Ana);
        var (segundo, codigo2, _) = retos.Crear(Ana);
        Assert.Equal(EstadoSesionGestion.NoCoincide, retos.Comprobar(primero, codigo1).Estado);
        Assert.Equal(EstadoSesionGestion.Correcto, retos.Comprobar(segundo, codigo2).Estado);
    }

    [Fact]
    public void El_bloqueo_por_claves_equivocadas_se_levanta_a_la_media_hora()
    {
        var reloj = new RelojMovil();
        var retos = new RetosGestion(reloj);
        for (var i = 0; i < RetosGestion.FallosClave; i++)
        {
            retos.FalloClave("Ana");
        }
        Assert.True(retos.Bloqueado("ana"));
        reloj.AhoraUtc += RetosGestion.Bloqueo;
        Assert.False(retos.Bloqueado("ana"));
    }

    [Theory]
    [InlineData("ana.perez@padelfederacion.es", "a***@padelfederacion.es")]
    [InlineData("sinarroba", "***")]
    public void El_correo_se_ensena_medio_oculto(string email, string oculto) =>
        Assert.Equal(oculto, SesionGestion.Ocultar(email));

    [Theory]
    [InlineData("<p>Hola <b>mundo</b></p>", true)]
    [InlineData("<figure class=\"im\"><img src=\"https://www.padelfederacion.es/refs/Noticias/a.jpg\" alt=\"\" style=\"width:100%\"></figure>", true)]
    [InlineData("<p>Hablamos de «onclick» y de JavaScript sin dos puntos</p>", true)]
    [InlineData("<svg><circle/></svg>", false)]
    [InlineData("<p OnMouseOver=\"x()\">x</p>", false)]
    [InlineData("<a href=\"jav&#x61;script:x()\">x</a>", false)]
    [InlineData("<iframe srcdoc=\"x\" src=\"https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ\"></iframe>", false)]
    public void El_cuerpo_solo_admite_html_sin_codigo(string cuerpo, bool aceptable) =>
        Assert.Equal(aceptable, NoticiasGestion.CuerpoAceptable(cuerpo));
}
