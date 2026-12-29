using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>
/// SQL de la inscripción inclusiva: ficha, licencia pendiente e inscripción en la misma transacción. En una base propia, con
/// copia de las tablas que usa: en la real <c>IdFicha</c> no se numera sola (lo escribe la aplicación, como el ASP) y las
/// fichas y licencias tienen columnas que el esquema de pruebas no necesitaba. En compatibilidad 100, como la real.
/// </summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class InscripcionInclusivaRepositoryTests(BaseDatosPruebas bd) : IAsyncLifetime
{
    private const string Base = "FEP_Pruebas_Inclusiva";
    private const string Origen = BaseDatosPruebas.NombreBd + ".dbo.";

    // El UNION ALL quita la numeración automática de IdFicha.
    private const string Tablas = $"""
        SELECT * INTO dbo.SFEP_Fichas FROM (SELECT * FROM {Origen}SFEP_Fichas UNION ALL SELECT * FROM {Origen}SFEP_Fichas WHERE 1 = 0) AS f;
        SELECT * INTO dbo.SFEP_Licencia FROM {Origen}SFEP_Licencia;
        SELECT * INTO dbo.SFEP_Inscripciones FROM {Origen}SFEP_Inscripciones;
        SELECT * INTO dbo.SFEP_Sanciones FROM (SELECT IdFicha, InhabilitaNacional, FechaInhabiltaNacional FROM {Origen}SFEP_Sanciones) AS s;
        SELECT * INTO dbo.SFEP_Clubes FROM {Origen}SFEP_Clubes;
        SELECT * INTO dbo.SFEP_Federaciones FROM {Origen}SFEP_Federaciones;
        SELECT * INTO dbo.SFEP_Comunidades FROM {Origen}SFEP_Comunidades;
        SELECT * INTO dbo.SFEP_RankingFinal FROM {Origen}SFEP_RankingFinal;
        ALTER TABLE dbo.SFEP_Fichas ADD Menor char(1) NULL, AfiliadoFIP char(1) NULL, DobleNacionalidad char(1) NULL, ModUsuario int NULL,
            Apellidos varchar(200) NULL, ResidenciaPermanente char(1) NULL;
        ALTER TABLE dbo.SFEP_Licencia ADD FechaRenovacion datetime NULL, FP varchar(5) NULL, Estado varchar(5) NULL, FechaCambioEstado datetime NULL,
            FechaTramitado datetime NULL, Modfecha datetime NULL, ModUsuario int NULL, Inhabilitada char(1) NULL, OrderPasarela int NULL;
        """;

    private string Cadena => new SqlConnectionStringBuilder(bd.CadenaConexion) { InitialCatalog = Base }.ConnectionString;

    public async Task InitializeAsync()
    {
        if (Soporte.Docker.Disponible)
        {
            await BorrarAsync();
            await BaseDatosPruebas.EjecutarAsync(bd.CadenaConexion, $"CREATE DATABASE {Base} COLLATE Modern_Spanish_CI_AS;");
            await BaseDatosPruebas.EjecutarAsync(bd.CadenaConexion, $"ALTER DATABASE {Base} SET COMPATIBILITY_LEVEL = 100;");
            await BaseDatosPruebas.EjecutarAsync(Cadena, Tablas);
        }
    }

    public Task DisposeAsync() => Soporte.Docker.Disponible ? BorrarAsync() : Task.CompletedTask;

    private Task BorrarAsync()
    {
        SqlConnection.ClearAllPools();
        return BaseDatosPruebas.EjecutarAsync(bd.CadenaConexion,
            $"IF DB_ID('{Base}') IS NOT NULL BEGIN ALTER DATABASE {Base} SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE {Base}; END;");
    }

    private async Task<object?> Escalar(string sql)
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var orden = new SqlCommand(sql, conexion);
        return await orden.ExecuteScalarAsync();
    }

    private async Task<T> Repo<T>(Func<IInscripcionInclusivaRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = Cadena })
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
        Assert.Equal(ficha.IdFicha, Assert.Single(await Repo(r => r.FichasAsync("23T", "x", "x", null, new DateOnly(1900, 1, 1), default))).IdFicha);   // sin los ceros
        Assert.True(ficha.Licencia > 0);
        Assert.False(ficha.Sancionada);
        await Escalar($"INSERT INTO dbo.SFEP_Sanciones (IdFicha, InhabilitaNacional) VALUES ({ficha.IdFicha}, 'S');");
        Assert.True(Assert.Single(await Repo(r => r.FichasAsync("00000023T", "x", "x", null, new DateOnly(1900, 1, 1), default))).Sancionada);
        Assert.Equal($"N|A|X|{ficha.Licencia}|0", await Escalar($"SELECT CONCAT(RTRIM(Borrado), '|', RTRIM(EstadoInscripcion), '|', RTRIM(Genero), '|', Jug1_Licencia, '|', Jug2_Licencia) FROM dbo.SFEP_Inscripciones WHERE IdInsc = {g.Id}"));
        Assert.Equal("PE|N|SILLA RUEDAS|0", await Escalar($"SELECT CONCAT(RTRIM(Estado), '|', RTRIM(Tramitado), '|', RTRIM(Categoria), '|', CAST(Precio AS int)) FROM dbo.SFEP_Licencia WHERE Tipo = 'J' AND IdFicha = {ficha.IdFicha}"));

        // Por el nombre y la fecha también se encuentra, y ni la misma alta ni la misma licencia se guardan dos veces.
        Assert.Single(await Repo(r => r.FichasAsync("00007471X", "nuria", "INCLUSIVAPRUEBA", null, new DateOnly(1995, 4, 13), default)));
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
