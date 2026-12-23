using FEP.Application.Competicion;
using FEP.Contracts.Competicion;

namespace FEP.Application.Tests.Competicion;

/// <summary>
/// Pago con tarjeta de los torneos por equipos: preinscripción del club (antes Camp_Equipos_TPV.asp) y cuota de cada equipo
/// (antes Camp_Liga_TPV.asp y sus notificaciones).
/// </summary>
public sealed class PagoEquiposTests
{
    /// <summary>Clave inventada (24 bytes en base64), solo para los tests.</summary>
    internal const string Clave = "MDEyMzQ1Njc4OWFiY2RlZmdoaWprbG1u";

    internal static OpcionesPagoInscripcion Pago(bool configurado = true) => new()
    {
        UrlRedsys = "https://sis-t.redsys.es:25443/sis/realizarPago",
        CodigoComercio = configurado ? "999008881" : null,
        Terminal = "002",
        Clave = configurado ? Clave : null,
        UrlNotificacion = "https://api.ejemplo.test/api/v1/competicion/inscripciones/parejas/pago/notificacion",
        UrlWeb = "https://web.ejemplo.test/",
    };

    internal static readonly OpcionesPagoEquipos Opciones = new()
    {
        UrlNotificacion = "https://api.ejemplo.test/api/v1/competicion/equipos/pagos/notificacion",
    };

    internal sealed class Falso : IPagosEquiposRepository
    {
        public PreinscripcionPagoFila? Preinscripcion { get; set; } =
            new(7, 30153, "CTO. EQUIPOS", "CLUB UNO", 120m, null, "P", 0);

        public EquipoPagoFila? Equipo { get; set; } =
            new(10, 30153, "CTO. EQUIPOS", "LOS DE PRUEBA", "M", 60m, null, null, 0);

        public List<(string Tipo, int Id, string Respuesta)> Anotados { get; } = [];
        public List<string> Pedidos { get; } = [];

        public Task<PreinscripcionPagoFila?> PreinscripcionAsync(int idAcceso, CancellationToken ct) =>
            Task.FromResult(idAcceso == 7 ? Preinscripcion : null);

        public Task<EquipoPagoFila?> EquipoAsync(int idEquipo, CancellationToken ct) => Task.FromResult(idEquipo == 10 ? Equipo : null);

