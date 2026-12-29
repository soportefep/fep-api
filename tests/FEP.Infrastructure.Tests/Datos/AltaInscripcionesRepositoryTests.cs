using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>
/// SQL del alta de una pareja contra el SQL Server temporal (117-competicion-alta-inscripciones.sql, con las fechas
/// de nacimiento como texto y la de inscripción como fecha). Cada prueba crea su torneo (7461) y lo borra al acabar.
/// </summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class AltaInscripcionesRepositoryTests(BaseDatosPruebas bd) : IAsyncLifetime
{
    private const int Torneo = 7461;
    private const string Limpiar = """
        DELETE FROM dbo.SFEP_Torneos_Coach WHERE IdPrueba = 7461;
        DELETE FROM dbo.SFEP_Torneos_BuscoPareja WHERE Torneo = 7461;
        DELETE FROM dbo.SFEP_Inscripciones WHERE IdPrueba = 7461;
        DELETE FROM dbo.SFEP_Torneos_Desglose WHERE IdPrueba = 7461;
        DELETE FROM dbo.SFEP_Torneos WHERE IdPrueba = 7461;
        """;

    public async Task InitializeAsync()
    {
        if (Soporte.Docker.Disponible)
        {
            await Sql(Limpiar + """
                INSERT INTO dbo.SFEP_Torneos (IdPrueba, IdTorneo, IdFederacion, Torneo, FechaInicio, FechaFin, FechaInscripcion,
                    ModalidadTorneo, TipoTorneo, Liga, Borrado, Visible, [Año])
                VALUES (7461, 746, 0, 'Veteranos Prueba', '2031-06-08', '2031-06-10', '2031-05-20T12:00:00', 'VETERANOS', 'PAREJAS', 'N', 'N', 'S', 2031);
                INSERT INTO dbo.SFEP_Torneos_Desglose (IdPrueba, Tipo, Genero, AnoMin, AnoMax, Cuota, Visible, Borrado)
                VALUES (7461, 'Cat35', 'M', 1920, 1996, 21, 'S', 'N'), (7461, 'Cat40', 'M', 1920, 1991, 23, 'S', 'N'), (7461, 'Cat60', 'M', 1920, 1971, 23, 'N', 'N');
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

    private Task<T> Repo<T>(Func<IAltaInscripcionesRepository, Task<T>> accion) => Con(accion);

    private async Task<T> Con<TRepo, T>(Func<TRepo, Task<T>> accion) where TRepo : notnull
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<TRepo>());
    }

    private static JugadorNuevo Jugador(int licencia) => new(new JugadorAltaFila(licencia, "Persona", "Inventada", null,
        new DateTime(1985, 6, 15), "00000001R", "M", 13, 28, "S", null, null, null, "S", "N", "N"), "600000000", "persona@ejemplo.invalid", 10m);

    [FactConDocker]
    public async Task El_nombre_de_un_tecnico_solo_con_licencia_renovada_y_dice_si_esta_en_el_registro()
    {
        const string quitar = "DELETE FROM dbo.SFEP_Licencia WHERE IdLicencia IN (990781, 990782); DELETE FROM dbo.SFEP_Fichas WHERE LicenciaTecnico IN (990781, 990782);";
        await Sql(quitar + """
            INSERT INTO dbo.SFEP_Fichas (LicenciaTecnico, Nombre, NombreCompleto, AutorizacionLOPDTecnico)
            VALUES (990781, 'Tina', 'Tina Inventada', 'S'), (990782, 'Toni', 'Toni Inventado', NULL);
            INSERT INTO dbo.SFEP_Licencia (IdFicha, IdLicencia, [Año], Tipo, Tramitado)
            SELECT IdFicha, LicenciaTecnico, 2031, 'T', 'S' FROM dbo.SFEP_Fichas WHERE LicenciaTecnico IN (990781, 990782);
            """);
        try
        {
            Assert.Equal(new NombreTecnicoFila("Tina Inventada", true), await Repo(r => r.NombreTecnicoAsync(990781, 2031, default)));
            Assert.False((await Repo(r => r.NombreTecnicoAsync(990782, 2031, default)))!.Registro);
            Assert.Null(await Repo(r => r.NombreTecnicoAsync(990781, 2030, default)));   // no renovada ese año
        }
        finally
        {
            await Sql(quitar);
        }
    }

    [FactConDocker]
    public async Task El_desglose_dice_que_categorias_son_visibles()
    {
        var filas = await Repo(r => r.DesglosesAsync(Torneo, default));
        Assert.Equal([("Cat35", "S"), ("Cat40", "S"), ("Cat60", "N")], filas.OrderBy(d => d.Tipo, StringComparer.Ordinal).Select(d => (d.Tipo!, d.Visible!)));
    }

    [FactConDocker]
    public async Task El_desglose_dice_el_nombre_de_la_comunidad_y_la_provincia_que_se_admiten()
    {
        await Sql("""
            UPDATE dbo.SFEP_Torneos_Desglose SET ResidenciaAutonomia = 13, ClubAutonomia = 0,
                ResidenciaProvincia = (SELECT MIN(IdProvincia) FROM dbo.SFEP_Provincias WHERE IdProvincia > 0)
            WHERE IdPrueba = 7461 AND Tipo = 'Cat35';
            """);
        await using var conexion = new SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        async Task<string?> Uno(string sql) { await using var o = new SqlCommand(sql, conexion); return (await o.ExecuteScalarAsync())?.ToString()?.Trim(); }

        var fila = Assert.Single(await Repo(r => r.DesglosesAsync(Torneo, default)), d => d.Tipo == "Cat35");
        Assert.Equal(await Uno("SELECT Comunidad FROM dbo.SFEP_Comunidades WHERE IdComunidad = 13"), fila.ResidenciaAutonomiaNombre);
        Assert.Equal(await Uno("SELECT TOP (1) Provincia FROM dbo.SFEP_Provincias WHERE IdProvincia > 0 ORDER BY IdProvincia"), fila.ResidenciaProvinciaNombre);
        Assert.NotNull(fila.ResidenciaAutonomiaNombre);
        Assert.Null(fila.ClubAutonomiaNombre);
    }

    [FactConDocker]
    public async Task Guarda_la_pareja_con_su_categoria_la_reubicacion_y_las_fechas_y_al_pagar_cuenta()
    {
        var g = await Repo(r => r.GuardarAsync(new NuevaInscripcionPareja(Torneo, Jugador(990001), Jugador(990002), "M", "Cat40", null, 0, 1234,
            new DateTime(2031, 5, 1, 10, 30, 0), "S"), default));

        await using (var conexion = new SqlConnection(bd.CadenaConexion))
        {
            await conexion.OpenAsync();
            await using var orden = new SqlCommand("SELECT Categoria, reubicar, Jug1_FechaNac, Jug2_FechaNac, FechaInscripcion, Borrado FROM dbo.SFEP_Inscripciones WHERE IdInsc = @Id", conexion);
            orden.Parameters.AddWithValue("@Id", g.Id);
            await using var fila = await orden.ExecuteReaderAsync();
            Assert.True(await fila.ReadAsync());
            Assert.Equal(["Cat40", "S", "15/06/1985", "15/06/1985"], Enumerable.Range(0, 4).Select(i => fila.GetString(i).Trim()));
            Assert.Equal((new DateTime(2031, 5, 1, 10, 30, 0), "S"), (fila.GetDateTime(4), fila.GetString(5)));   // sin pagar, no cuenta
        }

        var pago = await Repo(r => r.PorPedidoAsync(g.Pedido, default));
        Assert.Equal((g.Id, 23m, false), (pago!.Id, pago.Cuota!.Value, pago.Pagada));   // la cuota de su categoría, no la de otra
        Assert.True(await Repo(r => r.MarcarPagadaAsync(g.Id, "0000", default)));
        Assert.True(await Repo(r => r.YaInscritoAsync(Torneo, 990002, "M", default)));

        // Lo que lleva el aviso si se elimina.
        var p = (await Con((IInscripcionesParejasRepository r) => r.ParejaAsync(g.Id, default)))!;
        Assert.Equal((23m, true, "M", "Cat40", g.Pedido.ToString(System.Globalization.CultureInfo.InvariantCulture)), (p.Cuota, p.Pagada, p.Genero, p.Categoria, p.Pedido));
        Assert.Equal(pago.Emails, p.Emails);
    }

    [FactConDocker]
    public async Task La_misma_pareja_sin_pagar_repite_el_pedido_para_que_no_se_le_cobre_dos_veces()
    {
        Task<InscripcionGuardada> Guarda(int uno, int dos, string categoria = "Cat40", string? obs = null) => Repo(r => r.GuardarAsync(new NuevaInscripcionPareja(
            Torneo, Jugador(uno), Jugador(dos), "M", categoria, obs, 0, 1234, new DateTime(2031, 5, 1, 10, 30, 0), "S"), default));
        var primera = await Guarda(990821, 990822);
        Assert.Equal(primera, await Guarda(990821, 990822, obs: "Otra vez"));
        Assert.Equal(primera, await Guarda(990822, 990821));                            // al revés, es la misma pareja
        Assert.NotEqual(primera.Pedido, (await Guarda(990821, 990823)).Pedido);         // otra pareja
        Assert.NotEqual(primera.Pedido, (await Guarda(990821, 990822, "Cat35")).Pedido); // otra categoría

        await Repo(async r => { await r.AnotarRechazoAsync(primera.Id, "0190", default); return true; });
        var tras = await Guarda(990821, 990822);                                         // Redsys no admite repetir uno rechazado
        Assert.NotEqual(primera.Pedido, tras.Pedido);

        Assert.True(await Repo(r => r.MarcarPagadaAsync(tras.Id, "0000", default)));
        Assert.NotEqual(tras.Id, (await Guarda(990821, 990822)).Id);                     // una pagada no se toca
        Assert.True((await Repo(r => r.PorPedidoAsync(tras.Pedido, default)))!.Pagada);
    }

    [FactConDocker]
    public async Task Sin_codigo_en_silla_en_inclusivo_y_con_0_euros_pero_no_con_la_cuota_vacia()
    {
        var g = (await Repo(r => r.GuardarSinPagoAsync(new NuevaInscripcionPareja(Torneo, Jugador(990811), Jugador(990812), "M", "Cat40", null, 0, 1234,
            new DateTime(2031, 5, 1, 10, 30, 0)), default)))!;
        async Task<bool> SinCodigo(string circuito, string cuota, string pago = "NULL")
        {
            await Sql($"""
                UPDATE dbo.SFEP_Torneos SET Circuito = {circuito} WHERE IdPrueba = 7461;
                UPDATE dbo.SFEP_Torneos_Desglose SET Cuota = {cuota} WHERE IdPrueba = 7461 AND Tipo = 'Cat40';
                UPDATE dbo.SFEP_Inscripciones SET PagoTPV = {pago} WHERE IdPrueba = 7461;
                """);
            return (await Con((IInscripcionesParejasRepository r) => r.ParejaAsync(g.Id, default)))!.SinCodigo;
        }

        Assert.False(await SinCodigo("NULL", "23"));
        Assert.True(await SinCodigo("NULL", "0"));            // la de su categoría: las demás se pagan
        Assert.False(await SinCodigo("NULL", "NULL"));        // sin escribir no es 0 €
        Assert.False(await SinCodigo("NULL", "0", "'0000'")); // pagada: ya recibió su código
        Assert.True(await SinCodigo("'SILLA'", "25"));
        Assert.True(await SinCodigo("'INCLUSIVO'", "10"));
    }

    [FactConDocker]
    public async Task En_menores_se_cambian_los_coach_y_se_apuntan_en_la_lista_del_torneo_una_vez()
    {
        await Sql("UPDATE dbo.SFEP_Torneos SET ModalidadTorneo = 'MENORES' WHERE IdPrueba = 7461;");
        var ahora = new DateTime(2031, 5, 1, 10, 30, 0);
        var g = await Repo(r => r.GuardarAsync(new NuevaInscripcionPareja(Torneo, Jugador(990006), Jugador(990007), "M", "Cat40", null, 990777, 1234,
            ahora, CuotaMenores: 23m), default));
        Assert.False(await Con((IInscripcionesParejasRepository r) => r.CambiarCoachAsync(g.Id, 990778, 0, ahora, default)));   // sin pagar, no está
        Assert.True(await Repo(r => r.MarcarPagadaAsync(g.Id, "0000", default)));
        Assert.Equal([990777], (await Con((IInscripcionesParejasRepository r) => r.ParejaAsync(g.Id, default)))!.Coach!.Select(c => c.Licencia));

        Assert.True(await Con((IInscripcionesParejasRepository r) => r.CambiarCoachAsync(g.Id, 990778, 990779, ahora, default)));
        Assert.True(await Con((IInscripcionesParejasRepository r) => r.CambiarCoachAsync(g.Id, 990779, 0, ahora, default)));

        var p = await Con((IInscripcionesParejasRepository r) => r.ParejaAsync(g.Id, default));
        Assert.Equal(("MENORES", 990779), (p!.Modalidad!.Trim(), Assert.Single(p.Coach!).Licencia));
        await using var conexion = new SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        await using var orden = new SqlCommand("SELECT COUNT(*) FROM dbo.SFEP_Torneos_Coach WHERE IdPrueba = 7461 AND Coach IN (990778, 990779) AND Borrado = 'N';", conexion);
        Assert.Equal(2, (int)(await orden.ExecuteScalarAsync())!);
    }

    [FactConDocker]
    public async Task En_menores_guarda_los_importes_y_al_pagar_anota_el_coach_y_Busco_pareja_una_vez()
    {
        await Sql("""
            UPDATE dbo.SFEP_Torneos SET ModalidadTorneo = 'MENORES' WHERE IdPrueba = 7461;
            INSERT INTO dbo.SFEP_Torneos_BuscoPareja (Torneo, Licencia, Estado) VALUES (7461, 990005, 'P'), (7461, 990009, 'P');
            """);
        var ahora = new DateTime(2031, 5, 1, 10, 30, 0);
        var g = await Repo(r => r.GuardarAsync(new NuevaInscripcionPareja(Torneo, Jugador(990004), Jugador(990005), "M", "Cat40", null, 990777, 1234,
            ahora, CuotaMenores: 23m), default));
        Assert.False(await Repo(r => r.YaInscritoMenoresAsync(Torneo, 990005, null, default)));   // sin pagar, no cuenta
        Assert.Equal("MENORES", (await Repo(r => r.PorPedidoAsync(g.Pedido, default)))!.Modalidad);
        Assert.True(await Repo(r => r.MarcarPagadaAsync(g.Id, "0000", default)));
        for (var i = 0; i < 2; i++)
        {
            await Repo(async r => { await r.AnotarMenoresAsync(g.Id, ahora, default); return true; });
        }

        Assert.True(await Repo(r => r.YaInscritoMenoresAsync(Torneo, 990005, null, default)));
        Assert.True(await Repo(r => r.YaInscritoMenoresAsync(Torneo, 990004, "Cat40", default)));
        Assert.False(await Repo(r => r.YaInscritoMenoresAsync(Torneo, 990004, "Cat35", default)));
        Assert.False(await Repo(r => r.SancionadoAsync(990004, default)));

        await using var conexion = new SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        await using var orden = new SqlCommand("""
            SELECT (SELECT COUNT(*) FROM dbo.SFEP_Torneos_Coach WHERE IdPrueba = 7461 AND Coach = 990777 AND Borrado = 'N'),
                   (SELECT COUNT(*) FROM dbo.SFEP_Torneos_BuscoPareja WHERE Torneo = 7461 AND Licencia = 990005 AND Estado = 'V'),
                   (SELECT COUNT(*) FROM dbo.SFEP_Torneos_BuscoPareja WHERE Torneo = 7461 AND Licencia = 990009 AND Estado = 'P'),
                   (SELECT CAST(ImporteJug1 + ImporteJug2 AS int) FROM dbo.SFEP_Inscripciones WHERE IdInsc = @Id);
            """, conexion);
        orden.Parameters.AddWithValue("@Id", g.Id);
        await using var fila = await orden.ExecuteReaderAsync();
        Assert.True(await fila.ReadAsync());
        Assert.Equal([1, 1, 1, 46], Enumerable.Range(0, 4).Select(fila.GetInt32));
    }

    [FactConDocker]
    public async Task Las_pendientes_de_un_torneo_especial_se_pagan_con_su_pedido_mientras_no_se_rechace()
    {
        async Task<IReadOnlyList<InscripcionPendienteFila>> Pendientes() => await Repo(r => r.PendientesAsync(Torneo, default));
        async Task<InscripcionGuardada?> Preparar(int id) => await Repo(r => r.PrepararPagoAsync(id, 23m, 4321, default));
        await Sql("UPDATE dbo.SFEP_Torneos SET ModalidadTorneo = 'MENORES' WHERE IdPrueba = 7461;");
        var ahora = new DateTime(2031, 5, 1, 10, 30, 0);
        var g = await Repo(r => r.GuardarAsync(new NuevaInscripcionPareja(Torneo, Jugador(990011), Jugador(990012), "M", "Cat40", null, 0, 1234, ahora, CuotaMenores: 23m), default));
        Assert.Empty(await Pendientes());   // el torneo no es especial

        // Como la carga la gestión: sin pedido ni código.
        await Sql($"UPDATE dbo.SFEP_Torneos SET Especial = 'S' WHERE IdPrueba = 7461; UPDATE dbo.SFEP_Inscripciones SET IdTPV = NULL, Aleatorio = NULL, PlazaPremium = 'TYC', Newsletters = 'S' WHERE IdInsc = {g.Id};");
        var p = Assert.Single(await Pendientes());
        Assert.Equal((g.Id, "TYC", true), (p.Id, p.Plaza, p.Llamar));
        Assert.Equal([990011, 990012], p.Licencias);
        Assert.Equal(2, p.Jugadores.Count);

        var primero = await Preparar(g.Id);
        Assert.Equal($"7461-{g.Id}-4321", primero!.Codigo);
        Assert.Equal(primero.Pedido, (await Preparar(g.Id))!.Pedido);   // abrirlo dos veces no pierde el primer pago
        Assert.Equal(g.Id, (await Repo(r => r.PorPedidoAsync(primero.Pedido, default)))!.Id);

        await Repo(async r => { await r.AnotarRechazoAsync(g.Id, "0190", default); return true; });
        var segundo = await Preparar(g.Id);
        Assert.True(segundo!.Pedido > primero.Pedido);
        Assert.Equal(segundo, await Preparar(g.Id));

        // Cobrada por otro importe: hay que llamar, y no se vuelve a cobrar.
        await Sql($"UPDATE dbo.SFEP_Inscripciones SET Newsletters = NULL WHERE IdInsc = {g.Id};");
        Assert.False(Assert.Single(await Pendientes()).Llamar);
        await Repo(async r => { await r.AnotarRechazoAsync(g.Id, "IMPORTE", default); return true; });
        Assert.True(Assert.Single(await Pendientes()).Llamar);
        Assert.Null(await Preparar(g.Id));

        Assert.True(await Repo(r => r.MarcarPagadaAsync(g.Id, "0000", default)));
        Assert.Empty(await Pendientes());
        Assert.Null(await Preparar(g.Id));

        // Otro intento de alguien que ya está dentro en esa categoría no sale.
        await Repo(r => r.GuardarAsync(new NuevaInscripcionPareja(Torneo, Jugador(990012), Jugador(990013), "M", "Cat40", null, 0, 1234, ahora, CuotaMenores: 23m), default));
        Assert.Empty(await Pendientes());
    }

    [FactConDocker]
    public async Task Solo_impide_inscribirse_una_inhabilitacion_nacional_sin_terminar()
    {
        const string quitar = "DELETE FROM dbo.SFEP_Sanciones WHERE IdFicha IN (SELECT IdFicha FROM dbo.SFEP_Fichas WHERE LicenciaJugador = 990781); DELETE FROM dbo.SFEP_Fichas WHERE LicenciaJugador = 990781;";
        await Sql(quitar + "INSERT INTO dbo.SFEP_Fichas (LicenciaJugador, LicenciaSilla, Nombre, NombreCompleto) VALUES (990781, 990782, 'Nora', 'Nora Inventada');");
        async Task<(bool Pareja, bool Silla, bool Equipo)> Con(string nacional, string fin, int torneo = 7461)
        {
            await Sql($"""
                DELETE FROM dbo.SFEP_Sanciones WHERE IdFicha IN (SELECT IdFicha FROM dbo.SFEP_Fichas WHERE LicenciaJugador = 990781);
                INSERT INTO dbo.SFEP_Sanciones (IdFicha, IdPrueba, InhabilitaNacional, InhabilitaProvincial, FechaInhabiltaNacional)
                SELECT IdFicha, {torneo}, '{nacional}', 'S', {fin} FROM dbo.SFEP_Fichas WHERE LicenciaJugador = 990781;
                """);
            return (await Repo(r => r.SancionadoAsync(990781, default)), await Repo(r => r.SancionadoAsync(990782, default, silla: true)),
                (await Con<IModificacionEquiposRepository, IReadOnlyList<FichaJugadorFila>>(r => r.JugadoresAsync(0, Torneo, [990781], 2031, false, default)))[0].Sancionado);
        }

        static string Dia(int dias) => $"CONVERT(varchar(10), DATEADD(day, {dias}, GETDATE()), 103)";
        try
        {
            Assert.Equal((true, true, true), await Con("S", "NULL"));
            Assert.Equal((true, true, true), await Con("S", "''"));
            Assert.Equal((true, true, true), await Con("S", Dia(40)));
            Assert.Equal((true, true, true), await Con("S", Dia(0)));      // el último día aún cuenta
            Assert.Equal((false, false, false), await Con("S", Dia(-1)));   // terminada, aunque SFEP no haya quitado la marca
            Assert.Equal((false, false, false), await Con("N", "NULL", 18985));   // el torneo de 2020 que miraba el ASP
        }
        finally
        {
            await Sql(quitar);
        }
    }

    [FactConDocker]
    public async Task En_silla_busca_por_su_licencia_y_sin_pago_cuenta_ya_y_no_entra_dos_veces()
    {
        const string quitar = "DELETE FROM dbo.SFEP_Licencia WHERE IdLicencia = 990791; DELETE FROM dbo.SFEP_Fichas WHERE LicenciaSilla = 990791;";
        await Sql(quitar + """
            INSERT INTO dbo.SFEP_Fichas (LicenciaSilla, Nombre, NombreCompleto) VALUES (990791, 'Sara', 'Sara Inventada');
            INSERT INTO dbo.SFEP_Licencia (IdFicha, IdLicencia, [Año], Tipo, Tramitado)
            SELECT IdFicha, LicenciaSilla, 2031, 'S', 'S' FROM dbo.SFEP_Fichas WHERE LicenciaSilla = 990791;
            """);
        try
        {
            var sara = await Repo(r => r.JugadorAsync(990791, 2031, default, silla: true));
            Assert.Equal(("Sara", (DateTime?)null), (sara!.Nombre, sara.FechaNac));   // ficha sin fecha de nacimiento: se lee, no se para
            Assert.Null(await Repo(r => r.JugadorAsync(990791, 2031, default)));                // no es de jugador/a
            Assert.Null(await Repo(r => r.JugadorAsync(990791, 2030, default, silla: true)));   // no renovada ese año
            Assert.False(await Repo(r => r.SancionadoAsync(990791, default, silla: true)));

            NuevaInscripcionPareja Pareja(int l1, int l2) => new(Torneo, Jugador(l1) with { ClasificacionFuncional = 2 },
                Jugador(l2) with { ClasificacionFuncional = 4 }, "X", "ABSOLUTO", null, 0, 1234, new DateTime(2031, 5, 1, 10, 30, 0));
            var dos = await Task.WhenAll(Repo(r => r.GuardarSinPagoAsync(Pareja(990791, 990792), default)), Repo(r => r.GuardarSinPagoAsync(Pareja(990791, 990792), default)));
            var g = Assert.Single(dos, d => d is not null)!;
            Assert.Null(await Repo(r => r.GuardarSinPagoAsync(Pareja(990793, 990791), default)));
            Assert.NotNull(await Repo(r => r.GuardarSinPagoAsync(Pareja(990794, 990795), default)));
            Assert.True(await Repo(r => r.YaInscritoMenoresAsync(Torneo, 990792, null, default)));

            // Torneo de 0 €: solo se mira el género o la categoría que se dicen.
            Assert.Null(await Repo(r => r.GuardarSinPagoAsync(Pareja(990791, 990796), default, genero: "X")));
            Assert.Null(await Repo(r => r.GuardarSinPagoAsync(Pareja(990791, 990796), default, categoria: "ABSOLUTO")));
            Assert.NotNull(await Repo(r => r.GuardarSinPagoAsync(Pareja(990791, 990796) with { Genero = "M" }, default, genero: "M")));
            Assert.NotNull(await Repo(r => r.GuardarSinPagoAsync(Pareja(990792, 990797) with { Categoria = "Cat40" }, default, categoria: "Cat40")));

            await using var conexion = new SqlConnection(bd.CadenaConexion);
            await conexion.OpenAsync();
            await using var orden = new SqlCommand("SELECT CAST(Borrado AS varchar(1)) + CAST(Jug1_Clasf_Func AS varchar(2)) + CAST(Jug2_Clasf_Func AS varchar(2)) FROM dbo.SFEP_Inscripciones WHERE IdInsc = @Id", conexion);
            orden.Parameters.AddWithValue("@Id", g.Id);
            Assert.Equal("N24", (string)(await orden.ExecuteScalarAsync())!);
        }
        finally
        {
            await Sql(quitar);
        }
    }

    [FactConDocker]
    public async Task Guarda_una_inscripcion_individual_sin_fecha_del_segundo()
    {
        var g = await Repo(r => r.GuardarAsync(new NuevaInscripcionPareja(Torneo, Jugador(990003), null, "X", "ABSOLUTO", null, 0, 1234, new DateTime(2031, 5, 1)), default));
        Assert.True(g.Id > 0);
    }

    [FactConDocker]
    public async Task En_la_Copa_da_las_claves_guarda_la_federacion_y_repite_el_pedido_hasta_que_se_rechaza()
    {
        await Sql("""
            IF NOT EXISTS (SELECT 1 FROM dbo.SFEP_Federaciones WHERE IdFederacion = 0) INSERT INTO dbo.SFEP_Federaciones (IdFederacion, Federacion) VALUES (0, 'FEP');
            IF NOT EXISTS (SELECT 1 FROM dbo.SFEP_Federaciones WHERE IdFederacion = 48) INSERT INTO dbo.SFEP_Federaciones (IdFederacion, Federacion) VALUES (48, 'Federación Copa Prueba');
            INSERT INTO dbo.SFEP_TorneosEquipos_Acesso (IdPrueba, IdFederacion, CodigoAcceso, Borrado)
            VALUES (7461, 48, ' COPA48 ', 'N'), (7461, 48, 'VIEJA', 'S'), (7461, 48, '', 'N'), (7461, 0, 'FEP0', 'N');
            """);
        try
        {
            var fed = Assert.Single(await Con<ICopaParejasRepository, IReadOnlyList<FederacionConClaveFila>>(r => r.FederacionesAsync(Torneo, default)));
            Assert.Equal((48, "COPA48"), (fed.Id, fed.Clave));

            var g = await Repo(r => r.GuardarAsync(new NuevaInscripcionPareja(Torneo, Jugador(990011), Jugador(990012), "M", "Cat40", null, 0, 1234,
                new DateTime(2031, 5, 1, 10, 30, 0), Federacion: 48), default));
            await using (var conexion = new SqlConnection(bd.CadenaConexion))
            {
                await conexion.OpenAsync();
                await using var orden = new SqlCommand("SELECT Ayuntamiento FROM dbo.SFEP_Inscripciones WHERE IdInsc = @Id", conexion);
                orden.Parameters.AddWithValue("@Id", g.Id);
                Assert.Equal("48", ((string)(await orden.ExecuteScalarAsync())!).Trim());
            }

            Task<PendienteCopaFila?> PorCodigo(int torneo) => Con<ICopaParejasRepository, PendienteCopaFila?>(r => r.PorCodigoAsync(torneo, g.Codigo, default));
            Task<InscripcionGuardada?> Preparar() => Con<ICopaParejasRepository, InscripcionGuardada?>(r => r.PrepararPagoAsync(g.Id, default));
            var p = await PorCodigo(Torneo);
            Assert.Equal([990011, 990012], p!.Licencias);
            Assert.False(p.Cuenta);
            Assert.Null(await PorCodigo(Torneo + 1));

            Task<IReadOnlyList<InscripcionPendienteFila>> SinPagar() => Con<ICopaParejasRepository, IReadOnlyList<InscripcionPendienteFila>>(r => r.PendientesAsync(Torneo, default));
            var pendiente = Assert.Single(await SinPagar());
            Assert.Equal((g.Id, "M", "Cat40", false), (pendiente.Id, pendiente.Genero, pendiente.Categoria, pendiente.Llamar));
            Assert.Equal([990011, 990012], pendiente.Licencias);
            Assert.False(string.IsNullOrWhiteSpace(pendiente.Federacion));

            Assert.Equal(g, await Preparar());   // el mismo pedido
            await Con<IAltaInscripcionesRepository, bool>(async r => { await r.AnotarRechazoAsync(g.Id, "0190", default); return true; });
            var nuevo = await Preparar();
            Assert.Equal((g.Id, g.Codigo, true), (nuevo!.Id, nuevo.Codigo, nuevo.Pedido > g.Pedido));
            Assert.Equal(nuevo, await Preparar());

            Assert.True(await Repo(r => r.MarcarPagadaAsync(g.Id, "0000", default)));
            Assert.True((await PorCodigo(Torneo))!.Cuenta);
            Assert.Null(await Preparar());
            Assert.Empty(await SinPagar());

            // Otra vez uno de los dos, con otra pareja: ya cuenta en la primera, así que esta no se ofrece para pagar.
            NuevaInscripcionPareja Otra(string genero) => new(Torneo, Jugador(990012), Jugador(990013), genero, "Cat40", null, 0, 1234, new DateTime(2031, 5, 1, 10, 30, 0), Federacion: 48);
            await Repo(r => r.GuardarAsync(Otra("M"), default));
            Assert.Empty(await SinPagar());
            var mixta = await Repo(r => r.GuardarAsync(Otra("X"), default));   // en la mixta sí puede estar
            Assert.Equal(mixta.Id, Assert.Single(await SinPagar()).Id);
        }
        finally
        {
            await Sql("DELETE FROM dbo.SFEP_TorneosEquipos_Acesso WHERE IdPrueba = 7461; DELETE FROM dbo.SFEP_Federaciones WHERE IdFederacion = 48;");
        }
    }
}
