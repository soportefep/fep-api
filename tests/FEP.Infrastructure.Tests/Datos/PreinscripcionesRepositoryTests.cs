using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>
/// SQL de la preinscripción de clubes contra el SQL Server temporal (115-competicion-equipos-eliminar.sql). Cada prueba
/// crea su torneo (7451) y lo borra al acabar, para no cambiar los listados que cuentan otras pruebas.
/// </summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class PreinscripcionesRepositoryTests(BaseDatosPruebas bd) : IAsyncLifetime
{
    private const int Torneo = 7451;
    private const string Limpiar = """
        DELETE FROM dbo.SFEP_TorneosEquipos_Acesso WHERE IdPrueba = 7451;
        DELETE FROM dbo.SFEP_Torneos_Equipos_Participantes WHERE IdPrueba = 7451;
        DELETE FROM dbo.SFEP_Torneos WHERE IdPrueba = 7451;
        DELETE FROM dbo.SFEP_Clubes WHERE IdClub = '1111111';
        """;

    public async Task InitializeAsync()
    {
        if (Soporte.Docker.Disponible)
        {
            await Sql(Limpiar + """
                INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion, FechaPreInscripcion,
                    ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año], ClaseEquipos, Preinscripcion)
                VALUES (7451, 745, 0, 'Cto. Preinscripciones Prueba', '2031-06-08', '2031-06-10', '2031-05-20T12:00:00', '2031-04-20T14:00:00',
                    'ABSOLUTO', 'EQUIPOS', 'N', 'N', 'S', 2031, 'CLUBES', 'S');
                INSERT INTO dbo.SFEP_Clubes (IdClub, Club, Independiente, Baja, Borrado) VALUES ('1111111', 'TODOS LOS EQUIPOS', 'N', 'N', 'N');
                UPDATE dbo.SFEP_Federaciones SET ContadorPasarela = 500 WHERE IdFederacion = 0 AND ContadorPasarela IS NULL;
                """);
        }
    }

    public async Task DisposeAsync()
    {
        if (Soporte.Docker.Disponible)
        {
            await Sql(Limpiar);
        }
    }

    private async Task Sql(string sql)
    {
        await using var conexion = new SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        await using var orden = new SqlCommand(sql, conexion);
        await orden.ExecuteNonQueryAsync();
    }

    private async Task<object?> Valor(string sql)
    {
        await using var conexion = new SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        await using var orden = new SqlCommand(sql, conexion);
        return await orden.ExecuteScalarAsync();
    }

    private Task<T> Repo<T>(Func<IPreinscripcionesRepository, Task<T>> accion) => Con(accion);

    private async Task<T> Con<TRepo, T>(Func<TRepo, Task<T>> accion) where TRepo : notnull
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<TRepo>());
    }

    private static NuevaPreinscripcion Nueva(string codigo) => new(Torneo, "0280001", "Club de Pádel Ejemplo", "00000009X", "Responsable Prueba",
        "responsable@ejemplo.invalid", "600000000", codigo, 2, 1, 0, 555m, new DateTime(2031, 4, 1, 10, 0, 0));

    [FactConDocker]
    public async Task El_listado_de_torneos_trae_el_fin_de_la_preinscripcion_solo_si_la_hay()
    {
        async Task<TorneoFila> EnElListado() => Assert.Single(
            await Con((ICompeticionRepository r) => r.TorneosAsync(new FiltroTorneos(0, 2031, "N", null, null), default)), t => t.IdPrueba == Torneo);

        var con = await EnElListado();
        await Sql("UPDATE dbo.SFEP_Torneos SET Preinscripcion = 'N' WHERE IdPrueba = 7451;");
        var sin = await EnElListado();

        Assert.Equal((new DateTime(2031, 5, 20, 12, 0, 0), new DateTime(2031, 4, 20, 14, 0, 0)), (con.FechaInscripcion!.Value, con.FinPreinscripcion!.Value));
        Assert.Null(sin.FinPreinscripcion);
    }

    [FactConDocker]
    public async Task El_torneo_trae_los_dos_plazos_y_todos_los_equipos_no_lo_cierra_aunque_haya_un_club_con_ese_numero()
    {
        await Sql("INSERT INTO dbo.SFEP_Torneos_Equipos_Participantes (IdPrueba, Genero, Categoria, Equipo) VALUES (7451, 'M', 'ABSOLUTO', '1111111');");

        var t = await Repo(r => r.TorneoAsync(Torneo, default));

        Assert.NotNull(t);
        Assert.Equal((new DateTime(2031, 4, 20, 14, 0, 0), new DateTime(2031, 5, 20, 12, 0, 0)), (t.FinPreinscripcion!.Value, t.FinInscripcion!.Value));
        Assert.Equal(["1111111"], t.Participantes);
        Assert.False(t.ConClubesConcretos);
    }

    [FactConDocker]
    public async Task Con_un_club_en_la_lista_el_torneo_es_cerrado()
    {
        await Sql("INSERT INTO dbo.SFEP_Torneos_Equipos_Participantes (IdPrueba, Genero, Categoria, Equipo) VALUES (7451, 'M', 'ABSOLUTO', '0280001');");

        Assert.True((await Repo(r => r.TorneoAsync(Torneo, default)))!.ConClubesConcretos);
        Assert.Equal(["0280001"], (await Repo(r => r.ClubesAsync(Torneo, false, false, 2031, default))).Select(c => c.IdClub));

        // La localidad y la provincia salen en las tres listas (distinguen los clubes que se llaman igual).
        var deLaLista = (await Repo(r => r.ClubesAsync(Torneo, false, false, 2031, default))).Single();
        var deTodos = (await Repo(r => r.ClubesAsync(Torneo, true, false, 2031, default))).Single(c => c.IdClub == "0280001");
        Assert.Equal(deTodos, deLaLista);
        Assert.False(string.IsNullOrWhiteSpace(deTodos.Localidad));
        Assert.False(string.IsNullOrWhiteSpace(deTodos.Provincia));
        _ = await Repo(r => r.ClubesAsync(Torneo, false, true, 2031, default));
    }

    [FactConDocker]
    public async Task El_mismo_club_puede_tener_dos_solicitudes_cada_una_con_su_pedido_aunque_lleguen_a_la_vez()
    {
        var antes = Convert.ToInt32(await Valor("SELECT ContadorPasarela FROM dbo.SFEP_Federaciones WHERE IdFederacion = 0"), System.Globalization.CultureInfo.InvariantCulture);
        async Task<ArchivosPreinscripcion> Lento(int id)
        {
            await Task.Delay(300);
            return new($"{id}-autorizacion.pdf");
        }

        var ids = await Task.WhenAll(Repo(r => r.GuardarAsync(Nueva("CLUB-142031-111111"), Lento, default)),
            Repo(r => r.GuardarAsync(Nueva("CLUB-142031-222222"), Lento, default)));

        Assert.NotEqual(ids[0], ids[1]);
        Assert.Equal(2, await Valor("SELECT COUNT(DISTINCT OrderPasarela) FROM dbo.SFEP_TorneosEquipos_Acesso WHERE IdPrueba = 7451 AND FP = 'P'"));
        Assert.Equal($"{ids[0]}-autorizacion.pdf||555", await Valor(
            $"SELECT CONCAT(Resguardo2, '|', Resguardo1, '|', Precio) FROM dbo.SFEP_TorneosEquipos_Acesso WHERE IdAcceso = {ids[0]}"));
        Assert.Equal(antes + 2, await Valor("SELECT ContadorPasarela FROM dbo.SFEP_Federaciones WHERE IdFederacion = 0"));
    }

    [FactConDocker]
    public async Task Lo_ya_preinscrito_suma_las_solicitudes_finalizadas_de_cada_club_sin_las_que_esperan_el_pago()
    {
        Task<int> Guardar(NuevaPreinscripcion n) => Repo(r => r.GuardarAsync(n, i => Task.FromResult(new ArchivosPreinscripcion($"{i}-autorizacion.pdf")), default));
        await Guardar(Nueva("CLUB-142031-303030"));
        await Guardar(Nueva("CLUB-142031-404040") with { EquiposMasc = 1, EquiposFem = 0, EquiposMix = 1 });
        await Guardar(Nueva("CLUB-142031-505050") with { SinFinalizar = true });                   // sin pagar: no cuenta
        await Guardar(Nueva("CLUB-142031-606060") with { IdClub = "0099999", NombreClub = "Escrito a mano" });

        var ya = await Repo(r => r.YaPreinscritosAsync(Torneo, default));

        Assert.Equal([new YaPreinscritoFila("0280001", 2, 3, 1, 1)], ya);
    }

    [FactConDocker]
    public async Task Por_transferencia_guarda_el_justificante_y_no_gasta_pedido()
    {
        var antes = await Valor("SELECT ContadorPasarela FROM dbo.SFEP_Federaciones WHERE IdFederacion = 0");

        var id = await Repo(r => r.GuardarAsync(Nueva("CLUB-142031-444444") with { PorTransferencia = true },
            n => Task.FromResult(new ArchivosPreinscripcion($"{n}-autorizacion.pdf", $"{n}-pago.pdf")), default));

        Assert.Equal($"T|{id}-pago.pdf|{id}-autorizacion.pdf|", await Valor(
            $"SELECT CONCAT(FP, '|', Resguardo1, '|', Resguardo2, '|', OrderPasarela) FROM dbo.SFEP_TorneosEquipos_Acesso WHERE IdAcceso = {id}"));
        Assert.Equal(antes, await Valor("SELECT ContadorPasarela FROM dbo.SFEP_Federaciones WHERE IdFederacion = 0"));
    }

    [FactConDocker]
    public async Task Una_pendiente_pasa_a_transferencia_una_sola_vez_y_nunca_si_ya_esta_pagada()
    {
        var id = await Repo(r => r.GuardarAsync(Nueva("CLUB-142031-555555"), n => Task.FromResult(new ArchivosPreinscripcion($"{n}-autorizacion.pdf")), default));
        await Sql($"UPDATE dbo.SFEP_TorneosEquipos_Acesso SET CodigoPasarela = '0190' WHERE IdAcceso = {id}");   // un intento rechazado

        var p = await Repo(r => r.PendienteAsync(id, default));
        Assert.Equal(("00000009X", 555m, "P", 0), (p!.Dni, p.Precio!.Value, p.Fp, p.IdFederacion!.Value));
        Assert.True(await Repo(r => r.PorTransferenciaAsync(id, () => Task.FromResult($"{id}-pago.png"), default)));
        Assert.Equal($"T|{id}-pago.png||", await Valor(
            $"SELECT CONCAT(FP, '|', Resguardo1, '|', OrderPasarela, '|', CodigoPasarela) FROM dbo.SFEP_TorneosEquipos_Acesso WHERE IdAcceso = {id}"));
        Assert.False(await Repo(r => r.PorTransferenciaAsync(id, () => throw new InvalidOperationException("no debe guardar"), default)));

        await Sql($"UPDATE dbo.SFEP_TorneosEquipos_Acesso SET FP = 'P', CodigoPasarela = '0000' WHERE IdAcceso = {id}");
        Assert.False(await Repo(r => r.PorTransferenciaAsync(id, () => throw new InvalidOperationException("no debe guardar"), default)));
    }

    private Task<int> SinFinalizar(string codigo) => Repo(r => r.GuardarAsync(
        Nueva(codigo) with { SinFinalizar = true }, n => Task.FromResult(new ArchivosPreinscripcion($"{n}-autorizacion.pdf")), default));

    private async Task<string?> Borrado(int id) => (await Valor($"SELECT Borrado FROM dbo.SFEP_TorneosEquipos_Acesso WHERE IdAcceso = {id}"))?.ToString()?.Trim();

    private Task<ClubesPreinscritosDatos?> Lista() => Con<IInscripcionesEquiposRepository, ClubesPreinscritosDatos?>(r => r.ClubesPreinscritosAsync(Torneo, default));

    [FactConDocker]
    public async Task Sin_pagar_esta_borrada_pero_se_ensena_sin_finalizar_y_al_pagarla_deja_de_estarlo()
    {
        var id = await SinFinalizar("CLUB-142031-666666");
        Assert.Equal("S", await Borrado(id));
        Assert.Equal(new DateTime(2031, 4, 20, 14, 0, 0), (await Repo(r => r.PendienteAsync(id, default)))!.Cierre);
        Assert.Equal(new DateTime(2031, 4, 20, 14, 0, 0), (await Con<IPagosEquiposRepository, PreinscripcionPagoFila?>(r => r.PreinscripcionAsync(id, default)))!.Cierre);
        Assert.True(Assert.Single((await Lista())!.Clubes).SinFinalizar);
        var pedido = Convert.ToInt32(await Valor($"SELECT OrderPasarela FROM dbo.SFEP_TorneosEquipos_Acesso WHERE IdAcceso = {id}"), System.Globalization.CultureInfo.InvariantCulture);

        var fila = await Con<IPagosEquiposRepository, PedidoEquiposFila?>(r => r.PorPedidoAsync(pedido, default));
        Assert.Equal(id, fila!.Id);
        Assert.Null(fila.IdFederacion);   // solo los equipos de la Copa dicen su federación
        Assert.True(await Con<IPagosEquiposRepository, bool>(r => r.MarcarPagadoAsync(fila, pedido, default)));
        Assert.False(await Con<IPagosEquiposRepository, bool>(r => r.MarcarPagadoAsync(fila, pedido, default)));

        Assert.Equal("N", await Borrado(id));
        Assert.False(Assert.Single((await Lista())!.Clubes).SinFinalizar);
        Assert.Null((await Repo(r => r.PendienteAsync(id, default)))!.Cierre);   // ya no está a medias
    }

    [FactConDocker]
    public async Task Los_equipos_que_se_pueden_crear_son_los_de_todas_las_solicitudes_con_el_codigo_enviado()
    {
        Task<int> Guardar(string codigo) => Repo(r => r.GuardarAsync(Nueva(codigo), n => Task.FromResult(new ArchivosPreinscripcion($"{n}-autorizacion.pdf")), default));
        var (una, otra) = (await Guardar("CLUB-142031-101010"), await Guardar("CLUB-142031-202020"));
        Task<TorneoEquipoNuevoFila?> Leer() => Con<ICreacionEquiposRepository, TorneoEquipoNuevoFila?>(r => r.TorneoAsync(Torneo, una, default));
        Assert.False((await Leer())!.ClaveEnviada);

        await Sql($"UPDATE dbo.SFEP_TorneosEquipos_Acesso SET MandadoMail = '04/04/2031 9:15:00' WHERE IdAcceso = {una}");
        var t = await Leer();
        Assert.True(t!.ClaveEnviada);
        Assert.Equal([new("M", 2, 0), new("F", 1, 0), new("X", 0, 0)], t.Cupos!);

        await Sql($"UPDATE dbo.SFEP_TorneosEquipos_Acesso SET MandadoMail = '05/04/2031 9:15:00' WHERE IdAcceso = {otra}");
        Assert.Equal([new("M", 4, 0), new("F", 2, 0), new("X", 0, 0)], (await Leer())!.Cupos!);

        // Una solicitud de la gestión que no dice cuántos: sin límite.
        await Sql($"UPDATE dbo.SFEP_TorneosEquipos_Acesso SET EquiposMasc = NULL, EquiposFem = '', EquiposMix = NULL WHERE IdAcceso = {otra}");
        Assert.Null((await Leer())!.Cupos);
    }

    [FactConDocker]
    public async Task Los_clubes_escritos_a_mano_no_comparten_nombre_cupo_ni_equipos_aunque_compartan_codigo()
    {
        Task<int> Guardar(string codigo, string club, string dni) => Repo(r => r.GuardarAsync(
            Nueva(codigo) with { IdClub = "0099999", NombreClub = club, Dni = dni }, n => Task.FromResult(new ArchivosPreinscripcion($"{n}-autorizacion.pdf")), default));
        var (uno, otro) = (await Guardar("CLUB-142031-303030", "Club Escrito Uno", "00000009X"), await Guardar("CLUB-142031-404040", "Club Escrito Dos", "00000008P"));
        await Sql($"UPDATE dbo.SFEP_TorneosEquipos_Acesso SET MandadoMail = '04/04/2031 9:15:00' WHERE IdAcceso IN ({uno}, {otro})");
        const int Equipo = 745101;
        try
        {
            await Sql($"INSERT INTO dbo.SFEP_Inscripciones_Equipos (IdEquipo, IdPrueba, Equipo, Quien, Borrado, Genero) VALUES ({Equipo}, {Torneo}, '0099999', '00000009X', 'N', 'M')");
            var deUno = await Con<ICreacionEquiposRepository, TorneoEquipoNuevoFila?>(r => r.TorneoAsync(Torneo, uno, default));
            var deOtro = await Con<ICreacionEquiposRepository, TorneoEquipoNuevoFila?>(r => r.TorneoAsync(Torneo, otro, default));
            Assert.Equal(("Club Escrito Uno", "Club Escrito Dos"), (deUno!.Club, deOtro!.Club));
            Assert.Equal((new CupoGeneroFila("M", 2, 1), new CupoGeneroFila("M", 2, 0)), (deUno.Cupos![0], deOtro.Cupos![0]));
            Assert.Equal(Equipo, Assert.Single(await Con<IAccesoClubRepository, IReadOnlyList<InscripcionEquipoFila>>(r => r.EquiposAsync(Torneo, uno, default))).Id);
            Assert.Empty(await Con<IAccesoClubRepository, IReadOnlyList<InscripcionEquipoFila>>(r => r.EquiposAsync(Torneo, otro, default)));
        }
        finally
        {
            await Sql($"DELETE FROM dbo.SFEP_Inscripciones_Equipos WHERE IdPrueba = {Torneo}");
        }
    }

    [FactConDocker]
    public async Task Cuenta_los_equipos_creados_del_club_sin_los_eliminados_y_no_deja_pasar_del_maximo()
    {
        var acceso = Convert.ToInt32(await Valor("SELECT IdAcceso FROM dbo.SFEP_TorneosEquipos_Acesso WHERE IdPrueba = 7401 AND IdClub = '0280001'"), System.Globalization.CultureInfo.InvariantCulture);
        var masculinos = Convert.ToInt32(await Valor("SELECT COUNT(*) FROM dbo.SFEP_Inscripciones_Equipos WHERE IdPrueba = 7401 AND Equipo = '0280001' AND Genero = 'M' AND Borrado = 'N'"), System.Globalization.CultureInfo.InvariantCulture);

        var t = await Con<ICreacionEquiposRepository, TorneoEquipoNuevoFila?>(r => r.TorneoAsync(7401, acceso, default));
        Assert.Equal(new CupoGeneroFila("M", 2, masculinos), t!.Cupos!.Single(c => c.Genero == "M"));

        var datos = new GuardadoEquipo(0, 7401, "0280001", "M", true, 1000, new DateTime(2031, 4, 1, 10, 0, 0), "J", 1, "Capitan Prueba", "600000000",
            "equipo@ejemplo.invalid", null, [0, 0, 0, 0, 0], [], [], acceso);
        Assert.Null(await Con<ICreacionEquiposRepository, EquipoCreadoFila?>(r => r.CrearAsync(new(datos, "00000009X", 1234, masculinos), default)));
    }

    [FactConDocker]
    public async Task Por_transferencia_deja_de_estar_borrada_y_la_que_borra_la_gestion_no_se_ensena_ni_se_paga()
    {
        var id = await SinFinalizar("CLUB-142031-777777");
        Assert.True(await Repo(r => r.PorTransferenciaAsync(id, () => Task.FromResult($"{id}-pago.pdf"), default)));
        Assert.Equal("N", await Borrado(id));

        var otra = await SinFinalizar("CLUB-142031-888888");
        await Sql($"UPDATE dbo.SFEP_TorneosEquipos_Acesso SET Borrado = 'S', QuienMod = 3 WHERE IdAcceso IN ({id}, {otra})");
        Assert.Empty((await Lista())!.Clubes);
        Assert.Null(await Repo(r => r.PendienteAsync(otra, default)));
        Assert.Null(await Con<IPagosEquiposRepository, PreinscripcionPagoFila?>(r => r.PreinscripcionAsync(otra, default)));
    }

    [FactConDocker]
    public async Task La_transferencia_de_un_equipo_se_anota_una_vez_y_si_alguno_no_vale_no_queda_ninguno()
    {
        var id = Convert.ToInt32(await Valor("SELECT TOP 1 IdEquipo FROM dbo.SFEP_Inscripciones_Equipos WHERE Borrado = 'N' AND COALESCE(CAST(ResultadoTPV AS nvarchar(20)), '') <> '0000' AND COALESCE(CAST(ArchivoTransferencia AS nvarchar(300)), '') = '' ORDER BY IdEquipo"),
            System.Globalization.CultureInfo.InvariantCulture);
        var torneo = Convert.ToInt32(await Valor($"SELECT IdPrueba FROM dbo.SFEP_Inscripciones_Equipos WHERE IdEquipo = {id}"), System.Globalization.CultureInfo.InvariantCulture);
        Task<bool> Mandar(params (int, decimal)[] equipos) => Con<IPagosEquiposRepository, bool>(r =>
            r.TransferenciaAsync(torneo, equipos, "prueba-transferencia.pdf", new DateTime(2031, 4, 1, 10, 0, 0), () => Task.CompletedTask, default));
        try
        {
            Assert.False(await Mandar((id, 60m), (-1, 60m)));
            Assert.Equal("", await Valor($"SELECT COALESCE(CAST(ArchivoTransferencia AS nvarchar(300)), '') FROM dbo.SFEP_Inscripciones_Equipos WHERE IdEquipo = {id}"));
            Assert.True(await Mandar((id, 60m)));
            Assert.False(await Mandar((id, 60m)));
        }
        finally
        {
            await Sql($"UPDATE dbo.SFEP_Inscripciones_Equipos SET ArchivoTransferencia = NULL, FechaPago = NULL, Importe = NULL WHERE IdEquipo = {id}");
        }
    }

    [FactConDocker]
    public async Task Si_falla_el_pdf_no_queda_la_preinscripcion()
    {
        await Assert.ThrowsAsync<IOException>(() => Repo(r => r.GuardarAsync(Nueva("CLUB-142031-333333"), _ => throw new IOException("disco lleno"), default)));

        Assert.Equal(0, await Valor("SELECT COUNT(*) FROM dbo.SFEP_TorneosEquipos_Acesso WHERE IdPrueba = 7451"));
    }
}
