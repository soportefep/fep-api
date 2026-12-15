using FEP.Application.Licencias;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>
/// Alta, renovación y pago de clubes contra el SQL Server temporal (122-licencias-clubes.sql), en compatibilidad 100 como la BD real.
/// La comunidad 17, la provincia 26 y los clubes 1626xxx son de estas pruebas y se borran al terminar cada una.
/// </summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class AltaClubesRepositoryTests(BaseDatosPruebas bd) : IAsyncLifetime
{
    private const string Anio = "2027";
    private object? _contador;

    private const string Limpiar = """
        DELETE FROM dbo.SFEP_Clubes_HistorialCambios;
        DELETE FROM dbo.SFEP_Clubes_Licencia WHERE IdClub LIKE '1626%';
        DELETE FROM dbo.SFEP_Clubes WHERE IdClub LIKE '1626%';
        DELETE FROM dbo.SFEP_Provincias WHERE IdProvincia = 26;
        DELETE FROM dbo.SFEP_Comunidades WHERE IdComunidad = 17;
        """;

    public async Task InitializeAsync()
    {
        if (!Soporte.Docker.Disponible)
        {
            return;
        }

        _contador = await bd.EscalarAsync("SELECT ContadorPasarela FROM dbo.SFEP_Federaciones WHERE IdFederacion = 0");
        await Sql(Limpiar);
        await Sql($"ALTER DATABASE {BaseDatosPruebas.NombreBd} SET COMPATIBILITY_LEVEL = 100;");
        await Sql("""
            UPDATE dbo.SFEP_Federaciones SET ContadorPasarela = 5000 WHERE IdFederacion = 0;
            INSERT INTO dbo.SFEP_Comunidades (IdComunidad, Comunidad, CodigoClub) VALUES (17, 'La Rioja', '16');
            INSERT INTO dbo.SFEP_Provincias (IdProvincia, Provincia, IdComunidad) VALUES (26, 'La Rioja', 17);
            INSERT INTO dbo.SFEP_Clubes (IdClub, Club, Localidad, Provincia, Comunidad, Baja, Independiente, CIF) VALUES
                ('1626001', 'CLUB UNO', 'LOGROÑO', 26, 17, 'N', 'N', 'B-12345674'),
                ('1626002', 'CLUB AL DÍA', 'HARO', 26, 17, 'N', NULL, NULL),
                ('1626003', 'CLUB DE BAJA', 'HARO', 26, 17, 'S', 'N', 'A58818501'),
                ('1626004', 'INDEPENDIENTE LA RIOJA', NULL, 26, 17, 'N', 'S', NULL);
            INSERT INTO dbo.SFEP_Clubes_Licencia (IdClub, [Año], Renovado, Estado) VALUES ('1626002', 2027, 'S', 'PA'), ('1626001', 2026, 'S', 'PA');
            """);
    }

    public async Task DisposeAsync()
    {
        if (!Soporte.Docker.Disponible)
        {
            return;
        }

        await Sql($"ALTER DATABASE {BaseDatosPruebas.NombreBd} SET COMPATIBILITY_LEVEL = 160;");
        await Sql(Limpiar + $" UPDATE dbo.SFEP_Federaciones SET ContadorPasarela = {_contador ?? "NULL"} WHERE IdFederacion = 0;");
    }

    private Task Sql(string sql) => BaseDatosPruebas.EjecutarAsync(bd.CadenaConexion, sql);

    private async Task<T> Repo<T>(Func<IAltaLicenciasRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IAltaLicenciasRepository>());
    }

    private Task<int?> Renovar(string id) => Repo(r => r.RenovarClubAsync(id, Anio, 100m, "Luis · 600000000 · luis@ejemplo.test", default));

    private static NuevoClub Nuevo(string nombre, string cif) => new(
        nombre, cif, "ANA PRUEBA", "LUIS PRUEBA", "CALLE 1", "HARO", "26200", 17, 26, "600000000", "club@ejemplo.test", "", 2, 0, 1, 0, 0);

    private Task<(ResultadoAltaClub Resultado, string IdClub, int Pedido)> Alta(string nombre, string cif) =>
        Repo(r => r.GuardarClubAsync(Nuevo(nombre, cif), Anio, 100m, "Luis · 600000000 · luis@ejemplo.test", default));

    private async Task<PedidoClubFila> Pedido(int pedido)
    {
        var p = await Repo(r => r.PedidoClubAsync(pedido, default));
        Assert.NotNull(p);
        return p;
    }

    private Task<object?> Cuota(string id) => bd.EscalarAsync(
        $"SELECT Estado + '|' + Renovado + '|' + FP + '|' + CAST(Importe AS varchar(20)) FROM dbo.SFEP_Clubes_Licencia WHERE IdClub = '{id}' AND [Año] = 2027");

    [FactConDocker]
    public async Task La_lista_lleva_los_clubes_de_la_comunidad_y_si_estan_al_dia()
    {
        var clubes = await Repo(r => r.ClubesAfiliablesAsync(17, Anio, default));
        Assert.Equal([("1626002", true), ("1626001", false)], clubes.Select(c => (c.IdClub, c.AlDia)));   // sin la baja ni el independiente
    }

    [FactConDocker]
    public async Task Renovar_deja_la_cuota_pendiente_y_pagarla_no_la_activa()
    {
        var pedido = await Renovar("1626001");
        Assert.Equal(5001, pedido);
        Assert.Equal("PE|N|P|100.00", await Cuota("1626001"));

        var p = await Pedido(5001);
        Assert.Equal(("1626001", "2027", "CLUB UNO", 100m, false, false), (p.IdClub, p.Anio, p.Club, p.Importe, p.EsAlta, p.Pagado));
        Assert.StartsWith("Luis · 600000000", p.Contacto, StringComparison.Ordinal);
        Assert.Null(await Repo(r => r.PedidoClubAsync(5999, default)));

        Assert.Equal(MarcaPagoClub.Pagado, await Repo(r => r.MarcarClubPagadoAsync(p, 5001, default)));
        Assert.Equal(MarcaPagoClub.Repetida, await Repo(r => r.MarcarClubPagadoAsync(p, 5001, default)));
        Assert.True((await Pedido(5001)).Pagado);
        Assert.Equal("PA|N|P|100.00", await Cuota("1626001"));   // «Renovado» lo marca la FEP
        Assert.Null(await Renovar("1626001"));
        Assert.Null(await Renovar("1626002"));
    }

    [FactConDocker]
    public async Task Reintentar_da_otro_pedido_y_si_se_pagan_los_dos_el_segundo_es_duplicado()
    {
        var (uno, dos) = ((await Renovar("1626001"))!.Value, (await Renovar("1626001"))!.Value);
        Assert.Equal(uno + 1, dos);
        Assert.Equal(1, await bd.EscalarAsync("SELECT COUNT(*) FROM dbo.SFEP_Clubes_Licencia WHERE IdClub = '1626001' AND [Año] = 2027"));

        var (p1, p2) = (await Pedido(uno), await Pedido(dos));
        Assert.Equal(MarcaPagoClub.Pagado, await Repo(r => r.MarcarClubPagadoAsync(p1, uno, default)));
        Assert.Equal(MarcaPagoClub.Duplicado, await Repo(r => r.MarcarClubPagadoAsync(p2, dos, default)));
    }

    [FactConDocker]
    public async Task Un_rechazo_se_anota_una_vez_y_se_puede_volver_a_pagar()
    {
        var pedido = (await Renovar("1626001"))!.Value;
        var p = await Pedido(pedido);
        for (var i = 0; i < 2; i++)
        {
            await Repo(async r =>
            {
                await r.AnotarRechazoClubAsync(p, pedido, "0190", default);
                return true;
            });
        }

        Assert.Equal(1, await bd.EscalarAsync("SELECT COUNT(*) FROM dbo.SFEP_Clubes_HistorialCambios WHERE Campo = 'Rechazo web' AND DatoAnterior = '0190'"));
        Assert.Equal("PE|N|P|100.00", await Cuota("1626001"));
        Assert.False((await Pedido(pedido)).Pagado);
        Assert.NotNull(await Renovar("1626001"));
    }

    [FactConDocker]
    public async Task El_alta_da_el_codigo_siguiente_y_guarda_el_club_sin_activar()
    {
        Assert.Equal((ResultadoAltaClub.Guardado, "1626005", 5001), await Alta("CLUB NUEVO", "G12345674"));

        Assert.Equal("N|N|26|3|2|1|G12345674|LUIS PRUEBA", await bd.EscalarAsync("""
            SELECT Renovado + '|' + Baja + '|' + CAST(Provincia AS varchar(5)) + '|' + CAST(NumPistas AS varchar(5)) + '|'
                 + CAST(PistasCubCristal AS varchar(5)) + '|' + CAST(PistasCubMuro AS varchar(5)) + '|' + CIF + '|' + Contacto
            FROM dbo.SFEP_Clubes WHERE IdClub = '1626005'
            """));
        Assert.Equal("PE|N|P|100.00", await Cuota("1626005"));
        Assert.True((await Pedido(5001)).EsAlta);

        // Si no paga, queda en la lista para renovarlo.
        Assert.Contains(await Repo(r => r.ClubesAfiliablesAsync(17, Anio, default)), c => c is { IdClub: "1626005", AlDia: false });
        Assert.Equal(5002, await Renovar("1626005"));
    }

    [FactConDocker]
    public async Task No_se_da_de_alta_un_club_que_ya_consta()
    {
        Assert.Equal(ResultadoAltaClub.Existe, (await Alta("OTRO NOMBRE", "B12345674")).Resultado);      // mismo CIF, escrito con guion
        Assert.Equal(ResultadoAltaClub.Existe, (await Alta("CLUB AL DIA", "G12345674")).Resultado);      // mismo nombre, sin tilde
        Assert.Equal(ResultadoAltaClub.DeBaja, (await Alta("OTRO NOMBRE", "A58818501")).Resultado);
        Assert.Equal(4, await bd.EscalarAsync("SELECT COUNT(*) FROM dbo.SFEP_Clubes WHERE IdClub LIKE '1626%'"));
        Assert.Equal(5000, await bd.EscalarAsync("SELECT ContadorPasarela FROM dbo.SFEP_Federaciones WHERE IdFederacion = 0"));
    }

    [FactConDocker]
    public async Task Las_peticiones_a_la_vez_no_se_pisan()
    {
        var altas = await Task.WhenAll(Enumerable.Range(1, 6).Select(i => Alta($"CLUB {i}", $"G0000000{i}")));
        Assert.Equal(["1626005", "1626006", "1626007", "1626008", "1626009", "1626010"], altas.Select(a => a.IdClub).Order(StringComparer.Ordinal));
        Assert.Equal(6, altas.Select(a => a.Pedido).Distinct().Count());

        // Redsys avisa por la notificación y por la vuelta a la web: solo una cuenta.
        var pedido = (await Renovar("1626001"))!.Value;
        var p = await Pedido(pedido);
        var marcas = await Task.WhenAll(Enumerable.Range(1, 4).Select(_ => Repo(r => r.MarcarClubPagadoAsync(p, pedido, default))));
        Assert.Single(marcas, m => m == MarcaPagoClub.Pagado);
        Assert.Equal(3, marcas.Count(m => m == MarcaPagoClub.Repetida));
    }
}
