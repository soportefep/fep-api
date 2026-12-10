using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL del calendario de la web (Calendario.asp) contra el SQL Server temporal; datos de 040 y 095.</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class CalendarioRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Usar<T>(Func<ICalendarioRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<ICalendarioRepository>());
    }

    [FactConDocker]
    public async Task Los_anios_son_los_visibles_de_la_federacion()
    {
        Assert.Equal([2031, 2030], await Usar(r => r.AniosAsync(0, default)));
        Assert.Equal([2026, 2025], await Usar(r => r.AniosAsync(13, default)));
        Assert.Empty(await Usar(r => r.AniosAsync(7, default)));
    }

    [FactConDocker]
    public async Task Las_pruebas_visibles_con_fecha_por_fecha_e_id()
    {
        var pruebas = await Usar(r => r.PruebasAsync(0, 2031, null, default));

        Assert.Equal(["Con enlace almohadilla", "Open FEP 2031 ", "Menores mismo día"], pruebas.Select(p => p.Campeonato));
        Assert.Equal(new PruebaCalendarioFila(7, new DateTime(2031, 3, 10), new DateTime(2031, 3, 12), "Open FEP 2031 ", 1,
            "Absoluto (prueba)", "Madrid ", 500, "Previo.asp?id=500"), pruebas[1]);
        Assert.Equal("Categoría Menores", pruebas[2].Categoria);   // sin TextoCategoria: la clave
        Assert.Equal(["Menores mismo día"], (await Usar(r => r.PruebasAsync(0, 2031, 2, default))).Select(p => p.Campeonato));

        // 040: la oculta y la que no tiene fecha de inicio no salen.
        Assert.Equal(["Copa Menores", "Campeonato Autonómico Absoluto"], (await Usar(r => r.PruebasAsync(13, 2026, null, default))).Select(p => p.Campeonato));
    }

    [FactConDocker]
    public async Task Los_ficheros_y_las_categorias()
    {
        Assert.Equal(new ArchivoCalendarioFila("calendario fep.pdf", new DateTime(2031, 1, 15, 10, 0, 0), "licitacion.pdf",
            "https://externo.example/cal.pdf", "S"), await Usar(r => r.ArchivoAsync(default)));
        Assert.Equal([new CategoriaCalendarioFila(1, "ABSOLUTO", "Absoluto (prueba)"), new CategoriaCalendarioFila(2, "Categoría Menores", null)],
            await Usar(r => r.CategoriasAsync(default)));
    }
}
