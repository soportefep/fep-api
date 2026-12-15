using System.Text;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Application.Licencias;
using FEP.Contracts.Competicion;
using FEP.Contracts.Licencias;

namespace FEP.Application.Tests.Licencias;

/// <summary>Renovación de la licencia de jugador, con su pago por Redsys.</summary>
public sealed class AltaLicenciasTests
{
    private const string Clave = "sq7HjrUOBfKmC576ILgskD5srU870gJ7";
    private static readonly DateTimeOffset Ahora = new(2027, 1, 14, 12, 0, 0, TimeSpan.FromHours(1));
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7\n%prueba\n");

    private sealed class RelojFijo(DateTimeOffset madrid) : IReloj
    {
        public DateTimeOffset AhoraUtc => madrid.ToUniversalTime();
        public DateTimeOffset AhoraMadrid => madrid;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(madrid.DateTime);
    }

    private sealed class Falso : IAltaLicenciasRepository, IDocumentosPreinscripcion
    {
        public LicenciaJugadorFila? Jugador { get; set; } = new(
            500, 12345, "ANA", "PÉREZ", "RUIZ", "ana@x.es", new DateTime(1990, 5, 5), "S", "2026", 19, "FEDERACION DE LA RIOJA", "S", "S", "PA");

        public PedidoLicenciaFila? Pedido { get; set; }
        public List<RenovacionJugador> Renovaciones { get; } = [];
        public List<string> Documentos { get; } = [];
        public List<string> Marcados { get; } = [];

        public Task<LicenciaJugadorFila?> LicenciaJugadorAsync(int licencia, string anio, CancellationToken ct) =>
            Task.FromResult(licencia == 12345 ? Jugador : null);

        public Task<bool> ClaveCorrectaAsync(int licencia, string clave, CancellationToken ct) => Task.FromResult(clave == "buena");

        public Task<TarifaEncontrada?> TarifaAsync(int federacion, string tipo, int anioNacimiento, string? anio, CancellationToken ct) =>
            Task.FromResult<TarifaEncontrada?>(tipo == "J" && federacion == 19 ? new("SENIOR", 60m) : null);

        public async Task<int> RenovarJugadorAsync(RenovacionJugador r, Func<Task<string>>? guardarJustificante, CancellationToken ct)
        {
            if (guardarJustificante is not null)
            {
                await guardarJustificante().ConfigureAwait(false);
            }

            Renovaciones.Add(r);
            return r.FormaPago == "P" ? 5001 : 0;
        }

        public Task<PedidoLicenciaFila?> PorPedidoAsync(int pedido, CancellationToken ct) => Task.FromResult(pedido == 5001 ? Pedido : null);

        public Task MarcarPagadoAsync(PedidoLicenciaFila p, int pedido, CancellationToken ct)
        {
            Marcados.Add($"pagado {pedido}");
            return Task.CompletedTask;
        }

        public Task AnotarRechazoAsync(PedidoLicenciaFila p, int pedido, string codigo, CancellationToken ct)
        {
            Marcados.Add($"{codigo} {pedido}");
            return Task.CompletedTask;
        }

        public Task GuardarAsync(string nombre, byte[] contenido, CancellationToken ct)
        {
            Documentos.Add(nombre);
            return Task.CompletedTask;
        }
    }

    private static OpcionesPagoInscripcion Pago(bool configurado = true) => new()
    {
        UrlRedsys = "https://sis-t.redsys.es:25443/sis/realizarPago",
        CodigoComercio = "999008881",
        Terminal = "1",
        Clave = configurado ? Clave : null,
        UrlNotificacion = "https://api.ejemplo.test/x",
        UrlWeb = "https://web.ejemplo.test/",
    };

    private static AltaLicencias Caso(Falso f, bool configurado = true, DateTimeOffset? hoy = null) =>
        new(f, f, Pago(configurado), new OpcionesAltaLicencias(), new RelojFijo(hoy ?? Ahora));

