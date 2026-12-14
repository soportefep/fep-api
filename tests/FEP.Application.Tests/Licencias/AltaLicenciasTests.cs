using System.Text;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Application.Licencias;
using FEP.Contracts.Competicion;
using FEP.Contracts.Licencias;

namespace FEP.Application.Tests.Licencias;

/// <summary>Renovación de la licencia de jugador y licencia de silla, con su pago por Redsys.</summary>
public sealed class AltaLicenciasTests
{
    private const string Clave = "sq7HjrUOBfKmC576ILgskD5srU870gJ7";
    private static readonly DateTimeOffset Ahora = new(2026, 12, 14, 12, 0, 0, TimeSpan.FromHours(1));
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7\n%prueba\n");

    private sealed class RelojFijo(DateTimeOffset madrid) : IReloj
    {
        public DateTimeOffset AhoraUtc => madrid.ToUniversalTime();
        public DateTimeOffset AhoraMadrid => madrid;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(madrid.DateTime);
    }

    private sealed class Falso : IAltaLicenciasRepository, IDocumentosPreinscripcion, IEnvioCorreo
    {
        public LicenciaJugadorFila? Jugador { get; set; } = new(
            500, 12345, "ANA", "PÉREZ", "RUIZ", "ana@x.es", new DateTime(1990, 5, 5), "S", "2025", 7, "FEDERACIÓN X", "N", "S", "PA");

        public List<FichaSillaFila> Fichas { get; } = [];
        public LicenciaSillaAnioFila? SillaDelAnio { get; set; }
        public PedidoLicenciaFila? Pedido { get; set; }
        public List<RenovacionJugador> Renovaciones { get; } = [];
        public List<NuevaLicenciaSilla> Sillas { get; } = [];
        public List<string> Documentos { get; } = [];
        public List<string> Marcados { get; } = [];
        public List<CorreoSaliente> Correos { get; } = [];

        public Task<LicenciaJugadorFila?> LicenciaJugadorAsync(int licencia, string anio, CancellationToken ct) =>
            Task.FromResult(licencia == 12345 ? Jugador : null);

        public Task<bool> ClaveCorrectaAsync(int licencia, string clave, CancellationToken ct) => Task.FromResult(clave == "buena");

        public Task<TarifaEncontrada?> TarifaAsync(int federacion, string tipo, int anioNacimiento, string? anio, CancellationToken ct) =>
            Task.FromResult<TarifaEncontrada?>(tipo == "J" && federacion == 7 ? new("SENIOR", 60m) : tipo == "S" && anio == "2026" ? new("SILLA", 30m) : null);

