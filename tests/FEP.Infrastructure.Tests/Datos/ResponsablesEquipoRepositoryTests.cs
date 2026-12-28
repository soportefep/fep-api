using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>
/// SQL de la firma y los certificados del capitán/a, los coach y los jueces-árbitros contra el SQL Server temporal
/// (130-competicion-firma-responsables.sql; torneo por equipos 7221 y de parejas 7222).
/// </summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class ResponsablesEquipoRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<IResponsablesEquipoRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IResponsablesEquipoRepository>());
    }

    private async Task<object?> Escalar(string sql)
    {
        await using var conexion = new SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        await using var cmd = new SqlCommand(sql, conexion);
        return await cmd.ExecuteScalarAsync();
    }

    [FactConDocker]
    public async Task El_capitan_trae_el_codigo_del_equipo_y_el_dni_de_la_ficha_de_su_licencia()
    {
        var c = await Repo(r => r.CapitanAsync(72211, default));

        Assert.NotNull(c);
        Assert.Equal((RolResponsable.Capitan, 72211, 990201, "Rosa Firmada Prueba", "00000001R", "CodCap1"),
            (c.Rol, c.Id, c.Licencia, c.Nombre, c.Dni, c.Codigo));
        Assert.Equal((7221, "Cto. Equipos Responsables Prueba", 2031, "Equipo Responsables", true),
            (c.IdTorneo, c.Torneo, c.Anio, c.Equipo, c.Sorteado));
        Assert.Equal((new DateTime(2031, 6, 12), new DateTime(2031, 5, 20, 12, 0, 0)), (c.FechaInicio, c.FinInscripcion));

        var sinLicencia = await Repo(r => r.CapitanAsync(72212, default));
        Assert.Equal(((int?)null, (string?)null), (sinLicencia!.Licencia, sinLicencia.Dni));
        Assert.Null(await Repo(r => r.CapitanAsync(72213, default)));
    }

    [FactConDocker]
    public async Task El_coach_es_el_de_su_hueco_con_su_ficha_de_tecnico()
    {
        var uno = await Repo(r => r.CoachAsync(72211, 1, default));
        Assert.Equal((1, 990301, "Carmen Coach Prueba", "00000007F"), (uno!.Hueco, uno.Licencia, uno.Nombre, uno.Dni));
        var tres = await Repo(r => r.CoachAsync(72211, 3, default));
        Assert.Equal((990302, true), (tres!.Licencia, tres.Firmado));
        Assert.Null(await Repo(r => r.CoachAsync(72211, 2, default)));
    }

    [FactConDocker]
    public async Task El_arbitro_es_su_asignacion_no_borrada_y_la_clave_es_la_de_su_licencia()
    {
        var id = (int)(await Escalar("SELECT IdJuez FROM dbo.SFEP_Torneos_Jueces WHERE IdPrueba = 7221 AND Borrado = 'N'"))!;
        var borrado = (int)(await Escalar("SELECT IdJuez FROM dbo.SFEP_Torneos_Jueces WHERE IdPrueba = 7221 AND Borrado = 'S'"))!;

        var a = await Repo(r => r.ArbitroAsync(id, default));
        Assert.Equal((990311, "Ana Arbitro Prueba", "00000009D", 7221), (a!.Licencia, a.Nombre, a.Dni, a.IdTorneo));
        Assert.Null(await Repo(r => r.ArbitroAsync(borrado, default)));

        Assert.True(await Repo(r => r.ClaveCorrectaAsync(RolResponsable.Arbitro, 990311, "ClaveA1", default)));
        Assert.False(await Repo(r => r.ClaveCorrectaAsync(RolResponsable.Coach, 990311, "ClaveA1", default)));
        Assert.True(await Repo(r => r.ClaveCorrectaAsync(RolResponsable.Coach, 990301, "ClaveC1", default)));
        Assert.False(await Repo(r => r.ClaveCorrectaAsync(RolResponsable.Coach, 990301, "claveC1", default)));
    }

    [FactConDocker]
    public async Task Las_firmas_quedan_con_la_fecha_y_el_coach_firma_en_todos_sus_equipos_del_torneo()
    {
        var ahora = new DateTime(2031, 6, 1, 9, 30, 0);
        await Repo(async r =>
        {
            await r.FirmarCapitanAsync(72212, true, ahora, default);
            await r.FirmarCoachAsync(7221, 990301, false, ahora, default);
            return 0;
        });

        Assert.Equal("S|S|01/06/2031 09:30:00", await Escalar(
            "SELECT AceptaLOPDCapitan + '|' + AceptaFotosCapitan + '|' + FechaAceptacionCapitan FROM dbo.SFEP_Inscripciones_Equipos WHERE IdEquipo = 72212"));
        Assert.True((await Repo(r => r.CoachAsync(72211, 1, default)))!.Firmado);
        Assert.Equal("S|N", await Escalar("SELECT AceptaLOPDCoach2 + '|' + AceptaFotosCoach2 FROM dbo.SFEP_Inscripciones_Equipos WHERE IdEquipo = 72212"));
        // El equipo borrado no se toca.
        Assert.Equal(DBNull.Value, await Escalar("SELECT FechaAceptacionCoach FROM dbo.SFEP_Inscripciones_Equipos WHERE IdEquipo = 72213"));
    }

    [FactConDocker]
    public async Task El_coach_de_parejas_firma_en_todas_sus_parejas_del_torneo()
    {
        var c = await Repo(r => r.CoachParejaAsync(722201, 1, default));
        Assert.NotNull(c);
        Assert.Equal((RolResponsable.CoachPareja, 722201, 990301, "Carmen Coach Prueba", 7222, false),
            (c!.Rol, c.Id, c.Licencia, c.Nombre, c.IdTorneo, c.Firmado));
        Assert.Null(await Repo(r => r.CoachParejaAsync(722203, 1, default)));
        Assert.Null(await Repo(r => r.CoachParejaAsync(722204, 1, default)));
        Assert.True(await Repo(r => r.ClaveCorrectaAsync(RolResponsable.CoachPareja, 990301, "ClaveC1", default)));

        await Repo(async r =>
        {
            await r.FirmarCoachParejaAsync(7222, 990301, true, default);
            return 0;
        });

        Assert.Equal("S|S", await Escalar("SELECT AceptaLOPDCoach + '|' + AceptaFotosCoach FROM dbo.SFEP_Inscripciones WHERE IdInsc = 722202"));
        Assert.True((await Repo(r => r.CoachParejaAsync(722201, 1, default)))!.Firmado);
        Assert.Equal(DBNull.Value, await Escalar("SELECT AceptaFotosCoach FROM dbo.SFEP_Inscripciones WHERE IdInsc = 722204"));
    }

    [FactConDocker]
    public async Task El_segundo_coach_de_una_pareja_firma_en_su_puesto()
    {
        var c = await Repo(r => r.CoachParejaAsync(724501, 2, default));
        Assert.Equal((724501, 990346, "Segundo Coach Prueba", false), (c!.Id, c.Licencia, c.Nombre, c.Firmado));
        Assert.Null(await Repo(r => r.CoachParejaAsync(724501, 1, default)));   // esa pareja no tiene primer coach
        Assert.Null(await Repo(r => r.CoachParejaAsync(724503, 2, default)));   // ni esta segundo
        Assert.Null(await Repo(r => r.CoachParejaAsync(724504, 2, default)));   // borrada

        // 990345 es primera coach de una pareja y segunda de otra: firma cada una en su columna.
        await Repo(async r =>
        {
            await r.FirmarCoachParejaAsync(7245, 990345, true, default);
            return 0;
        });

        Assert.Equal("S|S", await Escalar("SELECT AceptaLOPDCoach2 + '|' + AceptaFotosCoach2 FROM dbo.SFEP_Inscripciones WHERE IdInsc = 724502"));
        Assert.Equal("S|S", await Escalar("SELECT AceptaLOPDCoach + '|' + AceptaFotosCoach FROM dbo.SFEP_Inscripciones WHERE IdInsc = 724505"));
        Assert.Equal(DBNull.Value, await Escalar("SELECT AceptaLOPDCoach2 FROM dbo.SFEP_Inscripciones WHERE IdInsc = 724505"));   // la del otro coach
        Assert.True((await Repo(r => r.CoachParejaAsync(724502, 2, default)))!.Firmado);
        Assert.False((await Repo(r => r.CoachParejaAsync(724505, 2, default)))!.Firmado);
    }
}
