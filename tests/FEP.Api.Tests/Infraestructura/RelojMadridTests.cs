using FEP.Application.Comun;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Infraestructura;

/// <summary>
/// El reloj registrado en la API convierte a hora peninsular española con el cambio de horario: +01:00 en invierno,
/// +02:00 en verano, y el día cambia a medianoche de Madrid, no de UTC.
/// </summary>
public sealed class RelojMadridTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }

    private IReloj RelojEn(DateTimeOffset utc) => fabrica
        .WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(new RelojFijo(utc))))
        .Services.GetRequiredService<IReloj>();

    [Fact]
    public void En_invierno_Madrid_va_una_hora_por_delante()
    {
        var reloj = RelojEn(new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero));

        Assert.Equal(13, reloj.AhoraMadrid.Hour);
        Assert.Equal(TimeSpan.FromHours(1), reloj.AhoraMadrid.Offset);
    }

    [Fact]
    public void En_verano_Madrid_va_dos_horas_por_delante()
    {
        var reloj = RelojEn(new DateTimeOffset(2026, 7, 15, 12, 0, 0, TimeSpan.Zero));

        Assert.Equal(14, reloj.AhoraMadrid.Hour);
        Assert.Equal(TimeSpan.FromHours(2), reloj.AhoraMadrid.Offset);
    }

    [Fact]
    public void El_dia_cambia_a_medianoche_de_Madrid()
    {
        // 22:30 UTC del 15 de julio = 00:30 del 16 de julio en Madrid.
        var reloj = RelojEn(new DateTimeOffset(2026, 7, 15, 22, 30, 0, TimeSpan.Zero));

        Assert.Equal(new DateOnly(2026, 7, 16), reloj.HoyMadrid);
    }
}
