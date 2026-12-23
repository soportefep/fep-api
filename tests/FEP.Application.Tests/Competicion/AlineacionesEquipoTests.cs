using FEP.Application.Competicion;
using FEP.Application.Comun;
using FEP.Application.Licencias;
using FEP.Contracts.Competicion;

namespace FEP.Application.Tests.Competicion;

/// <summary>
/// Alineaciones de los equipos con su código, hasta 30 minutos antes de cada partido (antes EquiposAlineaciones.asp y
/// Equipos-Alineaciones-*.asp), y que los cuadros no las enseñen antes de tiempo.
/// </summary>
public sealed class AlineacionesEquipoTests
{
    private const string Codigo = "5-M-1234";
    private static readonly DateTime Partido = new(2031, 6, 8, 12, 0, 0);

    private static JugadorAlineacionFila J(int licencia, decimal puntos, int? nacido = 1980, bool firmado = true, string? categoria = null) =>
        new(licencia, "JUGADOR " + licencia, categoria, null, puntos, nacido, firmado);

    private static DesgloseFila Desglose(params (string Columna, object? Valor)[] columnas) =>
        new(columnas.ToDictionary(c => c.Columna, c => c.Valor, StringComparer.OrdinalIgnoreCase));

    private sealed class Falso : IAlineacionesEquiposRepository, ITorneoCompeticionRepository, ISolicitudClaveRepository, IEnvioCorreo, IReloj
    {
        public List<CorreoSaliente> Correos { get; } = [];
        public string? EmailCapitan { get; set; } = "capitana@ejemplo.test";
        public bool CorreoFunciona { get; set; } = true;
        public bool FichasCaidas { get; set; }
        public bool Configurado => true;

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            lock (Correos) { Correos.Add(correo); }
            return Task.FromResult(CorreoFunciona);
        }

        public Task<FichaClaveFila?> FichaAsync(char tipo, int licencia, CancellationToken ct) =>
            FichasCaidas ? throw new TimeoutException() : Task.FromResult<FichaClaveFila?>(new(1, "CAPITANA", null, null, EmailCapitan));

