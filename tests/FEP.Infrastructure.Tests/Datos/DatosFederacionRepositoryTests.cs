using FEP.Application.Federacion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de Datos_Federacion.asp (ficha y estadísticas) contra el SQL Server temporal; datos de 090 (año 2031).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class DatosFederacionRepositoryTests(BaseDatosPruebas bd)
{
    private const int Anio = 2031;

    private async Task<T> Usar<T>(Func<IDatosFederacionRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IDatosFederacionRepository>());
    }

    [FactConDocker]
    public async Task La_ficha_de_una_federacion_y_nada_fuera_de_0_a_99()
    {
        var madrid = await Usar(r => r.FichaAsync(13, default));

        Assert.Equal(
            new FichaFederacionFila(13, "Federación de Madrid (prueba)", "MAD", 13, "Presidencia de Prueba ", "Calle Inventada 13", "28013",
                "Madrid", "910000013", " ", "federacion@madrid.example", "https://federacion-madrid.example"),
            madrid);
        Assert.NotNull(await Usar(r => r.FichaAsync(0, default)));
        Assert.Null(await Usar(r => r.FichaAsync(150, default)));
        Assert.Null(await Usar(r => r.FichaAsync(7, default)));
    }

    [FactConDocker]
    public async Task El_total_de_Espania_cuenta_como_el_ASP()
    {
        var e = await Usar(r => r.EstadisticasAsync(0, Anio, default));

        // Jugadores: las cinco tramitadas con federación (la de 900207 no tiene); género y edad, también la de 900207.
        Assert.Equal(5, e.Jugadores);
        Assert.Equal((3, 3), (e.Masculino, e.Femenino));
        Assert.Equal((1, 1, 1, 2), (e.Menores, e.Sub23, e.Senior, e.Veteranos));
        // Técnicos y árbitros por la comunidad de la ficha; clubes renovados de comunidades con federación.
        Assert.Equal(2, e.Tecnicos);
        Assert.Equal(1, e.Arbitros);
        Assert.Equal(3, e.Clubes);
        Assert.Equal([new LicenciasFederacionFila(1, 3), new LicenciasFederacionFila(13, 2)], e.JugadoresPorFederacion.OrderBy(f => f.Federacion));
        Assert.Empty(e.Historial);
    }

    [FactConDocker]
    public async Task Una_federacion_cuenta_por_la_federacion_de_la_licencia()
    {
        var madrid = await Usar(r => r.EstadisticasAsync(13, Anio, default));
        var andalucia = await Usar(r => r.EstadisticasAsync(1, Anio, default));

        Assert.Equal((2, 2, 0, 2), (madrid.Jugadores, madrid.Tecnicos, madrid.Arbitros, madrid.Clubes));
        Assert.Equal((1, 1, 1, 1, 0, 0), (madrid.Masculino, madrid.Femenino, madrid.Menores, madrid.Sub23, madrid.Senior, madrid.Veteranos));
        Assert.Equal(
            [new HistorialLicenciasFila(2012, 50), new HistorialLicenciasFila(2029, 100), new HistorialLicenciasFila(2030, 120), new HistorialLicenciasFila(2031, 999)],
            madrid.Historial.OrderBy(h => h.Anio));

        Assert.Equal((3, 0, 1, 1), (andalucia.Jugadores, andalucia.Tecnicos, andalucia.Arbitros, andalucia.Clubes));
        Assert.Equal((2, 1, 0, 0, 1, 1), (andalucia.Masculino, andalucia.Femenino, andalucia.Menores, andalucia.Sub23, andalucia.Senior, andalucia.Veteranos));
        Assert.Equal([new HistorialLicenciasFila(2030, 80)], andalucia.Historial);
    }
}
