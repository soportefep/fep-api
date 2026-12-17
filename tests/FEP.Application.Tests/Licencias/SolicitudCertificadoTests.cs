using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Application.Licencias;
using FEP.Contracts.Competicion;
using FEP.Contracts.Licencias;

namespace FEP.Application.Tests.Licencias;

/// <summary>Solicitud de certificados con pago por Redsys (antes Certificados.asp, Certificado_Intro.asp y Certificado_TPV/Pago/OK.asp).</summary>
public sealed class SolicitudCertificadoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 14, 12, 0, 0, TimeSpan.FromHours(1));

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

    private static readonly OpcionesPagoCertificados Opciones = new()
    {
        UrlNotificacion = "https://api.ejemplo.test/api/v1/licencias/certificados/pago/notificacion",
        EmailAviso = "aviso@ejemplo.test",
    };

    private sealed class RelojFijo : IReloj
    {
        public DateTimeOffset AhoraUtc => Ahora.ToUniversalTime();
        public DateTimeOffset AhoraMadrid => Ahora;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(Ahora.DateTime);
    }

    private sealed class Falso : ICertificadosLicenciaRepository, IEnvioCorreo
    {
        public List<NuevoCertificado> Guardados { get; } = [];
        public List<CorreoSaliente> Correos { get; } = [];
        public List<string> Anotados { get; } = [];
        public bool Pagado { get; set; }
        public string TipoGuardado { get; set; } = "Licencia";

        public Task<SolicitanteCertificadoFila?> PersonaAsync(string tipoLicencia, int licencia, int anio, CancellationToken ct) =>
            Task.FromResult((tipoLicencia, licencia) switch
            {
                ("J", 1001) => new SolicitanteCertificadoFila("ANA PRUEBA UNO", new DateTime(1990, 5, 3), Federado: true),
                ("J", 1002) => new SolicitanteCertificadoFila("BEA PRUEBA DOS", new DateTime(1990, 5, 3), Federado: false),
                ("J", 1005) => new SolicitanteCertificadoFila("EVA PRUEBA", new DateTime(2012, 4, 4), Federado: true),
                ("T", 777) => new SolicitanteCertificadoFila("TECNI CO", new DateTime(1980, 1, 1), Federado: true),
                _ => (SolicitanteCertificadoFila?)null,
            });

        public Task<SolicitanteCertificadoFila?> ClubAsync(string idClub, int anio, CancellationToken ct) =>
            Task.FromResult(idClub == "0280001" ? new SolicitanteCertificadoFila("CLUB DE PRUEBA", null, true) : null);

        public Task<CertificadoGuardado> GuardarAsync(NuevoCertificado c, CancellationToken ct)
        {
            Guardados.Add(c);
            return Task.FromResult(new CertificadoGuardado(55, 42));
        }

        public Task<CertificadoPagoFila?> PorPedidoAsync(int pedido, CancellationToken ct) => Task.FromResult(pedido == 42
            ? new CertificadoPagoFila(55, TipoGuardado, "2026, 2025", "", "Para la beca", "Federado", 1001, "ANA PRUEBA UNO", "", "600111222", "ana@ejemplo.test", 5m, Pagado)
            : null);

        public Task<bool> MarcarPagadoAsync(int id, DateTime ahora, CancellationToken ct)
        {
            Anotados.Add("0000");
            var primera = !Pagado;
            Pagado = true;
            return Task.FromResult(primera);
        }

        public Task AnotarRechazoAsync(int id, string respuesta, DateTime ahora, CancellationToken ct)
        {
            Anotados.Add(respuesta);
            return Task.CompletedTask;
        }

        public bool Configurado => true;

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Add(correo);
            return Task.FromResult(true);
        }
    }

    private static SolicitudCertificado Caso(Falso f, bool configurado = true) => new(f, f, Pago(configurado), Opciones, new RelojFijo());

    private static SolicitarCertificadoDto Pedir(string tipo = "Licencia", string quien = "Federado", int? licencia = 1001, string? club = null,
        IReadOnlyList<int>? anios = null, bool todo = false, DateOnly? fechaRanking = null, string? detalles = null,
        string? dniTutor = null, string? tutor = null, string? email = "ana@ejemplo.test", string? movil = "600 111 222") =>
        new(tipo, anios, todo, fechaRanking, detalles, quien, licencia, club, dniTutor, tutor, movil, email);

    private static ConfirmarPagoInscripcionDto Respuesta(string respuesta = "0000", string importe = "500", string pedido = "0042")
    {
        var parametros = FirmaRedsys.Parametros(new Dictionary<string, string>
        {
            ["Ds_Order"] = pedido, ["Ds_Response"] = respuesta, ["Ds_Amount"] = importe, ["Ds_MerchantCode"] = "999008881",
        });
        var firma = FirmaRedsys.Firmar(Clave, pedido, parametros).Replace('+', '-').Replace('/', '_');
        return new(FirmaRedsys.Version, parametros, firma);
    }

    [Fact]
    public void El_formulario_da_los_anios_y_los_precios()
    {
        var f = Caso(new Falso()).Formulario();

        Assert.Equal([2026, 2025, 2024, 2023, 2022], f.Anios);
        Assert.Equal(5m, f.ImporteFederado);
        Assert.Equal(15m, f.ImporteNoFederado);
        Assert.True(f.Disponible);
        Assert.Contains(f.Tipos, t => t.Clave == "Sancion");
        Assert.False(Caso(new Falso(), configurado: false).Formulario().Disponible);
    }

    [Fact]
    public async Task Un_federado_paga_5_y_se_guarda_pendiente_con_su_pedido()
    {
        var f = new Falso();
        var r = await Caso(f).SolicitarAsync(Pedir(), CancellationToken.None);

        Assert.Equal(EstadoSolicitudCertificado.Creada, r.Estado);
        Assert.Equal("ANA PRUEBA UNO", r.Valor!.Solicitante);
        Assert.Equal(5m, r.Valor.Importe);
        var g = Assert.Single(f.Guardados);
        Assert.Equal(("Licencia", "Federado", 1001, "ANA PRUEBA UNO", "600 111 222"), (g.TipoCertificado, g.TipoSolicitante, g.Licencia, g.Solicitante, g.Movil));
        // Redsys: 500 céntimos, pedido 0042, vuelta a certificado-pago y notificación propia de certificados.
        var valores = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(Convert.FromBase64String(r.Valor.Pago.Parametros));
        Assert.Equal(FirmaRedsys.Firmar(Clave, "0042", r.Valor.Pago.Parametros), r.Valor.Pago.Firma);
        Assert.Equal("500", FirmaRedsys.Valor(valores!, "DS_MERCHANT_AMOUNT"));
        Assert.Equal("0042", FirmaRedsys.Valor(valores!, "DS_MERCHANT_ORDER"));
        Assert.Equal("https://web.ejemplo.test/certificado-pago", FirmaRedsys.Valor(valores!, "DS_MERCHANT_URLOK"));
        Assert.Equal(Opciones.UrlNotificacion, FirmaRedsys.Valor(valores!, "DS_MERCHANT_MERCHANTURL"));
    }

    [Fact]
    public async Task Sin_licencia_de_este_anio_paga_15()
    {
        var r = await Caso(new Falso()).SolicitarAsync(Pedir(licencia: 1002), CancellationToken.None);

        Assert.Equal(15m, r.Valor!.Importe);
        Assert.False(r.Valor.Federado);
    }

    [Fact]
    public async Task Resultados_guarda_los_anios_como_el_asp()
    {
        var f = new Falso();
        await Caso(f).SolicitarAsync(Pedir(tipo: "Resultados", anios: [2025, 2026, 2019]), CancellationToken.None);
        await Caso(f).SolicitarAsync(Pedir(tipo: "Resultados", todo: true), CancellationToken.None);
        var sinAnios = await Caso(f).SolicitarAsync(Pedir(tipo: "Resultados"), CancellationToken.None);

        Assert.Equal("2026, 2025", f.Guardados[0].Anios);   // 2019 queda fuera de los cinco últimos
        Assert.Equal("Historial completo", f.Guardados[1].Anios);
        Assert.Equal(EstadoSolicitudCertificado.DatosIncorrectos, sinAnios.Estado);
    }

    [Fact]
    public async Task Ranking_guarda_la_fecha_y_no_admite_una_futura()
    {
        var f = new Falso();
        await Caso(f).SolicitarAsync(Pedir(tipo: "Ranking", fechaRanking: new DateOnly(2026, 6, 30)), CancellationToken.None);
        var futura = await Caso(f).SolicitarAsync(Pedir(tipo: "Ranking", fechaRanking: new DateOnly(2027, 1, 1)), CancellationToken.None);

        Assert.Equal("30/06/2026", f.Guardados[0].FechaRanking);
        Assert.Equal(EstadoSolicitudCertificado.DatosIncorrectos, futura.Estado);
    }

    [Fact]
    public async Task Un_menor_necesita_los_datos_de_su_tutor()
    {
        var f = new Falso();
        var sin = await Caso(f).SolicitarAsync(Pedir(licencia: 1005), CancellationToken.None);
        var con = await Caso(f).SolicitarAsync(Pedir(licencia: 1005, dniTutor: "12.345.678-z", tutor: "Madre Prueba"), CancellationToken.None);

        Assert.Equal(EstadoSolicitudCertificado.DatosIncorrectos, sin.Estado);
        Assert.Contains("menor", sin.Mensaje, StringComparison.Ordinal);
        Assert.Equal(EstadoSolicitudCertificado.Creada, con.Estado);
        Assert.Equal("12345678Z", f.Guardados[0].Dni);
    }

    [Theory]
    [InlineData("Federado", 9999, null, "jugador")]
    [InlineData("Tecnico", 1001, null, "técnico")]
    [InlineData("Club", null, "0000000", "club")]
    public async Task Quien_lo_pide_tiene_que_existir(string quien, int? licencia, string? club, string mensaje)
    {
        var r = await Caso(new Falso()).SolicitarAsync(Pedir(quien: quien, licencia: licencia, club: club), CancellationToken.None);

        Assert.Equal(EstadoSolicitudCertificado.DatosIncorrectos, r.Estado);
        Assert.Contains(mensaje, r.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Un_club_lo_pide_por_su_codigo()
    {
        var f = new Falso();
        var r = await Caso(f).SolicitarAsync(Pedir(quien: "Club", licencia: null, club: "0280001"), CancellationToken.None);

        Assert.Equal("CLUB DE PRUEBA", r.Valor!.Solicitante);
        Assert.Equal(("0280001", "CLUB DE PRUEBA", "", 0), (f.Guardados[0].IdClub, f.Guardados[0].Club, f.Guardados[0].Solicitante, f.Guardados[0].Licencia));
    }

    [Theory]
    [InlineData(null, "600111222")]
    [InlineData("no-es-email", "600111222")]
    [InlineData("ana@ejemplo.test", "123")]
    public async Task Hacen_falta_email_y_movil(string? email, string movil)
    {
        var r = await Caso(new Falso()).SolicitarAsync(Pedir(email: email, movil: movil), CancellationToken.None);

        Assert.Equal(EstadoSolicitudCertificado.DatosIncorrectos, r.Estado);
    }

    [Fact]
    public async Task Otros_necesita_la_descripcion_y_sin_pasarela_no_se_pide()
    {
        Assert.Equal(EstadoSolicitudCertificado.DatosIncorrectos, (await Caso(new Falso()).SolicitarAsync(Pedir(tipo: "Otros"), CancellationToken.None)).Estado);
        Assert.Equal(EstadoSolicitudCertificado.NoDisponible, (await Caso(new Falso(), configurado: false).SolicitarAsync(Pedir(), CancellationToken.None)).Estado);
    }

    [Fact]
    public async Task El_pago_autorizado_lo_marca_y_avisa_una_sola_vez()
    {
        var f = new Falso();
        var caso = Caso(f);
        var r1 = await caso.ConfirmarPagoAsync(Respuesta(), CancellationToken.None);
        var r2 = await caso.ConfirmarPagoAsync(Respuesta(), CancellationToken.None);

        Assert.True(r1.Valor!.Pagado);
        Assert.True(r2.Valor!.Pagado);
        Assert.Equal("Estar en posesión de licencia federativa en vigor", r1.Valor.TipoCertificado);
        var correo = Assert.Single(f.Correos);
        Assert.Equal("ana@ejemplo.test", correo.Para);
        Assert.Equal("aviso@ejemplo.test", correo.Copia);
        Assert.Contains("Años: 2026, 2025", correo.Texto, StringComparison.Ordinal);
        Assert.Contains("5,00 €", correo.Texto, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0190", "500", "0190")]   // denegado
    [InlineData("0000", "100", "IMPORTE")]   // autorizado por otro importe
    public async Task Un_pago_no_valido_no_cuenta(string respuesta, string importe, string anotado)
    {
        var f = new Falso();
        var r = await Caso(f).ConfirmarPagoAsync(Respuesta(respuesta, importe), CancellationToken.None);

        Assert.False(r.Valor!.Pagado);
        Assert.Equal([anotado], f.Anotados);
        Assert.Empty(f.Correos);
    }

    [Fact]
    public async Task Sin_firma_del_comercio_o_sin_pedido_no_se_toca_nada()
    {
        var f = new Falso();
        var bueno = Respuesta();
        var tocada = bueno with { Firma = Respuesta(importe: "1").Firma };

        Assert.Equal(EstadoPagoInscripcion.FirmaIncorrecta, (await Caso(f).ConfirmarPagoAsync(tocada, CancellationToken.None)).Estado);
        Assert.Equal(EstadoPagoInscripcion.NoExiste, (await Caso(f).ConfirmarPagoAsync(Respuesta(pedido: "0099"), CancellationToken.None)).Estado);
        Assert.Empty(f.Anotados);
    }
}