        public Task<IReadOnlyList<TarifaLicenciaFila>> TarifasSillaAsync(string anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<TarifaLicenciaFila>>([new("SILLA", "S", 1900, 2100, 30m)]);

        public async Task<int> RenovarJugadorAsync(RenovacionJugador r, Func<Task<string>>? guardarJustificante, CancellationToken ct)
        {
            if (guardarJustificante is not null)
            {
                await guardarJustificante().ConfigureAwait(false);
            }

            Renovaciones.Add(r);
            return r.FormaPago == "P" ? 5001 : 0;
        }

        public Task<IReadOnlyList<FichaSillaFila>> FichasSillaAsync(string dni, string nombre, string apellido1, string apellido2, DateOnly fechaNacimiento, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<FichaSillaFila>>(Fichas);

        public Task<LicenciaSillaAnioFila?> LicenciaSillaAsync(int idFicha, string anio, CancellationToken ct) => Task.FromResult(SillaDelAnio);

        public Task<(int Licencia, int Pedido)> GuardarSillaAsync(NuevaLicenciaSilla s, CancellationToken ct)
        {
            Sillas.Add(s);
            return Task.FromResult((s.Licencia ?? 1200, 5002));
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

        public bool Configurado => true;

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Add(correo);
            return Task.FromResult(true);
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

    private static AltaLicencias Caso(Falso f, bool configurado = true) =>
        new(f, f, f, Pago(configurado), new OpcionesAltaLicencias { EmailAvisos = "avisos@ejemplo.test" }, new RelojFijo(Ahora));

    private static LicenciaSillaDto Silla(string dni = "12345678Z") => new(
        dni, "Luis", "Gómez", "Sanz", "M", new DateOnly(1980, 2, 2), 71, 13, 28, "C/ Mayor 1", "Madrid", "28001", "600 111 222",
        "luis@x.es", 2, false, true);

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
        Assert.Equal(("renovable", 60m, "SENIOR", 2026, 2025), (r.Valor!.Estado, r.Valor.Precio, r.Valor.Categoria, r.Valor.Anio, r.Valor.UltimoAnio));
        Assert.Equal("ANA PÉREZ RUIZ", r.Valor.Nombre);
    }

    [Theory]
    [InlineData("2026", "S", "N", "renovada")]
    [InlineData("2026", "N", "N", "renovable")]
    [InlineData("2025", "S", "S", "federacion")]
    public async Task Situacion_de_la_licencia(string anio, string tramitado, string gestInd, string esperado)
    {
        var f = new Falso();
        f.Jugador = f.Jugador! with { Anio = anio, Tramitado = tramitado, GestInd = gestInd, Estado = "PE" };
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
        Assert.Equal(("2026", 60m, 7), (f.Renovaciones[0].Anio, f.Renovaciones[0].Precio, f.Renovaciones[0].Federacion));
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
        Assert.Equal(["licencia-12345-2026-justificante.pdf"], f.Documentos);
    }

    [Fact]
    public async Task No_se_renueva_dos_veces_ni_la_de_una_federacion_que_las_gestiona()
    {
        var f = new Falso();
        f.Jugador = f.Jugador! with { Anio = "2026", Estado = "PA", Tramitado = "N" };
        Assert.Equal(EstadoAltaLicencia.NoRenovable, (await Caso(f).RenovarAsync(new RenovarLicenciaDto(12345, "buena", "P"), null, CancellationToken.None)).Estado);
        f.Jugador = f.Jugador with { Anio = "2025", GestInd = "S" };
        Assert.Equal(EstadoAltaLicencia.NoRenovable, (await Caso(f).RenovarAsync(new RenovarLicenciaDto(12345, "buena", "P"), null, CancellationToken.None)).Estado);
        Assert.Empty(f.Renovaciones);
    }

    [Fact]
    public async Task Silla_nueva_da_numero_nuevo_y_avisa()
    {
        var f = new Falso();
        var r = await Caso(f).PedirSillaAsync(Silla(), CancellationToken.None);

        Assert.Equal(EstadoAltaLicencia.Hecha, r.Estado);
        Assert.Equal(("silla", 1200, 30m, true), (r.Valor!.Tipo, r.Valor.Licencia, r.Valor.Importe, r.Valor.Nueva));
        var s = Assert.Single(f.Sillas);
        Assert.Equal((null, null, "LUIS", "GÓMEZ", true, true), (s.IdFicha, s.Licencia, s.Nombre, s.Apellido1, s.Espanol, s.Comunitario));
        Assert.Contains("SR1200", Assert.Single(f.Correos).Asunto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Silla_con_ficha_renueva_su_numero_y_con_otros_datos_no()
    {
        var f = new Falso();
        f.Fichas.Add(new FichaSillaFila(77, "12345678-z", "LUIS", "GOMEZ", "SANZ", new DateTime(1980, 2, 2), 1100));
        var r = await Caso(f).PedirSillaAsync(Silla(), CancellationToken.None);
        Assert.Equal((1100, false), (r.Valor!.Licencia, r.Valor.Nueva));
        Assert.Equal(77, f.Sillas[0].IdFicha);

        var otra = new Falso();
        otra.Fichas.Add(new FichaSillaFila(78, "12345678Z", "PEDRO", "GOMEZ", "SANZ", new DateTime(1980, 2, 2), null));
        Assert.Equal(EstadoAltaLicencia.DatosIncorrectos, (await Caso(otra).PedirSillaAsync(Silla(), CancellationToken.None)).Estado);

        var yaPagada = new Falso { SillaDelAnio = new("PA", "N") };
        yaPagada.Fichas.Add(new FichaSillaFila(77, "12345678Z", "LUIS", "GOMEZ", "SANZ", new DateTime(1980, 2, 2), 1100));
        Assert.Equal(EstadoAltaLicencia.NoRenovable, (await Caso(yaPagada).PedirSillaAsync(Silla(), CancellationToken.None)).Estado);
        Assert.Empty(otra.Sillas);
        Assert.Empty(yaPagada.Sillas);
    }

    [Fact]
    public async Task Silla_sin_pasarela_no_se_pide()
    {
        var f = new Falso();
        Assert.Equal(EstadoAltaLicencia.NoDisponible, (await Caso(f, configurado: false).PedirSillaAsync(Silla(), CancellationToken.None)).Estado);
        Assert.False((await Caso(f, configurado: false).FormularioSillaAsync(CancellationToken.None)).Disponible);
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
}
