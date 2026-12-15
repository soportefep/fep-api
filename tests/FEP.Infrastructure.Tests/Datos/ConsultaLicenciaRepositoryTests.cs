using FEP.Application.Licencias;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de «Consultar tu licencia» contra el SQL Server temporal (121-licencias-consulta.sql; licencias 9912xx, inventadas).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class ConsultaLicenciaRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<IConsultaLicenciaRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<IConsultaLicenciaRepository>());
    }

    /// <summary>Una ficha nueva, con licencia de jugador de 2025 y 2026; devuelve su IdFicha.</summary>
    private async Task<int> Crear(int licencia, string torneoNac = "")
    {
        await BaseDatosPruebas.EjecutarAsync(bd.CadenaConexion, $"""
            INSERT INTO dbo.SFEP_Fichas (LicenciaJugador, LicenciaTecnico, Nombre, Apellido1, Genero, FechaNac, ClaveMod, EnvioEmail, FP, IBAN, Banco, Oficina, DC, Cuenta)
            VALUES ({licencia}, {licencia + 1}, 'Clara', 'Consulta', 'F', '02/03/1990', 'ClaveVieja', 'S', 'D', 'ES00', '0000', '1111', '22', '3333334567');
            INSERT INTO dbo.SFEP_Licencia (IdFicha, IdLicencia, [Año], Tipo, Tramitado, ClubLicencia, ClubNacional, TorneoNac)
            SELECT IdFicha, {licencia}, a.Ano, 'J', 'S', '0280001', '0280001', '{torneoNac}'
            FROM dbo.SFEP_Fichas CROSS JOIN (SELECT 2025 AS Ano UNION ALL SELECT 2026) AS a WHERE LicenciaJugador = {licencia};
            """);
        return (int)(await bd.EscalarAsync($"SELECT IdFicha FROM dbo.SFEP_Fichas WHERE LicenciaJugador = {licencia}"))!;
    }

    private async Task<int> Historial(int id) =>
        (int)(await bd.EscalarAsync($"SELECT COUNT(*) FROM dbo.SFEP_HistorialCambios WHERE IdFicha = {id}"))!;

    [FactConDocker]
    public async Task Se_entra_con_cualquiera_de_sus_licencias_y_la_clave_exacta()
    {
        var id = await Crear(991201);

        Assert.Equal(id, await Repo(r => r.AccesoAsync(991201, "ClaveVieja", default)));
        Assert.Equal(id, await Repo(r => r.AccesoAsync(991202, "ClaveVieja", default)));
        Assert.Null(await Repo(r => r.AccesoAsync(991201, "clavevieja", default)));
        Assert.Null(await Repo(r => r.AccesoAsync(991299, "ClaveVieja", default)));
    }

    [FactConDocker]
    public async Task Lee_la_ficha_su_ultima_licencia_y_sus_sanciones()
    {
        var id = await Crear(991211);
        await BaseDatosPruebas.EjecutarAsync(bd.CadenaConexion, $"""
            INSERT INTO dbo.SFEP_Sanciones (IdFicha, FechaSancion, InhabilitaNacional, InhabilitaProvincial) VALUES ({id}, '15/02/2026', 'S', 'N');
            INSERT INTO dbo.SFEP_TiposSanciones (IdSancion, Sancion) SELECT IdSancion, 'No presentado' FROM dbo.SFEP_Sanciones WHERE IdFicha = {id};
            """);

        var ficha = await Repo(r => r.FichaAsync(id, default));
        var licencia = Assert.Single(await Repo(r => r.LicenciasAsync(id, 2026, default)));
        var sancion = Assert.Single(await Repo(r => r.SancionesAsync(id, default)));

        Assert.Equal(("Clara", new DateTime(1990, 3, 2), "ES000000111122" + "3333334567"), (ficha!.Nombre, ficha.FechaNac, ficha.Cuenta));
        Assert.Equal(("J", 2026, "S", "Club de Pádel Ejemplo"), (licencia.Tipo, licencia.Anio, licencia.Tramitado, licencia.ClubNacional));
        Assert.Equal((new DateTime(2026, 2, 15), "No presentado"), (sancion.Fecha, sancion.Sancion));
        Assert.Empty(await Repo(r => r.InscripcionesAsync(991211, new DateOnly(2026, 1, 1), default)));
        Assert.Empty(await Repo(r => r.HistoricoAsync(991211, 100, default)));
    }

    [FactConDocker]
    public async Task Guarda_los_cambios_solo_en_la_licencia_del_ano_y_los_apunta_en_el_historial()
    {
        var id = await Crear(991221);
        Assert.True(await Repo(r => r.GuardarAsync(id, 2026, new("ClaveNueva", false, new("0280002", "PADEL CENTRO PRUEBA", null)), default)));

        Assert.Equal(id, await Repo(r => r.AccesoAsync(991221, "ClaveNueva", default)));
        Assert.Equal("N", (await Repo(r => r.FichaAsync(id, default)))!.EnvioEmail);
        Assert.Equal("0280002", await bd.EscalarAsync($"SELECT ClubNacional FROM dbo.SFEP_Licencia WHERE IdLicencia = 991221 AND [Año] = 2026"));
        Assert.Equal("0280001", await bd.EscalarAsync($"SELECT ClubNacional FROM dbo.SFEP_Licencia WHERE IdLicencia = 991221 AND [Año] = 2025"));
        Assert.Equal(3, await Historial(id));
        Assert.Equal("****", await bd.EscalarAsync($"SELECT DatoNuevo FROM dbo.SFEP_HistorialCambios WHERE IdFicha = {id} AND Campo = 'Clave Acceso Web'"));

        // Guardar lo mismo otra vez no apunta nada.
        Assert.True(await Repo(r => r.GuardarAsync(id, 2026, new("ClaveNueva", false, new("0280002", "PADEL CENTRO PRUEBA", null)), default)));
        Assert.Equal(3, await Historial(id));
    }

    [FactConDocker]
    public async Task Si_ya_ha_jugado_con_un_equipo_no_guarda_nada()
    {
        var id = await Crear(991231, "812");
        Assert.False(await Repo(r => r.GuardarAsync(id, 2026, new("ClaveNueva", false, new("0280002", "PADEL CENTRO PRUEBA", null)), default)));

        Assert.Equal(id, await Repo(r => r.AccesoAsync(991231, "ClaveVieja", default)));
        Assert.Equal(0, await Historial(id));
    }

    [FactConDocker]
    public async Task Solo_se_cambia_de_un_club_a_otro_una_vez_al_ano()
    {
        var anio = DateTime.Today.Year;
        var id = await Crear(991241);
        await BaseDatosPruebas.EjecutarAsync(bd.CadenaConexion, $"""
            UPDATE dbo.SFEP_Licencia SET [Año] = {anio} WHERE IdLicencia = 991241 AND [Año] = 2026;
            INSERT INTO dbo.SFEP_HistorialCambios (IdFicha, Campo, DatoAnterior, DatoNuevo, modFecha, ModQuien) VALUES
                ({id}, 'Club Nacional', 'OTRO', 'CLUB', '10/02/{anio - 1} 10:00:00', 48), ({id}, 'Club Nacional', '', 'CLUB', '10/02/{anio} 10:00:00', 48);
            """);
        Assert.Equal(new UsoClubFila(false, null), await Repo(r => r.UsoClubAsync(id, anio, default)));   // ni el del año pasado ni elegir el primero

        Assert.True(await Repo(r => r.GuardarAsync(id, anio, new(null, null, new("0280002", "PADEL CENTRO PRUEBA", null)), default)));
        Assert.NotNull((await Repo(r => r.UsoClubAsync(id, anio, default))).UltimoCambio);
        Assert.False(await Repo(r => r.GuardarAsync(id, anio, new(null, null, new("0280001", "CLUB", null)), default)));
        Assert.Equal("0280002", await bd.EscalarAsync($"SELECT ClubNacional FROM dbo.SFEP_Licencia WHERE IdLicencia = 991241 AND [Año] = {anio}"));
    }

    [FactConDocker]
    public async Task Queda_ligado_al_puntuar_o_jugar_aunque_la_gestion_no_lo_haya_fijado()
    {
        var id = await Crear(991251);
        await BaseDatosPruebas.EjecutarAsync(bd.CadenaConexion, """
            INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdFederacion, Torneo, [Año], ModalidadTorneo, Borrado, Visible) VALUES (991250, 0, 'Campeonato', 2026, 'ABSOLUTO', 'N', 'S');
            INSERT INTO dbo.SFEP_Inscripciones_Equipos (IdEquipo, IdPrueba, Equipo, Borrado) VALUES (991250, 991250, '0280001', 'N');
            INSERT INTO dbo.SFEP_Inscripciones_Equipos_Jugadores (IdEquipo, NumLicencia, Borrado) VALUES (991250, 991251, 'N');
            """);
        Assert.False((await Repo(r => r.UsoClubAsync(id, 2026, default))).EnEquipo);   // solo figurar en la lista no liga

        await BaseDatosPruebas.EjecutarAsync(bd.CadenaConexion, "UPDATE dbo.SFEP_Inscripciones_Equipos_Jugadores SET Puntua = 'S' WHERE NumLicencia = 991251;");
        Assert.True((await Repo(r => r.UsoClubAsync(id, 2026, default))).EnEquipo);
        Assert.False((await Repo(r => r.UsoClubAsync(id, 2025, default))).EnEquipo);
        Assert.False(await Repo(r => r.GuardarAsync(id, 2026, new(null, null, new("0280002", "PADEL CENTRO PRUEBA", null)), default)));

        await BaseDatosPruebas.EjecutarAsync(bd.CadenaConexion, """
            UPDATE dbo.SFEP_Inscripciones_Equipos_Jugadores SET Puntua = 'N' WHERE NumLicencia = 991251;
            INSERT INTO dbo.SFEP_Torneos_ResultadosEquipos (IdPrueba, Equipo2_Lic1) VALUES (991250, 991251);
            """);
        Assert.True((await Repo(r => r.UsoClubAsync(id, 2026, default))).EnEquipo);
    }
}