        public Task<IReadOnlyList<EquipoPagoFila>> EquiposAsync(IReadOnlyCollection<int> idEquipos, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EquipoPagoFila>>(Equipo is { } e && idEquipos.Contains(e.IdEquipo) ? [e] : []);

        public Task<int> NuevoPedidoPreinscripcionAsync(int idAcceso, CancellationToken ct)
        {
            Pedidos.Add($"preinscripcion {idAcceso}");
            return Task.FromResult(4100);
        }

        public Task<int> NuevoPedidoEquipoAsync(int idEquipo, decimal importe, CancellationToken ct)
        {
            Pedidos.Add($"equipo {idEquipo} {importe}");
            return Task.FromResult(4101);
        }

        /// <summary>Pedido anterior que se ha vuelto a poner, y a qué.</summary>
        public (bool DeAcceso, int[] Ids, int Pedido)? Recuperado { get; private set; }

        public Task<bool> RecuperarPedidoAsync(bool deAcceso, IReadOnlyCollection<int> ids, int pedido, CancellationToken ct)
        {
            var vale = deAcceso ? ids.Contains(7) && Preinscripcion?.CodigoPasarela != "0000" : ids.Contains(10) && Equipo?.ResultadoTpv != "0000";
            Recuperado = vale ? (deAcceso, [.. ids], pedido) : null;
            return Task.FromResult(vale);
        }

        public Task<PedidoEquiposFila?> PorPedidoAsync(int pedido, CancellationToken ct) => Task.FromResult(pedido switch
        {
            _ when Recuperado is { } rec && rec.Pedido == pedido && Equipo is { } e =>
                new PedidoEquiposFila(PagoEquipos.Equipo, e.IdEquipo, e.IdTorneo, e.Torneo, e.NombreEquipo, e.Cuota, false),
            4100 when Preinscripcion is { } p => new PedidoEquiposFila(PagoEquipos.Preinscripcion, p.IdAcceso, p.IdTorneo, p.Torneo, p.Club, p.Precio, p.CodigoPasarela == "0000"),
            4101 when Equipo is { } e => new PedidoEquiposFila(PagoEquipos.Equipo, e.IdEquipo, e.IdTorneo, e.Torneo, e.NombreEquipo, e.Cuota, e.ResultadoTpv == "0000"),
            4200 => new PedidoEquiposFila(PagoEquipos.Equipo, 801, 28854, "COPA DE ESPAÑA", "MADRID 1", 320m, false, 2, 1),
            _ => (PedidoEquiposFila?)null,
        });

        public Task<bool> MarcarPagadoAsync(PedidoEquiposFila p, int pedido, CancellationToken ct)
        {
            Anotados.Add((p.Tipo, p.Id, "0000"));
            return Task.FromResult(true);
        }

        public Task AnotarRechazoAsync(PedidoEquiposFila p, int pedido, string respuesta, CancellationToken ct)
        {
            Anotados.Add((p.Tipo, p.Id, respuesta));
            return Task.CompletedTask;
        }

        public List<EquipoCopaFila> Copa { get; } =
        [
            new(801, "MADRID 1", "M", 1, 160m, null, null),
            new(802, "MADRID 2", "F", 2, 160m, null, null),
            new(803, "MADRID 3", "M", 3, 160m, "0000", null),
        ];

        public string NombreCopa { get; init; } = "COPA DE ESPAÑA";

        public List<(int, decimal)> PedidoCopa { get; } = [];

        public Task<TorneoPagoFila?> TorneoAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult(idTorneo is 28854 or 30153 ? new TorneoPagoFila(idTorneo, NombreCopa, 0) : null);

        public Task<IReadOnlyList<FederacionCopaFila>> FederacionesCopaAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<FederacionCopaFila>>(idTorneo == 28854 ? [new(1, "MAD", "FEDERACIÓN MADRILEÑA DE PÁDEL"), new(2, "CAT", null)] : []);

        public Task<IReadOnlyList<EquipoCopaFila>> EquiposCopaAsync(int idTorneo, int idFederacion, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EquipoCopaFila>>(idFederacion == 1 ? Copa : []);

        public Task<int> NuevoPedidoCopaAsync(int idTorneo, IReadOnlyList<(int IdEquipo, decimal Importe)> equipos, CancellationToken ct)
        {
            PedidoCopa.AddRange(equipos);
            return Task.FromResult(4200);
        }

        public List<ClaveFederacionFila> Claves { get; } = [new("FED-MAD-1", "fed@ejemplo.test")];
        public List<(int IdEquipo, decimal Importe)> Transferidos { get; } = [];
        public bool SeAdelantaElPago { get; init; }

        public Task<IReadOnlyList<ClaveFederacionFila>> ClavesFederacionAsync(int idTorneo, int idFederacion, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClaveFederacionFila>>(idFederacion == 1 ? Claves : []);

        public async Task<bool> TransferenciaAsync(
            int idTorneo, IReadOnlyList<(int IdEquipo, decimal Importe)> equipos, string archivo, DateTime ahora, Func<Task> guardar, CancellationToken ct)
        {
            if (SeAdelantaElPago)
            {
                return false;
            }

            await guardar();
            Transferidos.AddRange(equipos);
            return true;
        }
    }

    internal static PagoEquipos Caso(Falso f, bool configurado = true, string? cuenta = null, EliminacionCopaSinPagar? sinPagar = null) =>
        new(f, Pago(configurado), Opciones, new OpcionesPreinscripcion { Cuenta = cuenta }, null, sinPagar);

    private sealed class RelojEn(DateTime ahora) : FEP.Application.Comun.IReloj
    {
        public DateTimeOffset AhoraMadrid => FEP.Application.Comun.HoraMadrid.ConDesfase(ahora);
        public DateTimeOffset AhoraUtc => AhoraMadrid.ToUniversalTime();
        public DateOnly HoyMadrid => DateOnly.FromDateTime(ahora);
    }

    [Theory]
    [InlineData(4, EstadoPagoEquipos.Listo)]
    [InlineData(5, EstadoPagoEquipos.NoDisponible)]
    public async Task Una_preinscripcion_sin_finalizar_se_paga_hasta_5_minutos_tras_el_cierre(int minutos, EstadoPagoEquipos esperado)
    {
        var cierre = new DateTime(2026, 12, 20, 14, 0, 0);
        var f = new Falso { Preinscripcion = new(7, 30153, "CTO. EQUIPOS", "Club Uno", 120m, null, "P", 0, null, cierre) };
        var caso = new PagoEquipos(f, Pago(true), Opciones, null, new RelojEn(cierre.AddMinutes(minutos)));

        Assert.Equal(esperado, (await caso.PagarPreinscripcionAsync(7, CancellationToken.None)).Estado);

        // Lo que el banco ya ha cobrado consta como pagado aunque llegue tarde.
        Assert.True((await caso.ConfirmarPagoAsync(Respuesta("4100", "12000"), CancellationToken.None)).Valor!.Pagado);
    }

    [Fact]
    public async Task Sin_pasarela_la_Copa_se_puede_pagar_solo_por_transferencia()
    {
        var f = new Falso();
        var copa = await Caso(f, configurado: false, cuenta: "ES00").CopaConEquiposAsync(28854, 1, CancellationToken.None);

        Assert.Equal((true, false, "ES00", true), (copa!.Disponible, copa.ConTarjeta, copa.Cuenta, copa.Equipos[0].SePuedePagar));
        Assert.Equal(EstadoPagoEquipos.NoDisponible,
            (await Caso(f, configurado: false, cuenta: "ES00").PagarCopaAsync(28854, new PagarCopaDto(1, [801]), CancellationToken.None)).Estado);
        Assert.Empty(f.PedidoCopa);
    }

    internal static ConfirmarPagoInscripcionDto Respuesta(string pedido, string importe, string respuesta = "0000", string clave = Clave, string datos = "")
    {
        var parametros = FirmaRedsys.Parametros(new Dictionary<string, string>
        {
            ["Ds_Order"] = pedido, ["Ds_Response"] = respuesta, ["Ds_Amount"] = importe, ["Ds_MerchantCode"] = "999008881",
            ["Ds_MerchantData"] = datos,
        });
        var firma = FirmaRedsys.Firmar(clave, pedido, parametros).Replace('+', '-').Replace('/', '_');
        return new(FirmaRedsys.Version, parametros, firma);
    }

    private static Dictionary<string, string> Parametros(PagoRedsysDto pago) =>
        System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(Convert.FromBase64String(pago.Parametros))!;

    [Fact]
    public async Task La_preinscripcion_se_paga_por_su_precio_con_un_pedido_nuevo()
    {
        var f = new Falso();
        var r = await Caso(f).PagarPreinscripcionAsync(7, CancellationToken.None);

        Assert.Equal(EstadoPagoEquipos.Listo, r.Estado);
        Assert.Equal(["preinscripcion 7"], f.Pedidos);
        Assert.Equal(("preinscripcion", 120m, "Preinscripción de CLUB UNO"), (r.Valor!.Tipo, r.Valor.Importe, r.Valor.Concepto));
        var valores = Parametros(r.Valor.Pago);
        Assert.Equal(FirmaRedsys.Firmar(Clave, "4100", r.Valor.Pago.Parametros), r.Valor.Pago.Firma);
        Assert.Equal("12000", FirmaRedsys.Valor(valores!, "DS_MERCHANT_AMOUNT"));
        Assert.Equal("4100", FirmaRedsys.Valor(valores!, "DS_MERCHANT_ORDER"));
        Assert.Equal("C", FirmaRedsys.Valor(valores!, "DS_MERCHANT_PAYMETHODS"));
        Assert.Equal("https://web.ejemplo.test/pago-equipos", FirmaRedsys.Valor(valores!, "DS_MERCHANT_URLOK"));
        Assert.Equal(Opciones.UrlNotificacion, FirmaRedsys.Valor(valores!, "DS_MERCHANT_MERCHANTURL"));
    }

    [Fact]
    public async Task La_cuota_del_equipo_se_paga_por_la_de_su_categoria()
    {
        var f = new Falso();
        var r = await Caso(f).PagarEquipoAsync(10, CancellationToken.None);

        Assert.Equal(EstadoPagoEquipos.Listo, r.Estado);
        Assert.Equal(["equipo 10 60"], f.Pedidos);
        Assert.Equal("Cuota del equipo LOS DE PRUEBA", r.Valor!.Concepto);
        var valores = Parametros(r.Valor.Pago);
        Assert.Equal("6000", FirmaRedsys.Valor(valores!, "DS_MERCHANT_AMOUNT"));
        Assert.Equal("4101", FirmaRedsys.Valor(valores!, "DS_MERCHANT_ORDER"));
        Assert.Equal("E10", FirmaRedsys.Valor(valores!, "DS_MERCHANT_MERCHANTDATA"));
    }

    [Fact]
    public async Task Pagar_un_intento_anterior_al_ultimo_tambien_consta_como_pagado()
    {
        // El 4050 ya no está en ninguna fila: lo pisó otro intento de pago del mismo equipo.
        var f = new Falso();
        var r = await Caso(f).ConfirmarPagoAsync(Respuesta("4050", "6000", datos: "E10"), CancellationToken.None);

        Assert.True(r.Valor!.Pagado);
        Assert.Equal([("equipo", 10, "0000")], f.Anotados);
        Assert.Equal((false, 4050), (f.Recuperado!.Value.DeAcceso, f.Recuperado.Value.Pedido));
    }

    [Theory]
    [InlineData("0190", "E10")]      // denegado: no puede pisar el pedido vivo
    [InlineData("0000", "")]
    [InlineData("0000", "E10-x")]
    [InlineData("0000", "E999")]
    public async Task Un_intento_anterior_denegado_o_sin_datos_no_toca_nada(string respuesta, string datos)
    {
        var f = new Falso();
        var r = await Caso(f).ConfirmarPagoAsync(Respuesta("4050", "6000", respuesta, datos: datos), CancellationToken.None);

        Assert.Equal(EstadoPagoInscripcion.NoExiste, r.Estado);
        Assert.Null(f.Recuperado);
        Assert.Empty(f.Anotados);
    }

    [Fact]
    public async Task Lo_ya_pagado_no_se_vuelve_a_cobrar()
    {
        var f = new Falso
        {
            Preinscripcion = new(7, 30153, "T", "CLUB UNO", 120m, "0000", "P", 0),
            Equipo = new(10, 30153, "T", "E", "M", 60m, null, "justificante.pdf", 0),
        };

        Assert.Equal(EstadoPagoEquipos.YaPagado, (await Caso(f).PagarPreinscripcionAsync(7, CancellationToken.None)).Estado);
        Assert.Equal(EstadoPagoEquipos.YaPagado, (await Caso(f).PagarEquipoAsync(10, CancellationToken.None)).Estado);
        Assert.Empty(f.Pedidos);
    }

    [Fact]
    public async Task Sin_cuota_de_otra_federacion_o_sin_pasarela_no_se_puede_pagar()
    {
        var sinCuota = new Falso { Equipo = new(10, 30153, "T", "E", "M", null, null, null, 0) };
        var otra = new Falso { Preinscripcion = new(7, 30153, "T", "C", 120m, null, "P", 3) };

        Assert.Equal(EstadoPagoEquipos.NoDisponible, (await Caso(sinCuota).PagarEquipoAsync(10, CancellationToken.None)).Estado);
        Assert.Equal(EstadoPagoEquipos.NoDisponible, (await Caso(otra).PagarPreinscripcionAsync(7, CancellationToken.None)).Estado);
        Assert.Equal(EstadoPagoEquipos.NoDisponible, (await Caso(new Falso(), configurado: false).PagarEquipoAsync(10, CancellationToken.None)).Estado);
        Assert.Equal(EstadoPagoEquipos.NoExiste, (await Caso(new Falso()).PagarEquipoAsync(11, CancellationToken.None)).Estado);
        Assert.Empty(sinCuota.Pedidos);
    }

    [Fact]
    public async Task Redsys_autorizado_por_el_importe_lo_da_por_pagado()
    {
        var f = new Falso();
        var r = await Caso(f).ConfirmarPagoAsync(Respuesta("4101", "6000"), CancellationToken.None);

        Assert.Equal(EstadoPagoInscripcion.Valida, r.Estado);
        Assert.True(r.Valor!.Pagado);
        Assert.Null(r.Valor.Motivo);
        Assert.Equal(("equipo", 10, "Cuota del equipo LOS DE PRUEBA"), (r.Valor.Tipo, r.Valor.Id, r.Valor.Concepto));
        Assert.Equal([("equipo", 10, "0000")], f.Anotados);
    }

    [Theory]
    [InlineData("0190", "12000", "0190", "El banco de la tarjeta lo ha denegado. Prueba con otra tarjeta o pregunta a tu banco. (Código 0190.)")]
    [InlineData("0000", "100", "IMPORTE", "El banco lo ha autorizado por otro importe")]
    [InlineData("129", "12000", "129", "El código de seguridad (CVV) no es correcto. (Código 0129.)")]
    [InlineData("9915", "12000", "9915", "Has cancelado el pago en la pasarela. (Código 9915.)")]
    [InlineData("0777", "12000", "0777", "El banco lo ha rechazado. (Código 0777.)")]
    public async Task Denegado_o_por_otro_importe_no_cuenta_como_pagado_y_dice_por_que(string respuesta, string importe, string anotado, string motivo)
    {
        var f = new Falso();
        var r = await Caso(f).ConfirmarPagoAsync(Respuesta("4100", importe, respuesta), CancellationToken.None);

        Assert.False(r.Valor!.Pagado);
        Assert.StartsWith(motivo, r.Valor.Motivo, StringComparison.Ordinal);
        Assert.Equal([("preinscripcion", 7, anotado)], f.Anotados);
    }

    [Fact]
    public async Task Sin_la_firma_del_comercio_no_se_toca_nada()
    {
        var f = new Falso();
        var r = await Caso(f).ConfirmarPagoAsync(Respuesta("4101", "6000", clave: "b3RyYWNsYXZlb3RyYWNsYXZlMTIzNDU2"), CancellationToken.None);

        Assert.Equal(EstadoPagoInscripcion.FirmaIncorrecta, r.Estado);
        Assert.Empty(f.Anotados);
        Assert.Equal(EstadoPagoInscripcion.NoExiste, (await Caso(f).ConfirmarPagoAsync(Respuesta("9999", "6000"), CancellationToken.None)).Estado);
    }

    [Fact]
    public async Task La_inscripcion_antigua_de_una_empresa_no_se_paga()
    {
        var f = new Falso { Preinscripcion = new(7, 40001, "CTO. EMPRESAS", "ACME", 350m, null, "P", 0, "S") };
        Assert.Equal(EstadoPagoEquipos.NoExiste, (await Caso(f).PagarPreinscripcionAsync(7, CancellationToken.None)).Estado);
    }

    [Fact]
    public async Task La_Copa_da_las_federaciones_y_los_equipos_de_la_elegida()
    {
        var sinElegir = await Caso(new Falso()).CopaAsync(28854, null, CancellationToken.None);
        Assert.Equal(["FEDERACIÓN MADRILEÑA DE PÁDEL", "CAT"], sinElegir!.Federaciones.Select(f => f.Nombre));
        Assert.Empty(sinElegir.Equipos);

        // Sin la clave de la federación no se ven sus equipos ni si están pagados (norma del 22/12/2026).
        var sinClave = await Caso(new Falso()).CopaAsync(28854, 1, CancellationToken.None);
        Assert.Equal(1, sinClave!.Federacion!.Id);
        Assert.Empty(sinClave.Equipos);

        var madrid = await Caso(new Falso()).CopaConEquiposAsync(28854, 1, CancellationToken.None);
        Assert.Equal(1, madrid!.Federacion!.Id);
        Assert.Equal(("MADRID 1", "Masculino", "Primera categoría", 160m, false, true),
            (madrid.Equipos[0].Nombre, madrid.Equipos[0].Genero, madrid.Equipos[0].Categoria, madrid.Equipos[0].Cuota, madrid.Equipos[0].Pagado, madrid.Equipos[0].SePuedePagar));
        Assert.True(madrid.Equipos[2].Pagado);
        Assert.False(madrid.Equipos[2].SePuedePagar);

        Assert.Null(await Caso(new Falso()).CopaAsync(30153, 1, CancellationToken.None));   // sin equipos de federaciones
        Assert.Null(await Caso(new Falso()).CopaAsync(1, 1, CancellationToken.None));       // no existe
    }

    [Fact]
    public async Task La_Copa_cobra_juntos_los_equipos_marcados_con_un_pedido()
    {
        var f = new Falso();
        var r = await Caso(f).PagarCopaAsync(28854, new PagarCopaDto(1, [801, 802, 801]), CancellationToken.None);

        Assert.Equal(EstadoPagoEquipos.Listo, r.Estado);
        Assert.Equal([(801, 160m), (802, 160m)], f.PedidoCopa);
        Assert.Equal(("copa", 320m, "2 equipos de FEDERACIÓN MADRILEÑA DE PÁDEL en la Copa"), (r.Valor!.Tipo, r.Valor.Importe, r.Valor.Concepto));
        var valores = Parametros(r.Valor.Pago);
        Assert.Equal("32000", FirmaRedsys.Valor(valores, "DS_MERCHANT_AMOUNT"));
        Assert.Equal("4200", FirmaRedsys.Valor(valores, "DS_MERCHANT_ORDER"));
    }

    [Theory]
    [InlineData(1, new int[0], EstadoPagoEquipos.DatosIncorrectos)]
    [InlineData(9, new[] { 801 }, EstadoPagoEquipos.DatosIncorrectos)]
    [InlineData(1, new[] { 999 }, EstadoPagoEquipos.DatosIncorrectos)]
    [InlineData(1, new[] { 801, 803 }, EstadoPagoEquipos.YaPagado)]
    public async Task La_Copa_no_cobra_lo_que_no_vale(int federacion, int[] equipos, EstadoPagoEquipos esperado)
    {
        var f = new Falso();
        Assert.Equal(esperado, (await Caso(f).PagarCopaAsync(28854, new PagarCopaDto(federacion, equipos), CancellationToken.None)).Estado);
        Assert.Empty(f.PedidoCopa);
    }

    [Fact]
    public async Task Redsys_confirma_juntos_los_equipos_de_la_Copa()
    {
        var f = new Falso();
        var r = await Caso(f).ConfirmarPagoAsync(Respuesta("4200", "32000"), CancellationToken.None);

        Assert.True(r.Valor!.Pagado);
        Assert.Equal(("copa", "2 equipos de la Copa", 320m, 1), (r.Valor.Tipo, r.Valor.Concepto, r.Valor.Importe, r.Valor.IdFederacion));
        Assert.Equal([("equipo", 801, "0000")], f.Anotados);
    }

    [Fact]
    public async Task Con_justificante_de_transferencia_la_preinscripcion_no_se_paga_con_tarjeta()
    {
        var f = new Falso { Preinscripcion = new(7, 30153, "T", "CLUB UNO", 120m, null, "T", 0) };

        Assert.Equal(EstadoPagoEquipos.NoDisponible, (await Caso(f).PagarPreinscripcionAsync(7, CancellationToken.None)).Estado);
        Assert.Empty(f.Pedidos);
        Assert.Equal(new PreinscripcionPagoDto(7, 120m, true, false), (await Caso(f).ClubAsync(7, [], CancellationToken.None)).Preinscripcion);
    }

    [Fact]
    public async Task La_zona_del_club_sabe_que_falta_por_pagar()
    {
        var (pre, equipos) = await Caso(new Falso()).ClubAsync(7, [10], CancellationToken.None);

        Assert.Equal(new PreinscripcionPagoDto(7, 120m, false, true), pre);
        Assert.True(Caso(new Falso()).SePuedePagar(equipos[10]));
    }

    [Fact]
    public async Task En_un_torneo_cancelado_no_se_empieza_ningun_pago_pero_consta_lo_ya_cobrado()
    {
        var f = new Falso { NombreCopa = "COPA DE ESPAÑA (cancelada)" };
        f.Preinscripcion = f.Preinscripcion! with { Torneo = "CTO. EQUIPOS (cancelado)" };
        f.Equipo = f.Equipo! with { Torneo = "CTO. EQUIPOS (cancelado)" };
        var caso = Caso(f, cuenta: "ES00");

        foreach (var r in new[]
        {
            await caso.PagarPreinscripcionAsync(7, CancellationToken.None),
            await caso.PagarEquipoAsync(10, CancellationToken.None),
            await caso.PagarCopaAsync(28854, new PagarCopaDto(1, [801]), CancellationToken.None),
        })
        {
            Assert.Equal(EstadoPagoEquipos.NoDisponible, r.Estado);
            Assert.Contains("se ha cancelado", r.Mensaje!, StringComparison.Ordinal);
        }

        Assert.Empty(f.Pedidos);
        Assert.Empty(f.PedidoCopa);
        var copa = await caso.CopaConEquiposAsync(28854, 1, CancellationToken.None);
        Assert.Equal((false, false, null, false), (copa!.Disponible, copa.ConTarjeta, copa.Cuenta, copa.Equipos[0].SePuedePagar));
        Assert.False((await caso.ClubAsync(7, [10], CancellationToken.None)).Preinscripcion!.SePuedePagar);

        // Si el banco ya lo había cobrado, consta como pagado.
        Assert.True((await caso.ConfirmarPagoAsync(Respuesta("4100", "12000"), CancellationToken.None)).Valor!.Pagado);
    }
}
