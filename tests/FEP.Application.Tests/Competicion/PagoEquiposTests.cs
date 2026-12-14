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
    private const string Clave = "MDEyMzQ1Njc4OWFiY2RlZmdoaWprbG1u";

    private static OpcionesPagoInscripcion Pago(bool configurado = true) => new()
    {
        UrlRedsys = "https://sis-t.redsys.es:25443/sis/realizarPago",
        CodigoComercio = configurado ? "999008881" : null,
        Terminal = "002",
        Clave = configurado ? Clave : null,
        UrlNotificacion = "https://api.ejemplo.test/api/v1/competicion/inscripciones/parejas/pago/notificacion",
        UrlWeb = "https://web.ejemplo.test/",
    };

    private static readonly OpcionesPagoEquipos Opciones = new()
    {
        UrlNotificacion = "https://api.ejemplo.test/api/v1/competicion/equipos/pagos/notificacion",
    };

    private sealed class Falso : IPagosEquiposRepository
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

        public Task<PedidoEquiposFila?> PorPedidoAsync(int pedido, CancellationToken ct) => Task.FromResult(pedido switch
        {
            4100 when Preinscripcion is { } p => new PedidoEquiposFila(PagoEquipos.Preinscripcion, p.IdAcceso, p.IdTorneo, p.Torneo, p.Club, p.Precio, p.CodigoPasarela == "0000"),
            4101 when Equipo is { } e => new PedidoEquiposFila(PagoEquipos.Equipo, e.IdEquipo, e.IdTorneo, e.Torneo, e.NombreEquipo, e.Cuota, e.ResultadoTpv == "0000"),
            _ => (PedidoEquiposFila?)null,
        });

        public Task<bool> MarcarPagadoAsync(string tipo, int id, CancellationToken ct)
        {
            Anotados.Add((tipo, id, "0000"));
            return Task.FromResult(true);
        }

        public Task AnotarRechazoAsync(string tipo, int id, string respuesta, CancellationToken ct)
        {
            Anotados.Add((tipo, id, respuesta));
            return Task.CompletedTask;
        }
    }

    private static PagoEquipos Caso(Falso f, bool configurado = true) => new(f, Pago(configurado), Opciones);

    private static ConfirmarPagoInscripcionDto Respuesta(string pedido, string importe, string respuesta = "0000", string clave = Clave)
    {
        var parametros = FirmaRedsys.Parametros(new Dictionary<string, string>
        {
            ["Ds_Order"] = pedido, ["Ds_Response"] = respuesta, ["Ds_Amount"] = importe, ["Ds_MerchantCode"] = "999008881",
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
        Assert.Equal(("equipo", 10, "Cuota del equipo LOS DE PRUEBA"), (r.Valor.Tipo, r.Valor.Id, r.Valor.Concepto));
        Assert.Equal([("equipo", 10, "0000")], f.Anotados);
    }

    [Theory]
    [InlineData("0190", "12000", "0190")]
    [InlineData("0000", "100", "IMPORTE")]
    public async Task Denegado_o_por_otro_importe_no_cuenta_como_pagado(string respuesta, string importe, string anotado)
    {
        var f = new Falso();
        var r = await Caso(f).ConfirmarPagoAsync(Respuesta("4100", importe, respuesta), CancellationToken.None);

        Assert.False(r.Valor!.Pagado);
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
    public async Task La_zona_del_club_sabe_que_falta_por_pagar()
    {
        var (pre, equipos) = await Caso(new Falso()).ClubAsync(7, [10], CancellationToken.None);

        Assert.Equal(new PreinscripcionPagoDto(7, 120m, false, true), pre);
        Assert.True(Caso(new Falso()).SePuedePagar(equipos[10]));
    }
}