    private static ConfirmarPagoInscripcionDto Respuesta(string pedido, string importe, string respuesta = "0000")
    {
        var parametros = FirmaRedsys.Parametros(new Dictionary<string, string>
        {
            ["Ds_Order"] = pedido, ["Ds_Amount"] = importe, ["Ds_Response"] = respuesta, ["Ds_MerchantCode"] = "999008881",
        });
        return new(FirmaRedsys.Version, parametros, FirmaRedsys.Firmar(Clave, pedido, parametros));
    }

    [Fact]
    public async Task Sin_la_clave_no_se_dice_nada_de_la_licencia()
    {
        var r = await Caso(new Falso()).ConsultarAsync(new AccesoLicenciaDto(99999, "mala"), CancellationToken.None);
        Assert.Equal(EstadoAltaLicencia.ClaveIncorrecta, r.Estado);
        Assert.Null(r.Valor);
    }

    [Fact]
    public async Task La_licencia_del_año_pasado_se_puede_renovar_con_su_tarifa()
    {
        var r = await Caso(new Falso()).ConsultarAsync(new AccesoLicenciaDto(12345, "buena"), CancellationToken.None);
        Assert.Equal(("renovable", 60m, "SENIOR", 2027, 2026), (r.Valor!.Estado, r.Valor.Precio, r.Valor.Categoria, r.Valor.Anio, r.Valor.UltimoAnio));
        Assert.Equal("ANA PÉREZ RUIZ", r.Valor.Nombre);
    }

    [Theory]
    [InlineData("2027", "S", 19, "renovada")]
    [InlineData("2027", "N", 19, "renovable")]
    [InlineData("2026", "S", 7, "federacion")]
    public async Task Situacion_de_la_licencia(string anio, string tramitado, int federacion, string esperado)
    {
        var f = new Falso();
        f.Jugador = f.Jugador! with { Anio = anio, Tramitado = tramitado, Federacion = federacion, Estado = "PE" };
        Assert.Equal(esperado, (await Caso(f).ConsultarAsync(new AccesoLicenciaDto(12345, "buena"), CancellationToken.None)).Valor!.Estado);
    }

    [Fact]
    public async Task Renovar_con_tarjeta_da_el_formulario_de_Redsys_por_el_precio()
    {
        var f = new Falso();
        var r = await Caso(f).RenovarAsync(new RenovarLicenciaDto(12345, "buena", "P"), null, CancellationToken.None);

        Assert.Equal(EstadoAltaLicencia.Hecha, r.Estado);
        Assert.Equal(("jugador", 60m, "P"), (r.Valor!.Tipo, r.Valor.Importe, r.Valor.FormaPago));
        var valores = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(Convert.FromBase64String(r.Valor.Pago!.Parametros))!;
        Assert.Equal(("6000", "5001"), (FirmaRedsys.Valor(valores, "DS_MERCHANT_AMOUNT"), FirmaRedsys.Valor(valores, "DS_MERCHANT_ORDER")));
        Assert.Equal("https://web.ejemplo.test/licencia-pago", FirmaRedsys.Valor(valores, "DS_MERCHANT_URLOK"));
        Assert.Equal(("2027", 60m, 19), (f.Renovaciones[0].Anio, f.Renovaciones[0].Precio, f.Renovaciones[0].Federacion));
    }

    [Fact]
    public async Task Renovar_por_transferencia_pide_el_justificante_y_lo_guarda()
    {
        var f = new Falso();
        Assert.Equal(EstadoAltaLicencia.DatosIncorrectos, (await Caso(f).RenovarAsync(new RenovarLicenciaDto(12345, "buena", "T"), null, CancellationToken.None)).Estado);
        Assert.Empty(f.Renovaciones);

        var r = await Caso(f).RenovarAsync(new RenovarLicenciaDto(12345, "buena", "T"), Pdf, CancellationToken.None);
        Assert.Equal(EstadoAltaLicencia.Hecha, r.Estado);
        Assert.Null(r.Valor!.Pago);
        Assert.Equal(["licencia-12345-2027-justificante.pdf"], f.Documentos);
    }

