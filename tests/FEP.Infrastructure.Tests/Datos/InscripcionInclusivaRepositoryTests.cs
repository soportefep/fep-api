using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de la inscripción inclusiva: ficha, licencia pendiente e inscripción en la misma transacción. Torneo 7471, que se borra al acabar.</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class InscripcionInclusivaRepositoryTests(BaseDatosPruebas bd) : IAsyncLifetime
{
    private const string Limpiar = """
        DELETE FROM dbo.SFEP_Inscripciones WHERE IdPrueba = 7471;
        DELETE FROM dbo.SFEP_Licencia WHERE IdFicha IN (SELECT IdFicha FROM dbo.SFEP_Fichas WHERE Apellido1 = 'Inclusivaprueba');
        DELETE FROM dbo.SFEP_Fichas WHERE Apellido1 = 'Inclusivaprueba';
        """;

    public Task InitializeAsync() => Soporte.Docker.Disponible ? Escalar(Limpiar) : Task.CompletedTask;

    public Task DisposeAsync() => Soporte.Docker.Disponible ? Escalar(Limpiar) : Task.CompletedTask;

    private async Task<object?> Escalar(string sql)
    {
        await using var conexion = new SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        await using var orden = new SqlCommand(sql, conexion);
        return await orden.ExecuteScalarAsync();
    }

    private async Task<T> Repo<T>(Func<IInscripcionInclusivaRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IInscripcionInclusivaRepository>());
    }

    private static NuevaInscripcionInclusiva Nueva(bool silla, int licencia, AltaLicenciaInclusiva? alta) => new(7471, silla, licencia, "00000023T",
        "Nuria", "Inclusivaprueba", null, new DateOnly(1995, 4, 13), "600000000", "nuria@ejemplo.invalid", 0, "ABSOLUTO", 1234, new DateTime(2031, 5, 21, 10, 0, 0), alta);

    [FactConDocker]
    public async Task En_silla_crea_ficha_y_licencia_pendiente_una_sola_vez_y_la_inscripcion_cuenta()
    {
        var alta = new AltaLicenciaInclusiva(null, 2031, 13, "F", false);
        var g = await Repo(r => r.GuardarAsync(Nueva(true, 0, alta), default));

        Assert.True(g.Id > 0);
        Assert.Equal($"7471-{g.Id}-1234", g.Codigo);
        var ficha = Assert.Single(await Repo(r => r.FichasAsync("00000023T", "x", "x", null, new DateOnly(1900, 1, 1), default)));
        Assert.Equal(("Nuria", new DateTime(1995, 4, 13)), (ficha.Nombre, ficha.FechaNac));
        Assert.True(ficha.Licencia > 0);
        Assert.Equal($"N|A|X|{ficha.Licencia}|0", await Escalar($"SELECT CONCAT(RTRIM(Borrado), '|', RTRIM(EstadoInscripcion), '|', RTRIM(Genero), '|', Jug1_Licencia, '|', Jug2_Licencia) FROM dbo.SFEP_Inscripciones WHERE IdInsc = {g.Id}"));
        Assert.Equal("PE|N|SILLA RUEDAS|0", await Escalar($"SELECT CONCAT(RTRIM(Estado), '|', RTRIM(Tramitado), '|', RTRIM(Categoria), '|', CAST(Precio AS int)) FROM dbo.SFEP_Licencia WHERE Tipo = 'J' AND IdFicha = {ficha.IdFicha}"));

        // Por el nombre y la fecha también se encuentra, y ni la misma alta ni la misma licencia se guardan dos veces.
        Assert.Single(await Repo(r => r.FichasAsync("00000001R", "nuria", "INCLUSIVAPRUEBA", null, new DateOnly(1995, 4, 13), default)));
        Assert.Equal(0, (await Repo(r => r.GuardarAsync(Nueva(true, 0, alta), default))).Id);
        Assert.Equal(0, (await Repo(r => r.GuardarAsync(Nueva(true, ficha.Licencia, null), default))).Id);
        Assert.Equal(1, await Escalar("SELECT COUNT(*) FROM dbo.SFEP_Inscripciones WHERE IdPrueba = 7471"));
        Assert.Equal(1, await Escalar("SELECT COUNT(*) FROM dbo.SFEP_Fichas WHERE Apellido1 = 'Inclusivaprueba'"));
    }

    [FactConDocker]
    public async Task Un_federado_es_el_jugador_2_y_el_1_queda_sin_licencia()
    {
        var g = await Repo(r => r.GuardarAsync(Nueva(false, 990201, null), default));
        Assert.Equal("0|990201|Nuria", await Escalar($"SELECT CONCAT(Jug1_Licencia, '|', Jug2_Licencia, '|', RTRIM(Jug2_Nombre)) FROM dbo.SFEP_Inscripciones WHERE IdInsc = {g.Id}"));
        Assert.NotEmpty(await Repo(r => r.ComunidadesAsync(default)));
        Assert.False(await Repo(r => r.EntreLosPrimerosAsync(990201, default)));
    }
}
