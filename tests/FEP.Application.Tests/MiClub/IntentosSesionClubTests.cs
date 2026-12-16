using FEP.Application.Comun;
using FEP.Application.MiClub;

namespace FEP.Application.Tests.MiClub;

/// <summary>Mi Club bloquea 1 hora tras 5 fallos (las claves antiguas de club son débiles); el resto sigue con 15 minutos.</summary>
public sealed class IntentosSesionClubTests
{
    private sealed class RelojMovil : IReloj
    {
        public DateTimeOffset AhoraUtc { get; set; } = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);
        public DateTimeOffset AhoraMadrid => AhoraUtc;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(AhoraUtc.UtcDateTime);
    }

    [Fact]
    public void Tras_cinco_fallos_el_club_queda_bloqueado_una_hora()
    {
        var reloj = new RelojMovil();
        var intentos = new IntentosSesionClub(reloj).Intentos;

        for (var i = 0; i < 4; i++)
        {
            intentos.Fallo(129026);
        }
        Assert.False(intentos.Bloqueada(129026));
        intentos.Fallo(129026);
        Assert.True(intentos.Bloqueada(129026));
        Assert.False(intentos.Bloqueada(129027));

        reloj.AhoraUtc = reloj.AhoraUtc.AddMinutes(59);
        Assert.True(intentos.Bloqueada(129026));

        reloj.AhoraUtc = reloj.AhoraUtc.AddMinutes(2);
        Assert.False(intentos.Bloqueada(129026));
    }

    [Fact]
    public void El_bloqueo_de_licencias_sigue_en_quince_minutos()
    {
        var reloj = new RelojMovil();
        var intentos = new FEP.Application.Competicion.IntentosClave(reloj);
        for (var i = 0; i < 5; i++)
        {
            intentos.Fallo(18163);
        }

        reloj.AhoraUtc = reloj.AhoraUtc.AddMinutes(16);

        Assert.Equal(TimeSpan.FromMinutes(15), intentos.Duracion);
        Assert.False(intentos.Bloqueada(18163));
    }
}