    [Fact]
    public async Task No_se_renueva_dos_veces_ni_la_de_una_federacion_que_las_gestiona()
    {
        var f = new Falso();
        f.Jugador = f.Jugador! with { Anio = "2027", Estado = "PA", Tramitado = "N" };
        Assert.Equal(EstadoAltaLicencia.NoRenovable, (await Caso(f).RenovarAsync(new RenovarLicenciaDto(12345, "buena", "P"), null, CancellationToken.None)).Estado);
        f.Jugador = f.Jugador with { Anio = "2026", Federacion = 7, GestInd = "N" };
        Assert.Equal(EstadoAltaLicencia.NoRenovable, (await Caso(f).RenovarAsync(new RenovarLicenciaDto(12345, "buena", "P"), null, CancellationToken.None)).Estado);
        Assert.Empty(f.Renovaciones);
    }

    [Fact]
    public async Task Antes_de_enero_la_FEP_no_tramita_ninguna_ni_las_de_La_Rioja()
    {
        var diciembre = new DateTimeOffset(2026, 12, 31, 23, 0, 0, TimeSpan.FromHours(1));
        var f = new Falso();
        f.Jugador = f.Jugador! with { Anio = "2025" };
        var consulta = await Caso(f, hoy: diciembre).ConsultarAsync(new AccesoLicenciaDto(12345, "buena"), CancellationToken.None);
        Assert.Equal("federacion", consulta.Valor!.Estado);
        Assert.Contains("1 de enero de 2027", consulta.Valor.Mensaje, StringComparison.Ordinal);
        Assert.Equal(EstadoAltaLicencia.NoRenovable, (await Caso(f, hoy: diciembre).RenovarAsync(new RenovarLicenciaDto(12345, "buena", "P"), null, CancellationToken.None)).Estado);
        Assert.Empty(f.Renovaciones);
    }

    [Fact]
    public async Task El_pago_se_da_por_bueno_solo_con_la_firma_del_comercio_y_el_importe()
    {
        var f = new Falso { Pedido = new(500, 12345, "J", "2026", 60m, null, "PE", "ANA PÉREZ", "ana@x.es", "S") };

        var falsa = Respuesta("5001", "6000") with { Firma = "AAAA" };
        Assert.Equal(EstadoPagoInscripcion.FirmaIncorrecta, (await Caso(f).ConfirmarPagoAsync(falsa, CancellationToken.None)).Estado);
        Assert.Equal(EstadoPagoInscripcion.NoExiste, (await Caso(f).ConfirmarPagoAsync(Respuesta("5009", "6000"), CancellationToken.None)).Estado);

        var otroImporte = await Caso(f).ConfirmarPagoAsync(Respuesta("5001", "100"), CancellationToken.None);
        Assert.False(otroImporte.Valor!.Pagado);

        var bien = await Caso(f).ConfirmarPagoAsync(Respuesta("5001", "6000"), CancellationToken.None);
        Assert.True(bien.Valor!.Pagado);
        Assert.Equal(("jugador", 12345, 2026), (bien.Valor.Tipo, bien.Valor.Licencia, bien.Valor.Anio));
        Assert.Equal(["IMPORTE 5001", "pagado 5001"], f.Marcados);
    }

    [Fact]
    public async Task Un_pago_de_silla_ya_iniciado_se_sigue_confirmando()
    {
        var f = new Falso { Pedido = new(77, 1100, "S", "2026", 15m, null, "PE", "LUIS GÓMEZ", "luis@x.es", "S") };
        var r = await Caso(f).ConfirmarPagoAsync(Respuesta("5001", "1500"), CancellationToken.None);
        Assert.Equal(("silla", 1100, true), (r.Valor!.Tipo, r.Valor.Licencia, r.Valor.Pagado));
        Assert.Equal(["pagado 5001"], f.Marcados);
    }
}
