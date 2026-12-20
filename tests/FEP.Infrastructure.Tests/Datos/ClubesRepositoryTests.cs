using FEP.Application.Clubes;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de clubes (reglas de la API antigua y búsqueda nueva) contra el SQL Server temporal con datos inventados.</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class ClubesRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<IClubesRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IClubesRepository>());
    }

    [FactConDocker]
    public async Task Clubes_Fed_sin_busqueda_filtra_por_Baja_y_ordena_por_Renovado_y_nombre()
    {
        var filas = await Repo(r => r.PorFederacionLegacyAsync(13, null, OrdenClubesLegacy.Nombre, false, default));

        // 0280004 está de baja. «NO ELEGIR» sigue aquí: lo quita el caso de uso, como el ASP.
        Assert.Equal(["0280001", "0280007", "0280006", "0280003", "0280005", "0280002"], filas.Select(f => f.IdClub.TrimEnd()));
    }

    [FactConDocker]
    public async Task Clubes_Fed_con_busqueda_filtra_por_Borrado_y_busca_tambien_en_la_provincia()
    {
        var filas = await Repo(r => r.PorFederacionLegacyAsync(13, "MADRID", OrdenClubesLegacy.Nombre, false, default));

        // Con búsqueda manda Borrado (no Baja): entra el 0280004 (de baja) y sale el 0280007 (borrado).
        Assert.Contains("0280004", filas.Select(f => f.IdClub.TrimEnd()));
        Assert.DoesNotContain("0280007", filas.Select(f => f.IdClub.TrimEnd()));
    }

    [FactConDocker]
    public async Task Clubes_Listado_excluye_bajas_e_independientes_y_ordena_por_nombre()
    {
        var filas = await Repo(r => r.ListadoLegacyAsync(28, null, default));

        Assert.Equal(["0280007", "0280001", "0280003", "0280005", "0280002"], filas.Select(f => f.IdClub.TrimEnd()));
    }

    [FactConDocker]
    public async Task Clubes_Cercanos_antiguo_incluye_bajas_y_el_nuevo_no()
    {
        var antiguo = await Repo(r => r.CercanosAsync(40.4168, -3.7038, 5, soloActivos: false, default));
        var nuevo = await Repo(r => r.CercanosAsync(40.4168, -3.7038, 5, soloActivos: true, default));

        Assert.Equal(["0280001", "0280004"], antiguo.Select(f => f.IdClub.TrimEnd()));
        Assert.Equal(["0280001"], nuevo.Select(f => f.IdClub.TrimEnd()));
        Assert.InRange(antiguo[1].Distancia, 0.3, 0.7);
    }

    [FactConDocker]
    public async Task Las_localidades_son_distintas_y_ordenadas()
    {
        var localidades = await Repo(r => r.LocalidadesAsync(28, soloActivos: false, default));

        Assert.Equal(["Alcobendas", "Madrid"], localidades);
    }

    [FactConDocker]
    public async Task La_ficha_trae_servicios_pistas_y_fotos_no_borradas_y_no_existe_si_esta_de_baja()
    {
        var (club, fotos) = await Repo(r => r.DetalleAsync("0280001", default));
        var (baja, _) = await Repo(r => r.DetalleAsync("0280004", default));

        Assert.NotNull(club);
        Assert.Equal("S", club.Clases);
        Assert.Equal(4, club.PistasCubCristal);
        Assert.Equal(["foto1.jpg", "foto2.jpg"], fotos);
        Assert.Null(baja);
    }

    [FactConDocker]
    public async Task Las_renovaciones_del_anio_salen_en_una_sola_consulta()
    {
        var renovaciones = await Repo(r => r.RenovacionesAsync(["0280001", "0280003", "0280005"], 2026, default));

        Assert.Equal("S", renovaciones["0280001"]);
        Assert.Equal("N", renovaciones["0280003"]);
        Assert.False(renovaciones.ContainsKey("0280005"));   // sin fila del año
    }

    [FactConDocker]
    public async Task La_busqueda_nueva_ignora_tildes_bajas_y_NO_ELEGIR_y_pagina()
    {
        var (total, filas) = await Repo(r => r.BuscarAsync(new FiltroClubes(13, null, null, "padel"), 0, 1, default));

        Assert.Equal(2, total);   // «Club de Pádel Ejemplo» y «PADEL CENTRO PRUEBA»
        Assert.Single(filas);
    }

    [FactConDocker]
    public async Task Solo_renovados_cuenta_y_pagina_los_que_tienen_la_afiliacion_del_anio_renovada()
    {
        var (total2026, filas2026) = await Repo(r => r.BuscarAsync(new FiltroClubes(null, 28, null, null, 2026), 0, 10, default));
        var (total2025, filas2025) = await Repo(r => r.BuscarAsync(new FiltroClubes(null, 28, null, null, 2025), 0, 10, default));

        Assert.Equal(2, total2026);   // 0280003 tiene la fila de 2026 con Renovado = 'N'
        Assert.Equal(["0280001", "0280002"], filas2026.Select(f => f.IdClub.TrimEnd(' ')));
        Assert.Equal(1, total2025);
        Assert.Equal("0280002", Assert.Single(filas2025).IdClub.TrimEnd(' '));
    }
}