        public Task<string> ClaveAsync(int idFicha, string nueva, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyDictionary<int, string>> CapitanesAsync(int idTorneo, IReadOnlyCollection<int> equipos, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<int, string>>(equipos.ToDictionary(x => x, x => "CAPITAN " + x));

        public DateTime Ahora { get; set; } = Partido.AddHours(-3);
        public DateTime? Horario { get; set; } = Partido;
        public bool ConFinal { get; set; }
        public string Fase { get; set; } = "Final";
        public (int Avance, int Posicion, int Equipo)[]? Lineas { get; set; }
        public string Modalidad { get; set; } = "ABSOLUTO";
        public string VerCuadros { get; set; } = "S";
        public int? Minutos { get; set; }
        public int? Provincia { get; set; }
        public bool ConResultado { get; set; }
        public List<PartidoEquiposFila> Puestas { get; } = [];
        public List<GuardadoAlineacion> Guardados { get; } = [];

        // El 5 está arriba en las semifinales (contra el 6); el 7 pasa exento.
        public Task<CuadrosTorneoDatos?> CuadrosAsync(int idPrueba, CancellationToken ct) => Task.FromResult<CuadrosTorneoDatos?>(new(
            new(8007, "S", VerCuadros, "EQUIPOS", Modalidad, MinutosTopeAlineaciones: Minutos, Provincia: Provincia),
            [Desglose(("Genero", "M"), ("Tipo", "ABSOLUTO"), ("NumPartidos", 3), ("TopeEdadElim1", 100), ("TopeEdadElim2", 90))],
            [new("M", "ABSOLUTO", Fase, 1)],
            Lineas is { } ls ? [.. ls.Select(l => new LineaTorneoFila("M", "ABSOLUTO", Fase, 1, l.Avance, l.Posicion, l.Equipo, null, null, null))] : [
                new("M", "ABSOLUTO", "Final   ", 1, 2, 1, 5, null, null, null), new("M", "ABSOLUTO", "Final   ", 1, 2, 2, 6, null, null, null),
                new("M", "ABSOLUTO", "Final   ", 1, 2, 3, 7, null, null, null), new("M", "ABSOLUTO", "Final   ", 1, 2, 4, 0, null, null, "E"),
                new("M", "ABSOLUTO", "Final   ", 1, 1, 2, 7, null, null, null),
                .. ConFinal ? new LineaTorneoFila[] { new("M", "ABSOLUTO", "Final", 1, 1, 1, 5, null, null, null) } : [],
            ],
            [], [new(5, "CLUB CINCO"), new(6, "CLUB SEIS"), new(7, "CLUB SIETE"), new(8, "CLUB OCHO"), new(9, " Exento ")], [], new Dictionary<int, string>(),
            Horario is { } h ? [new("M", "ABSOLUTO", "Final", 1, 2, 1, null, h, "Central", "1", null, null),
                .. ConFinal ? new HorarioTorneoFila[] { new("M", "ABSOLUTO", "Final", 1, 1, 1, null, h.AddHours(6), "Central", "1", null, null) } : []] : [],
            ConResultado ? [new("M", "ABSOLUTO", "Final", 1, 2, 1, null, "2/1", "S", "N", null, null)] : [], Puestas));

        public Task<InscritosTorneoDatos?> InscritosAsync(int idPrueba, CancellationToken ct) => throw new NotSupportedException();
        public Task<EquiposTorneoDatos?> EquiposAsync(int idPrueba, CancellationToken ct) => throw new NotSupportedException();

        public Task<EquipoAlineacionFila?> EquipoAsync(int id, CancellationToken ct) => Task.FromResult(id is 5 or 6 or 7
            ? new EquipoAlineacionFila(id, 8007, "CTO. EQUIPOS", $"{id}-M-1234", null, "CAPITANA", 2031,
                [J(1, 100), J(2, 90), J(3, 80), J(4, 70), J(5, 60), J(6, 50), J(7, 40, firmado: false)], "J", 500, "club@ejemplo.test")
            : null);

        public Task<IReadOnlyList<ParejaGuardadaFila>> GuardadasAsync(int idEquipo, int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ParejaGuardadaFila>>([new("M", "ABSOLUTO", "Final", 1, 2, 1, 1, 1, 2)]);

        public Task GuardarAsync(GuardadoAlineacion alineacion, CancellationToken ct)
        {
            Guardados.Add(alineacion);
            return Task.CompletedTask;
        }

        public DateTimeOffset AhoraUtc => AhoraMadrid.ToUniversalTime();
        public DateTimeOffset AhoraMadrid => new(Ahora, TimeSpan.FromHours(2));
        public DateOnly HoyMadrid => DateOnly.FromDateTime(Ahora);
    }

    private static AlineacionesEquipo Caso(Falso f) => new(f, f, new IntentosCodigoAlineacion(f), f, new EmailCapitan(f), f);

    private static async Task<GuardarAlineacionDto> Peticion(Falso f, int equipo, bool soloComprobar, params (int, int)[] parejas)
    {
        var lista = await Caso(f).ConsultarAsync(equipo, $"{equipo}-M-1234", default);
        return new($"{equipo}-M-1234", lista.Valor!.Eliminatorias[0].Clave, [.. parejas.Select(p => new ParejaElegidaDto(p.Item1, p.Item2))], soloComprobar);
    }

    [Fact]
    public async Task Con_el_codigo_ve_sus_partidos_con_rival_y_hora_tope()
    {
        var r = await Caso(new Falso()).ConsultarAsync(5, " 5-m-1234 ", default);

        Assert.Equal(EstadoAccesoEquipo.Correcto, r.Estado);
        Assert.Equal(("CLUB CINCO", 30, 7), (r.Valor!.Nombre, r.Valor.MinutosAntes, r.Valor.Jugadores.Count));
        var e = Assert.Single(r.Valor.Eliminatorias);
        Assert.Equal(("CLUB SEIS", "Semifinales", "abierta"), (e.Rival, e.Ronda, e.Estado));
        Assert.Equal(Partido.AddMinutes(-30), e.Tope!.Value.DateTime);
        Assert.Equal([(1, (int?)1, (int?)2), (2, null, null), (3, null, null)], e.Parejas.Select(p => (p.Partido, p.Licencia1, p.Licencia2)));
    }

    [Theory]
    [InlineData(60, 60)]
    [InlineData(15, 15)]
    [InlineData(0, 30)]
    [InlineData(null, 30)]
    public async Task El_plazo_es_el_del_torneo_y_sin_el_30_minutos(int? delTorneo, int minutos)
    {
        var f = new Falso { Minutos = delTorneo, Ahora = Partido.AddMinutes(-minutos) };
        var r = await Caso(f).ConsultarAsync(5, "5-M-1234", default);
        Assert.Equal((minutos, Partido.AddMinutes(-minutos), "abierta"),
            (r.Valor!.MinutosAntes, r.Valor.Eliminatorias[0].Tope!.Value.DateTime, r.Valor.Eliminatorias[0].Estado));

        // Mientras se puede cambiar, el cuadro no la enseña; un minuto después está cerrada y sale.
        f.Puestas.Add(new("M", "ABSOLUTO", "Final", 1, 2, 1, 1, 5, 0, "ANA", "BEA", null, null, 0, 0, 0, 0, 0, 0, "", "", "0", "0"));
        async Task<object?> EnElCuadro() => (await new ConsultarCompeticionTorneo(f, f).CuadrosAsync(8007, default))![0].Rondas[0].Partidos[0].Enfrentamiento;
        Assert.Null(await EnElCuadro());
        var peticion = await Peticion(f, 5, false, (1, 2), (3, 4), (5, 6));
        f.Ahora = f.Ahora.AddMinutes(1);
        Assert.NotNull(await EnElCuadro());
        var tarde = await Caso(f).GuardarAsync(5, peticion, default);
        Assert.Equal(EstadoAccesoEquipo.Cerrada, tarde.Estado);
        Assert.Contains($"se cierra {minutos} minutos antes", tarde.Mensaje, StringComparison.Ordinal);
        Assert.Empty(f.Guardados);
    }

    [Theory]
    [InlineData(35, 60)]
    [InlineData(38, 60)]
    [InlineData(28, 0)]
    [InlineData(null, 0)]
    public async Task En_canarias_el_plazo_va_en_su_hora(int? provincia, int retraso)
    {
        // El reloj da la hora de Madrid: allí el tope llega una hora después.
        var f = new Falso { Provincia = provincia, Ahora = Partido.AddMinutes(retraso - 30) };
        f.Puestas.Add(new("M", "ABSOLUTO", "Final", 1, 2, 1, 1, 5, 0, "ANA", "BEA", null, null, 0, 0, 0, 0, 0, 0, "", "", "0", "0"));
        async Task<object?> EnElCuadro() => (await new ConsultarCompeticionTorneo(f, f).CuadrosAsync(8007, default))![0].Rondas[0].Partidos[0].Enfrentamiento;
        var e = (await Caso(f).ConsultarAsync(5, "5-M-1234", default)).Valor!.Eliminatorias[0];
        Assert.Equal(("abierta", Partido.AddMinutes(-30), Partido), (e.Estado, e.Tope!.Value.DateTime, e.Horario!.Value.DateTime));   // la hora se enseña tal cual
        Assert.Equal(f.AhoraMadrid.ToUniversalTime(), e.Tope.Value.ToUniversalTime());
        Assert.Null(await EnElCuadro());
        var peticion = await Peticion(f, 5, false, (1, 2), (3, 4), (5, 6));
        f.Ahora = f.Ahora.AddMinutes(1);
        Assert.NotNull(await EnElCuadro());
        Assert.Equal(EstadoAccesoEquipo.Cerrada, (await Caso(f).GuardarAsync(5, peticion, default)).Estado);
        Assert.Empty(f.Guardados);
    }

    [Fact]
    public async Task El_exento_no_es_partido_y_sin_rival_todavia_si()
    {
        var r = await Caso(new Falso()).ConsultarAsync(7, "7-M-1234", default);
        var e = Assert.Single(r.Valor!.Eliminatorias);
        Assert.Equal(("Final", null, "abierta"), (e.Ronda, e.Rival, e.Estado));
    }

    [Fact]
    public async Task Con_los_cuadros_ocultos_no_sale_ningun_partido()
    {
        var r = await Caso(new Falso { VerCuadros = "N" }).ConsultarAsync(5, Codigo, default);
        Assert.Empty(r.Valor!.Eliminatorias);
    }

    [Theory]
    [InlineData(-31, true)]
    [InlineData(-30, true)]
    [InlineData(-29, false)]
    [InlineData(60, false)]
    public async Task Se_guarda_hasta_30_minutos_antes_aunque_la_pagina_llevara_rato_abierta(int minutos, bool guarda)
    {
        var f = new Falso();
        var p = await Peticion(f, 5, false, (1, 2), (3, 4), (5, 6));
        f.Ahora = Partido.AddMinutes(minutos);
        var r = await Caso(f).GuardarAsync(5, p, default);

        Assert.Equal(guarda, r.Valor?.Guardado ?? false);
        Assert.Equal(guarda ? 1 : 0, f.Guardados.Count);
        Assert.Equal(guarda ? null : "cerrada", r.Motivo);
    }

    [Fact]
    public async Task Guarda_en_su_lado_del_cruce()
    {
        var f = new Falso();
        await Caso(f).GuardarAsync(5, await Peticion(f, 5, false, (1, 2), (3, 4), (5, 6)), default);
        await Caso(f).GuardarAsync(6, await Peticion(f, 6, false, (1, 2), (3, 4), (5, 6)), default);

        Assert.Equal([(5, 1, (int?)6), (6, 2, 5)], f.Guardados.Select(g => (g.IdEquipo, g.Lado, g.Rival)));
        Assert.All(f.Guardados, g => Assert.Equal(("M", "ABSOLUTO", "Final", 1, 2, 1), (g.Genero, g.Categoria, g.Cuadro, g.Nivel, g.Avance, g.Posicion)));
        Assert.Equal([(1, 2), (3, 4), (5, 6)], f.Guardados[0].Parejas.Select(p => (p.Jugador1.Licencia, p.Jugador2.Licencia)));
    }

    [Fact]
    public async Task Al_guardar_manda_la_alineacion_al_equipo_y_al_capitan_por_separado()
    {
        var f = new Falso();
        var r = await Caso(f).GuardarAsync(5, await Peticion(f, 5, true, (1, 2), (3, 4), (5, 6)), default);
        Assert.Empty(f.Correos);   // solo comprobar

        r = await Caso(f).GuardarAsync(5, await Peticion(f, 5, false, (1, 2), (3, 4), (5, 6)), default);
        Assert.True(r.Valor!.CorreoEnviado);
        Assert.Equal(["capitana@ejemplo.test", "club@ejemplo.test"], f.Correos.Select(c => c.Para).Order());
        Assert.All(f.Correos, c =>
        {
            Assert.Null(c.Copia);
            Assert.Contains("CLUB CINCO vs CLUB SEIS", c.Texto, StringComparison.Ordinal);
            Assert.Contains("Partido 2: JUGADOR 3 - JUGADOR 4", c.Texto, StringComparison.Ordinal);
            Assert.Contains("hasta las 11:30 del domingo 8 de junio", c.Texto, StringComparison.Ordinal);
            Assert.DoesNotContain(Codigo, c.Texto, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Si_el_correo_falla_la_alineacion_queda_guardada()
    {
        var f = new Falso { CorreoFunciona = false, FichasCaidas = true };
        var r = await Caso(f).GuardarAsync(5, await Peticion(f, 5, false, (1, 2), (3, 4), (5, 6)), default);

        Assert.Equal((true, false), (r.Valor!.Guardado, r.Valor.CorreoEnviado));
        Assert.Single(f.Guardados);
        Assert.Equal("club@ejemplo.test", Assert.Single(f.Correos).Para);
    }

    [Fact]
    public async Task Ensena_el_equipo_rival_y_su_capitan()
    {
        var r = await Caso(new Falso()).ConsultarAsync(5, Codigo, default);
        Assert.Equal(("CLUB SEIS", "CAPITAN 6"), (r.Valor!.Eliminatorias[0].Rival, r.Valor.Eliminatorias[0].CapitanRival));
        Assert.Null((await Caso(new Falso()).ConsultarAsync(7, "7-M-1234", default)).Valor!.Eliminatorias[0].CapitanRival);
    }

    [Fact]
    public void En_menores_mixtos_hay_partidos_de_chicos_y_de_chicas()
    {
        JugadorAlineacionFila[] equipo = [.. Enumerable.Range(1, 6).Select(i => J(i, 10) with { Genero = i is 3 or 4 ? "F" : "M" })];
        Assert.Empty(Comprobar("MENORES", [9, 11, 10], equipo, (1, 2), (3, 4), (5, 6)).Errores);
        Assert.Equal(["JUGADOR 3 no puede jugar el partido 1: es de chicos.", "JUGADOR 2 no puede jugar el partido 2: es de chicas."],
            Comprobar("MENORES", [9, 11, 10], equipo, (1, 3), (2, 4), (5, 6)).Errores);
    }

    [Fact]
    public async Task La_ronda_siguiente_no_se_abre_hasta_jugar_la_anterior()
    {
        static EliminatoriaEquipoDto Final(AlineacionesEquipoDto d) => d.Eliminatorias.Single(x => x.Ronda == "Final");
        var f = new Falso { ConFinal = true };
        var antes = (await Caso(f).ConsultarAsync(5, Codigo, default)).Valor!;
        Assert.Equal(("abierta", "ronda-anterior"), (antes.Eliminatorias.Single(x => x.Ronda == "Semifinales").Estado, Final(antes).Estado));

        // Tampoco saltándose la pantalla.
        var r = await Caso(f).GuardarAsync(5, new(Codigo, Final(antes).Clave, [new(1, 2), new(3, 4), new(5, 6)], false), default);
        Assert.Equal((EstadoAccesoEquipo.Cerrada, "ronda-anterior"), (r.Estado, r.Motivo));
        Assert.Empty(f.Guardados);

        f.ConResultado = true;
        Assert.Equal("abierta", Final((await Caso(f).ConsultarAsync(5, Codigo, default)).Valor!).Estado);

        // Quien pasó exento no tiene ronda anterior que jugar.
        Assert.NotEqual("ronda-anterior", Final((await Caso(new Falso()).ConsultarAsync(7, "7-M-1234", default)).Valor!).Estado);
    }

    // Copa de 2026: el «Final» se jugó a las 15:30, el «Semifinales» a las 20:00 y el «Cuartos» no se jugó.
    [Fact]
    public async Task En_el_descenso_a_tres_se_pone_en_cualquier_orden()
    {
        var f = new Falso { Fase = "Descenso", Lineas = [(3, 1, 5), (3, 2, 6), (2, 1, 6), (2, 2, 7), (1, 1, 7), (1, 2, 5), (0, 1, 5)] };
        foreach (var equipo in new[] { 5, 6, 7 })
        {
            var d = (await Caso(f).ConsultarAsync(equipo, $"{equipo}-M-1234", default)).Valor!;
            Assert.Equal(2, d.Eliminatorias.Count);
            Assert.All(d.Eliminatorias, e => Assert.Equal("abierta", e.Estado));
        }
        var c = (await new ConsultarCompeticionTorneo(f, f).CuadrosAsync(8007, default))![0];
        Assert.Equal(["Partido 1", "Partido 2", "Partido 3"], c.Rondas.Select(r => r.Nombre));
        Assert.Null(c.Campeon);   // ganar el último partido no es ganar nada
    }

    [Fact]
    public async Task El_descenso_a_cuatro_sigue_por_rondas()
    {
        var f = new Falso { Fase = "Descenso", Lineas = [(2, 1, 5), (2, 2, 6), (2, 3, 7), (2, 4, 8), (1, 1, 5)] };
        var d = (await Caso(f).ConsultarAsync(5, Codigo, default)).Valor!;
        Assert.Equal([("Final", "ronda-anterior"), ("Semifinales", "abierta")], d.Eliminatorias.Select(e => (e.Ronda, e.Estado)).Order());
    }

    [Fact]
    public async Task Un_equipo_llamado_exento_es_un_bye()
    {
        var f = new Falso { Lineas = [(2, 1, 5), (2, 2, 9), (1, 1, 5)] };
        var e = Assert.Single((await Caso(f).ConsultarAsync(5, Codigo, default)).Valor!.Eliminatorias);
        Assert.Equal(("Final", "abierta"), (e.Ronda, e.Estado));
        var rival = (await new ConsultarCompeticionTorneo(f, f).CuadrosAsync(8007, default))![0].Rondas[0].Partidos[0].Pareja2!;
        Assert.Equal((null, "BYE"), (rival.IdPareja, Assert.Single(rival.Jugadores)));
    }

    [Fact]
    public async Task A_las_00_00_la_hora_esta_por_publicar()
    {
        var f = new Falso { Horario = Partido.Date, Ahora = Partido.Date.AddHours(9) };
        var e = Assert.Single((await Caso(f).ConsultarAsync(5, Codigo, default)).Valor!.Eliminatorias);
        Assert.Equal(("abierta", null, null), (e.Estado, e.Horario, e.Tope));

        // Y mientras se pueda cambiar, el cuadro no la enseña.
        f.Puestas.Add(new("M", "ABSOLUTO", "Final", 1, 2, 1, 1, 5, 0, "ANA", "BEA", null, null, 0, 0, 0, 0, 0, 0, "", "", "0", "0"));
        Assert.Null((await new ConsultarCompeticionTorneo(f, f).CuadrosAsync(8007, default))![0].Rondas[0].Partidos[0].Enfrentamiento);
    }

    [Fact]
    public async Task Quien_pasa_por_un_bye_pone_la_alineacion_sin_rival_ni_hora()
    {
        var f = new Falso();
        var final = Assert.Single((await Caso(f).ConsultarAsync(7, "7-M-1234", default)).Valor!.Eliminatorias);   // la del BYE no sale
        var r = await Caso(f).GuardarAsync(7, new("7-M-1234", final.Clave, [new(1, 2), new(3, 4), new(5, 6)], false), default);

        Assert.True(r.Valor!.Guardado);
        var g = Assert.Single(f.Guardados);
        Assert.Equal((1, 2, null), (g.Avance, g.Lado, g.Rival));
        Assert.All(f.Correos, c =>
        {
            Assert.Contains("vs rival por decidir", c.Texto, StringComparison.Ordinal);
            Assert.Contains("hasta 30 minutos antes del partido", c.Texto, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Con_resultado_no_se_puede_cambiar_y_sin_hora_si()
    {
        var f = new Falso { ConResultado = true };
        var r = await Caso(f).GuardarAsync(5, await Peticion(f, 5, false, (1, 2), (3, 4), (5, 6)), default);
        Assert.Equal((EstadoAccesoEquipo.Cerrada, "jugada"), (r.Estado, r.Motivo));
        Assert.Empty(f.Guardados);

        f = new Falso { Horario = null };
        Assert.True((await Caso(f).GuardarAsync(5, await Peticion(f, 5, false, (1, 2), (3, 4), (5, 6)), default)).Valor!.Guardado);
    }

    [Fact]
    public async Task Solo_comprobar_o_con_errores_no_guarda()
    {
        var f = new Falso();
        Assert.True((await Caso(f).GuardarAsync(5, await Peticion(f, 5, true, (1, 2), (3, 4), (5, 6)), default)).Valor!.Valido);
        var r = await Caso(f).GuardarAsync(5, await Peticion(f, 5, false, (5, 6), (3, 4), (1, 7)), default);

        Assert.False(r.Valor!.Guardado);
        Assert.Contains(r.Valor.Errores, e => e.Contains("JUGADOR 7 todavía no ha firmado", StringComparison.Ordinal));
        Assert.Contains("La pareja del partido 2 (150 puntos) no puede tener más puntos que la del partido 1 (110 puntos).", r.Valor.Errores);
        Assert.Empty(f.Guardados);
    }

    [Fact]
    public async Task Ni_partidos_de_otro_ni_codigos_equivocados()
    {
        var f = new Falso();
        var caso = Caso(f);
        var ajeno = (await Peticion(f, 7, false, (1, 2))) with { Codigo = Codigo };
        Assert.Equal(EstadoAccesoEquipo.DatosIncorrectos, (await caso.GuardarAsync(5, ajeno, default)).Estado);
        Assert.Equal(EstadoAccesoEquipo.NoExiste, (await caso.ConsultarAsync(99, Codigo, default)).Estado);
        Assert.Equal(EstadoAccesoEquipo.DatosIncorrectos, (await caso.ConsultarAsync(5, " ", default)).Estado);

        // Con cinco fallos (los que pueda meter un rival) el capitán/a sigue entrando; a los 30 se bloquea.
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(EstadoAccesoEquipo.CodigoIncorrecto, (await caso.ConsultarAsync(5, "6-M-1234", default)).Estado);
        }
        Assert.Equal(EstadoAccesoEquipo.Correcto, (await caso.ConsultarAsync(5, Codigo, default)).Estado);
        for (var i = 0; i < IntentosCodigoAlineacion.Maximo; i++)
        {
            await caso.ConsultarAsync(5, "mal", default);
        }
        Assert.Equal(EstadoAccesoEquipo.Bloqueado, (await caso.ConsultarAsync(5, Codigo, default)).Estado);
    }

    [Theory]
    [InlineData(5, "WO", "Ren")]
    [InlineData(6, "Ren", "WO")]   // guardado con el equipo de abajo primero: se da la vuelta
    public void Cada_observacion_del_cruce_va_con_su_equipo(int equipo1, string arriba, string abajo)
    {
        PartidoEquiposFila P(int numero, string obs1, string obs2) => new("M", "ABSOLUTO", "Final", 1, 1, 1, numero, equipo1, 11 - equipo1,
            "ANA", "BEA", "EVA", "FE", 0, 0, 0, 0, 0, 0, obs1, obs2, "0", "0");
        var partidos = ConsultarCompeticionTorneo.Enfrentamiento([P(1, "WO", "Ren"), P(2, "--", "")], 6)!;
        Assert.Equal((arriba, abajo, "WO"), (partidos[0].Incidencia1, partidos[0].Incidencia2, partidos[0].Incidencia));
        Assert.Equal((null, null, null), (partidos[1].Incidencia1, partidos[1].Incidencia2, partidos[1].Incidencia));
    }

    [Fact]
    public async Task Los_cuadros_no_ensenan_las_parejas_hasta_que_ya_no_se_pueden_cambiar()
    {
        var f = new Falso();
        f.Puestas.Add(new("M", "ABSOLUTO", "Final", 1, 2, 1, 1, 5, 0, "ANA", "BEA", null, null, 0, 0, 0, 0, 0, 0, "", "", "0", "0"));
        async Task<IReadOnlyList<PartidoEliminatoriaDto>?> Publicadas() =>
            (await new ConsultarCompeticionTorneo(f, f).CuadrosAsync(8007, default))![0].Rondas[0].Partidos[0].Enfrentamiento;

        f.Ahora = Partido.AddMinutes(-30);
        Assert.Null(await Publicadas());
        f.Ahora = Partido.AddMinutes(-29);
        Assert.Equal(["ANA", "BEA"], Assert.Single((await Publicadas())!).Jugadores1);
        f.Ahora = Partido.AddDays(-1);
        f.ConResultado = true;
        Assert.NotNull(await Publicadas());
    }

    private static (IReadOnlyList<string> Errores, IReadOnlyList<string> Avisos) Comprobar(
        string modalidad, int?[] topes, JugadorAlineacionFila[] equipo, params (int?, int?)[] parejas) =>
        ReglasAlineacion.Comprobar(modalidad, 2031, topes, equipo, parejas);

    [Fact]
    public void Incompleta_repetidos_o_de_otro_equipo_no_vale()
    {
        JugadorAlineacionFila[] equipo = [J(1, 10), J(2, 10), J(3, 10), J(4, 10)];
        Assert.Equal(["Elige los dos jugadores/as de cada partido."], Comprobar("ABSOLUTO", [null, null], equipo, (1, 2), (3, null)).Errores);
        Assert.Equal(["Elige los dos jugadores/as de cada partido."], Comprobar("ABSOLUTO", [null, null], equipo, (1, 2)).Errores);
        Assert.Equal(["Alguno de los jugadores/as elegidos no es de este equipo."], Comprobar("ABSOLUTO", [null], equipo, (1, 9)).Errores);
        Assert.Equal(["En el partido 1 has elegido dos veces a JUGADOR 1."], Comprobar("ABSOLUTO", [null], equipo, (1, 1)).Errores);
        Assert.Equal(["JUGADOR 1 está en más de un partido (1, 2)."], Comprobar("SEL_ABS", [null, null], equipo, (1, 2), (1, 3)).Errores);
        Assert.Empty(Comprobar("ABSOLUTO", [null, null], equipo, (1, 2), (3, 4)).Errores);
    }

    [Fact]
    public void En_veteranos_a_3_partidos_cuenta_la_suma_de_edades_y_no_los_puntos()
    {
        JugadorAlineacionFila[] equipo = [J(1, 1, 1981), J(2, 1, 1981), J(3, 99, 1986), J(4, 99, 1987), J(5, 50, 1990), J(6, 50, null)];
        Assert.Equal("La pareja tiene que sumar 100 años o más", ReglasAlineacion.Requisito("VETERANOS", 3, 100));

        var r = Comprobar("VETERANOS", [100, 90, 0], equipo, (1, 2), (3, 4), (5, 6));
        Assert.Equal(["La pareja del partido 2 suma 89 años y tiene que sumar 90 o más."], r.Errores);
        Assert.Empty(r.Avisos);

        // Sin fecha de nacimiento no se puede comprobar: avisa. En el partido 2 se puede repetir, como en la web anterior.
        r = Comprobar("SEL_VET", [null, 80, 70], equipo, (1, 2), (1, 3), (5, 6));
        Assert.Empty(r.Errores);
        Assert.Equal(2, r.Avisos.Count);
        Assert.NotEmpty(Comprobar("VETERANOS", [null, null, null], equipo, (1, 2), (3, 4), (1, 5)).Errores);

        // A 2 partidos, por puntos.
        Assert.Single(Comprobar("VETERANOS", [100, 100], equipo, (1, 2), (3, 4)).Errores);
    }

    [Fact]
    public void En_menores_exige_la_categoria_y_a_3_partidos_solo_compara_el_tercero_con_el_primero()
    {
        JugadorAlineacionFila[] equipo =
            [J(1, 50, categoria: "CAD"), J(2, 50, categoria: "CADETE"), J(3, 90, categoria: "INF"), J(4, 90), J(5, 60), J(6, 60)];
        Assert.Equal("Categoría cadete", ReglasAlineacion.Requisito("MENORES", 3, 5));

        var r = Comprobar("MENORES", [5, 6, null], equipo, (1, 2), (3, 4), (5, 6));
        Assert.Equal(
            ["JUGADOR 4 no puede jugar el partido 2: no consta en la categoría infantil.",
             "La pareja del partido 3 (120 puntos) no puede tener más puntos que la del partido 1 (100 puntos)."], r.Errores);
        Assert.Empty(r.Avisos);

        // Vale también la categoría superior que tenga puesta.
        equipo[3] = equipo[3] with { CategoriaSuperior = "INF" };
        equipo[4] = equipo[4] with { Puntos = 10 };
        Assert.Empty(Comprobar("MENORES", [5, 6, null], equipo, (1, 2), (3, 4), (5, 6)).Errores);
    }

    [Theory]
    [InlineData(null, null, 1, 1)]
    [InlineData(0, 6, 1, 1)]        // el rival ya está abajo
    [InlineData(6, 0, 1, 2)]        // fila al revés: el rival está en «Equipo1», no se pisa
    [InlineData(6, 5, 1, 2)]
    [InlineData(5, 6, 2, 1)]
    [InlineData(0, 0, 2, 2)]
    public void Nunca_pisa_el_lado_del_rival(int? equipo1, int? equipo2, int lado, int esperado) =>
        Assert.Equal(esperado, AlineacionesEquipo.LadoEnFila(5, 6, lado, equipo1, equipo2));
}
