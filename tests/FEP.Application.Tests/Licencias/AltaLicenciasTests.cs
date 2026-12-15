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

    private sealed class Falso : IAltaLicenciasRepository, IDocumentosPreinscripcion, IEnvioCorreo
    {
        public LicenciaJugadorFila? Jugador { get; set; } = new(
            500, 12345, "ANA", "PÉREZ", "RUIZ", "ana@x.es", new DateTime(1990, 5, 5), "S", "2026", 19, "FEDERACION DE LA RIOJA", "S", "S", "PA");

        public PedidoLicenciaFila? Pedido { get; set; }
        public List<RenovacionJugador> Renovaciones { get; } = [];
        public List<string> Documentos { get; } = [];
        public List<FichaAltaFila> Fichas { get; } = [];
        public List<LicenciaFichaFila> Licencias { get; } = [];
        public List<NuevaLicenciaJugador> Altas { get; } = [];
        public List<CorreoSaliente> Correos { get; } = [];
        public bool Repetida { get; set; }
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

        public Task<IReadOnlyList<TarifaLicenciaFila>> TarifasJugadorAsync(int federacion, string anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<TarifaLicenciaFila>>(federacion == 19 ? [new("SENIOR", "J", 1900, 2100, 60m)] : []);

        public Task<IReadOnlyList<ClubAltaFila>> ClubesAsync(int comunidad, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubAltaFila>>(comunidad == 13 ? [new("1726001", "CLUB LOGROÑO", "LOGROÑO")] : []);

        public Task<IReadOnlyList<FichaAltaFila>> FichasAltaAsync(string dni, string nombre, string apellido1, string apellido2, DateOnly fechaNacimiento, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<FichaAltaFila>>(Fichas);

        public Task<IReadOnlyList<LicenciaFichaFila>> LicenciasFichaAsync(int idFicha, CancellationToken ct) => Task.FromResult<IReadOnlyList<LicenciaFichaFila>>(Licencias);

        public async Task<(int Licencia, int Pedido)?> GuardarAltaAsync(NuevaLicenciaJugador n, Func<int, Task<string>>? guardarJustificante, CancellationToken ct)
        {
            if (Repetida)
            {
                return null;
            }

            var numero = n.Licencia ?? 300001;
            if (guardarJustificante is not null)
            {
                await guardarJustificante(numero).ConfigureAwait(false);
            }

            Altas.Add(n);
            return (numero, n.FormaPago == "P" ? 5003 : 0);
        }

        public bool Configurado => true;

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Add(correo);
            return Task.FromResult(true);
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

    private static AltaLicencias Caso(Falso f, bool configurado = true, DateTimeOffset? hoy = null, string? cuenta = "ES00 1234", bool simulacro = false, bool oficiales = true) =>
        new(f, f, f, Pago(configurado), new OpcionesAltaLicencias { Cuenta = cuenta, EmailAvisos = "avisos@ejemplo.test", Simulacro = simulacro, TarifasOficiales = oficiales }, new RelojFijo(hoy ?? Ahora));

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

    private static AltaLicenciaJugadorDto Alta() => new(
        "12.345.678-z", "Luis", "Gómez", "Sanz", "M", new DateOnly(1990, 2, 2), 71, null, false, false, "1726001", "C/ Mayor 1", "Logroño",
        "26001", "600 111 222", "luis@x.es", null, null, false, "P", true);

    [Fact]
    public async Task Alta_nueva_da_numero_formulario_de_pago_y_aviso()
    {
        var f = new Falso();
        var r = await Caso(f).AltaAsync(Alta(), null, CancellationToken.None);

        Assert.Equal(EstadoAltaLicencia.Hecha, r.Estado);
        Assert.Equal((300001, 2027, 60m, true), (r.Valor!.Licencia, r.Valor.Anio, r.Valor.Importe, r.Valor.Nueva));
        Assert.NotNull(r.Valor.Pago);
        var n = Assert.Single(f.Altas);
        Assert.Equal((null, null, "12345678Z", "LUIS", 19, 13, 26), (n.IdFicha, n.Licencia, n.Dni, n.Nombre, n.Federacion, n.Comunidad, n.Provincia));
        Assert.Equal((true, true, true, false), (n.Espanol, n.Comunitario, n.Residente, n.Menor));
        Assert.Contains("300001", Assert.Single(f.Correos).Asunto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Alta_por_transferencia_guarda_el_justificante_con_su_numero()
    {
        var f = new Falso();
        Assert.Equal(EstadoAltaLicencia.DatosIncorrectos, (await Caso(f).AltaAsync(Alta() with { FormaPago = "T" }, null, CancellationToken.None)).Estado);
        var r = await Caso(f).AltaAsync(Alta() with { FormaPago = "T" }, Pdf, CancellationToken.None);
        Assert.Null(r.Valor!.Pago);
        Assert.Equal(["licencia-300001-2027-justificante.pdf"], f.Documentos);

        // Sin cuenta configurada no hay transferencia, tampoco al renovar.
        Assert.Equal(EstadoAltaLicencia.NoDisponible, (await Caso(f, cuenta: null).AltaAsync(Alta() with { FormaPago = "T" }, Pdf, CancellationToken.None)).Estado);
        Assert.Equal(EstadoAltaLicencia.NoDisponible, (await Caso(f, cuenta: null).RenovarAsync(new RenovarLicenciaDto(12345, "buena", "T"), Pdf, CancellationToken.None)).Estado);
    }

    [Fact]
    public async Task Alta_con_datos_que_no_valen_no_guarda_nada()
    {
        var f = new Falso();
        AltaLicenciaJugadorDto[] malas =
        [
            Alta() with { Dni = "12345678A" },                                   // letra
            Alta() with { Dni = "X1234567L" },                                   // un español no tiene NIE
            Alta() with { Dni = null },                                          // adulto sin DNI
            Alta() with { Cp = "28001" },                                        // no es de La Rioja
            Alta() with { IdClub = "9999999" },                                  // club de fuera de la lista
            Alta() with { FechaNacimiento = new DateOnly(2012, 5, 5) },          // menor sin tutor
            Alta() with { Email = "luis" },
            Alta() with { AceptaCondiciones = false },
            Alta() with { FormaPago = "X" },
        ];
        foreach (var d in malas)
        {
            Assert.Equal(EstadoAltaLicencia.DatosIncorrectos, (await Caso(f).AltaAsync(d, null, CancellationToken.None)).Estado);
        }

        Assert.Empty(f.Altas);
        Assert.Empty(f.Correos);
    }

    [Fact]
    public async Task Alta_de_un_menor_de_14_sin_DNI_guarda_quien_autoriza()
    {
        var f = new Falso();
        var r = await Caso(f).AltaAsync(Alta() with
        {
            Dni = null, FechaNacimiento = new DateOnly(2016, 5, 5), Tutor = "Marta Sanz", DniTutor = "12345678Z", AutorizaTutor = true,
        }, null, CancellationToken.None);
        Assert.Equal(EstadoAltaLicencia.Hecha, r.Estado);
        Assert.Equal(("", true, "MARTA SANZ · 12345678Z"), (f.Altas[0].Dni, f.Altas[0].Menor, f.Altas[0].Tutor));
    }

    [Fact]
    public async Task Alta_de_quien_ya_consta()
    {
        async Task<(EstadoAltaLicencia Estado, Falso F, string? Mensaje)> Con(FichaAltaFila ficha, params LicenciaFichaFila[] licencias)
        {
            var f = new Falso();
            f.Fichas.Add(ficha);
            f.Licencias.AddRange(licencias);
            var r = await Caso(f).AltaAsync(Alta(), null, CancellationToken.None);
            return (r.Estado, f, r.Mensaje);
        }

        var suya = new FichaAltaFila(77, "12345678-Z", "LUIS", "GOMEZ", "SANZ", new DateTime(1990, 2, 2));

        // Con ficha pero sin licencia de jugador (por ejemplo, un técnico): su ficha y número nuevo.
        var sinLicencia = await Con(suya);
        Assert.Equal((77, null), (sinLicencia.F.Altas[0].IdFicha, sinLicencia.F.Altas[0].Licencia));

        // Alta de este año sin pagar: se vuelve a pagar con el mismo número.
        var sinPagar = await Con(suya, new LicenciaFichaFila(299000, 2027, 19, "PE", "N"));
        Assert.Equal((77, 299000), (sinPagar.F.Altas[0].IdFicha, sinPagar.F.Altas[0].Licencia));

        var renueva = await Con(suya, new LicenciaFichaFila(1000, 2025, 19, "PA", "S"));
        Assert.Contains("renuévala", renueva.Mensaje, StringComparison.Ordinal);
        var pagada = await Con(suya, new LicenciaFichaFila(1000, 2027, 19, "PA", "N"));
        Assert.Equal(EstadoAltaLicencia.NoRenovable, pagada.Estado);
        var deOtra = await Con(suya, new LicenciaFichaFila(1000, 2026, 1, "PA", "S"));
        Assert.Contains("otra federación", deOtra.Mensaje, StringComparison.Ordinal);
        var otroNombre = await Con(suya with { Nombre = "PEDRO" });
        Assert.Equal(EstadoAltaLicencia.DatosIncorrectos, otroNombre.Estado);
        var otroDni = await Con(suya with { Dni = "" });
        Assert.Equal(EstadoAltaLicencia.DatosIncorrectos, otroDni.Estado);
        Assert.All([renueva.F, pagada.F, deOtra.F, otroNombre.F, otroDni.F], f => Assert.Empty(f.Altas));
    }

    [Fact]
    public async Task Antes_de_enero_en_simulacro_o_repetida_no_hay_alta()
    {
        var diciembre = new DateTimeOffset(2026, 12, 31, 23, 0, 0, TimeSpan.FromHours(1));
        var f = new Falso();
        Assert.False((await Caso(f, hoy: diciembre).FormularioAltaAsync(CancellationToken.None)).Disponible);
        Assert.Equal(EstadoAltaLicencia.NoDisponible, (await Caso(f, hoy: diciembre).AltaAsync(Alta(), null, CancellationToken.None)).Estado);

        Assert.True((await Caso(f).FormularioAltaAsync(CancellationToken.None)).Disponible);
        Assert.Contains("Modo de prueba", (await Caso(f, simulacro: true).AltaAsync(Alta(), null, CancellationToken.None)).Mensaje, StringComparison.Ordinal);
        Assert.Contains("Modo de prueba", (await Caso(f, simulacro: true).RenovarAsync(new RenovarLicenciaDto(12345, "buena", "P"), null, CancellationToken.None)).Mensaje, StringComparison.Ordinal);
        Assert.Empty(f.Renovaciones);

        f.Repetida = true;
        Assert.Equal(EstadoAltaLicencia.NoRenovable, (await Caso(f).AltaAsync(Alta(), null, CancellationToken.None)).Estado);
        Assert.Empty(f.Altas);
    }

    [Fact]
    public async Task Sin_precio_oficial_no_se_ensenan_tarifas_ni_se_cobra()
    {
        var f = new Falso();
        var caso = Caso(f, oficiales: false);
        var formulario = await caso.FormularioAltaAsync(CancellationToken.None);
        Assert.Equal((false, true, 0), (formulario.Disponible, formulario.PrecioPendiente, formulario.Tarifas.Count));
        Assert.Equal(EstadoAltaLicencia.NoDisponible, (await caso.AltaAsync(Alta(), null, CancellationToken.None)).Estado);
        Assert.Equal(EstadoAltaLicencia.NoDisponible, (await caso.RenovarAsync(new RenovarLicenciaDto(12345, "buena", "P"), null, CancellationToken.None)).Estado);
        var consulta = (await caso.ConsultarAsync(new AccesoLicenciaDto(12345, "buena"), CancellationToken.None)).Valor!;
        Assert.Equal(("precio-pendiente", null, null), (consulta.Estado, consulta.Precio, consulta.Categoria));
        Assert.Empty(f.Altas);
        Assert.Empty(f.Renovaciones);

        // En simulacro se ve el formulario, sin precios.
        formulario = await Caso(f, simulacro: true, oficiales: false).FormularioAltaAsync(CancellationToken.None);
        Assert.Equal((true, 0), (formulario.Disponible, formulario.Tarifas.Count));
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
