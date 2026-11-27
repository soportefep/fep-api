using FEP.Application.Formacion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>El SQL de las convocatorias de formación, ejecutado contra el SQL Server temporal con datos inventados.</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class ConvocatoriasRepositoryTests(BaseDatosPruebas bd)
{
    private static readonly DateTime Ahora = new(2026, 11, 27, 12, 0, 0);

    private async Task<IReadOnlyList<ConvocatoriaFormacion>> Abiertas(IReadOnlyCollection<string> categorias)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await ambito.ServiceProvider.GetRequiredService<IConvocatoriasRepository>()
            .ObtenerAbiertasAsync(categorias, Ahora, CancellationToken.None);
    }

    [FactConDocker]
    public async Task Devuelve_solo_las_abiertas_de_la_FEP_no_borradas_y_en_plazo_ordenadas_por_tope()
    {
        var filas = await Abiertas(CategoriasFormacion.TodosLosValoresBd());

        Assert.Equal(["Juez Prueba", "Entrenador N2 Prueba", "Foco Prueba"], filas.Select(f => f.Titulo));
    }

    [FactConDocker]
    public async Task Filtra_por_los_valores_de_un_grupo()
    {
        var filas = await Abiertas(CategoriasFormacion.ValoresBd(CategoriaFormacion.Monitor));

        Assert.Equal(["Entrenador N2 Prueba"], filas.Select(f => f.Titulo));
    }

    [FactConDocker]
    public async Task Lee_las_fechas_y_los_textos_tal_como_estan_en_la_BD()
    {
        var juez = (await Abiertas(["Juez"])).Single();

        Assert.Equal(new DateTime(2026, 12, 10), juez.FechaInicio);
        Assert.Equal(new DateTime(2026, 11, 27, 12, 30, 0), juez.FechaInscripcion);
        Assert.Equal("ON LINE  ", juez.Lugar); // los espacios los quita el caso de uso, no el repositorio
    }
}
