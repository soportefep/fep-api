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

    private sealed class Falso : IAltaLicenciasRepository, IDocumentosLicencias, IEnvioCorreo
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

        /// <summary>Las de La Rioja en 2027 (docs/sql/tarifas-rioja-2027.sql).</summary>
        public List<TarifaLicenciaFila> Tarifas { get; } =
        [
            new("SENIOR", "J", 1930, 2009, 46m), new("CADETE-JUNIOR", "J", 2010, 2013, 35m), new("ALEVIN-BENJAMIN", "J", 2014, 2027, 29m),
        ];

        public Task<TarifaEncontrada?> TarifaAsync(int federacion, string tipo, int anioNacimiento, string anio, CancellationToken ct) =>
            Task.FromResult(tipo == "J" && federacion == 19 && anio == "2027"
                ? Tarifas.Where(t => t.AnoInicial <= anioNacimiento && t.AnoFinal >= anioNacimiento).Select(t => new TarifaEncontrada(t.Texto, t.Precio!.Value)).FirstOrDefault()
                : null);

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
            Task.FromResult<IReadOnlyList<TarifaLicenciaFila>>(federacion == 19 && anio == "2027" ? Tarifas : []);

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

        public bool YaPagado { get; set; }
        public DatosAvisoLicencia? Aviso { get; set; }

        public Task<DatosAvisoLicencia?> DatosAvisoAsync(PedidoLicenciaFila p, CancellationToken ct) =>
            Aviso is null ? throw new InvalidOperationException("sin datos") : Task.FromResult<DatosAvisoLicencia?>(Aviso);

        public Task<bool> MarcarPagadoAsync(PedidoLicenciaFila p, int pedido, CancellationToken ct)
        {
            Marcados.Add($"pagado {pedido}");
            return Task.FromResult(!YaPagado);
        }

        public Task AnotarRechazoAsync(PedidoLicenciaFila p, int pedido, string codigo, CancellationToken ct)
        {
            Marcados.Add($"{codigo} {pedido}");
            return Task.CompletedTask;
        }

        public List<ClubAfiliadoFila> Clubes { get; } = [new("1626001", "CLUB LOGROÑO", "LOGROÑO", false), new("1626002", "CLUB AL DÍA", null, true)];
        public List<string> Cuotas { get; } = [];
        public NuevoClub? ClubNuevo { get; private set; }
        public ResultadoAltaClub ResultadoClub { get; set; }
        public PedidoClubFila? PedidoClub { get; set; }
        public MarcaPagoClub MarcaClub { get; set; } = MarcaPagoClub.Pagado;

        public Task<IReadOnlyList<ClubAfiliadoFila>> ClubesAfiliablesAsync(int comunidad, string anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubAfiliadoFila>>(comunidad == 13 ? Clubes : []);

        public Task<int?> RenovarClubAsync(string idClub, string anio, decimal importe, string contacto, CancellationToken ct)
        {
            Cuotas.Add(FormattableString.Invariant($"{idClub} {anio} {importe} {contacto}"));
            return Task.FromResult<int?>(6001);
        }

        public Task<(ResultadoAltaClub Resultado, string IdClub, int Pedido)> GuardarClubAsync(NuevoClub n, string anio, decimal importe, string contacto, CancellationToken ct)
        {
            ClubNuevo = n;
            return Task.FromResult((ResultadoClub, "1626013", 6002));
        }

        public Task<PedidoClubFila?> PedidoClubAsync(int pedido, CancellationToken ct) => Task.FromResult(pedido == 6001 ? PedidoClub : null);

        public Task<MarcaPagoClub> MarcarClubPagadoAsync(PedidoClubFila p, int pedido, CancellationToken ct)
        {
            Marcados.Add($"club {p.IdClub} {pedido}");
            return Task.FromResult(MarcaClub);
        }

        public Task AnotarRechazoClubAsync(PedidoClubFila p, int pedido, string codigo, CancellationToken ct)
        {
            Marcados.Add($"club {codigo} {pedido}");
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

    private static AltaLicencias Caso(Falso f, bool configurado = true, DateTimeOffset? hoy = null, string? cuenta = "ES00 1234", string? carpeta = "Adjuntos", bool simulacro = false, bool oficiales = true) =>
        new(f, f, f, Pago(configurado), new OpcionesAltaLicencias { Cuenta = cuenta, CarpetaDocumentos = carpeta, EmailAvisos = "avisos@ejemplo.test", Simulacro = simulacro, TarifasOficiales = oficiales }, new RelojFijo(hoy ?? Ahora));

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
        Assert.Equal(("renovable", 46m, "SENIOR", 2027, 2026), (r.Valor!.Estado, r.Valor.Precio, r.Valor.Categoria, r.Valor.Anio, r.Valor.UltimoAnio));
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
        Assert.Equal(("jugador", 46m, "P"), (r.Valor!.Tipo, r.Valor.Importe, r.Valor.FormaPago));
        var valores = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(Convert.FromBase64String(r.Valor.Pago!.Parametros))!;
        Assert.Equal(("4600", "5001"), (FirmaRedsys.Valor(valores, "DS_MERCHANT_AMOUNT"), FirmaRedsys.Valor(valores, "DS_MERCHANT_ORDER")));
        Assert.Equal("https://web.ejemplo.test/licencia-pago", FirmaRedsys.Valor(valores, "DS_MERCHANT_URLOK"));
        Assert.Equal(("2027", 46m, 19), (f.Renovaciones[0].Anio, f.Renovaciones[0].Precio, f.Renovaciones[0].Federacion));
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
        Assert.Matches("^licencia-12345-2027-justificante-[0-9a-f]{24}\\.pdf$", Assert.Single(f.Documentos));

        // Sin la carpeta de la gestión no se podría abrir desde la ficha: no se admite la transferencia.
        Assert.Equal(EstadoAltaLicencia.NoDisponible,
            (await Caso(new Falso(), carpeta: null).RenovarAsync(new RenovarLicenciaDto(12345, "buena", "T"), Pdf, CancellationToken.None)).Estado);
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
    public async Task Alta_nueva_da_numero_y_formulario_de_pago_y_no_avisa_hasta_que_se_paga()
    {
        var f = new Falso();
        var r = await Caso(f).AltaAsync(Alta(), null, CancellationToken.None);

        Assert.Equal(EstadoAltaLicencia.Hecha, r.Estado);
        Assert.Equal((300001, 2027, 46m, true), (r.Valor!.Licencia, r.Valor.Anio, r.Valor.Importe, r.Valor.Nueva));
        Assert.NotNull(r.Valor.Pago);
        var n = Assert.Single(f.Altas);
        Assert.Equal((null, null, "12345678Z", "LUIS", 19, 13, 26), (n.IdFicha, n.Licencia, n.Dni, n.Nombre, n.Federacion, n.Comunidad, n.Provincia));
        Assert.Equal((true, true, true, false), (n.Espanol, n.Comunitario, n.Residente, n.Menor));
        Assert.Empty(f.Correos);
    }

    [Fact]
    public async Task Alta_por_transferencia_guarda_el_justificante_con_su_numero()
    {
        var f = new Falso();
        Assert.Equal(EstadoAltaLicencia.DatosIncorrectos, (await Caso(f).AltaAsync(Alta() with { FormaPago = "T" }, null, CancellationToken.None)).Estado);
        var r = await Caso(f).AltaAsync(Alta() with { FormaPago = "T" }, Pdf, CancellationToken.None);
        Assert.Null(r.Valor!.Pago);
        Assert.Matches("^licencia-300001-2027-justificante-[0-9a-f]{24}\\.pdf$", Assert.Single(f.Documentos));
        Assert.Equal("Alta de licencia 300001 (La Rioja)", Assert.Single(f.Correos).Asunto);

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
    public async Task Sin_las_tarifas_de_la_temporada_no_se_cobra_el_precio_de_otro_anio()
    {
        var f = new Falso();
        f.Tarifas.Clear();
        var formulario = await Caso(f).FormularioAltaAsync(CancellationToken.None);
        Assert.Equal((false, true), (formulario.Disponible, formulario.PrecioPendiente));
        Assert.Equal(EstadoAltaLicencia.NoDisponible, (await Caso(f).AltaAsync(Alta(), null, CancellationToken.None)).Estado);
        Assert.Equal("precio-pendiente", (await Caso(f).ConsultarAsync(new AccesoLicenciaDto(12345, "buena"), CancellationToken.None)).Valor!.Estado);
        Assert.Equal(EstadoAltaLicencia.NoDisponible, (await Caso(f).RenovarAsync(new RenovarLicenciaDto(12345, "buena", "P"), null, CancellationToken.None)).Estado);
        Assert.Empty(f.Altas);
        Assert.Empty(f.Renovaciones);
    }

    [Theory]
    [InlineData(2009, 46, "SENIOR")]
    [InlineData(2010, 35, "CADETE-JUNIOR")]
    [InlineData(2013, 35, "CADETE-JUNIOR")]
    [InlineData(2014, 29, "ALEVIN-BENJAMIN")]
    public async Task Cada_edad_paga_su_tarifa(int nacimiento, int precio, string categoria)
    {
        var f = new Falso();
        var r = await Caso(f).AltaAsync(Alta() with
        {
            FechaNacimiento = new DateOnly(nacimiento, 1, 1), Tutor = "Marta Sanz", DniTutor = "12345678Z", AutorizaTutor = true,
        }, null, CancellationToken.None);
        Assert.Equal(EstadoAltaLicencia.Hecha, r.Estado);
        Assert.Equal((precio, categoria), ((int)r.Valor!.Importe, f.Altas[0].Categoria));
    }

    [Theory]
    [InlineData(true, "Alta de licencia 12345 (La Rioja)")]
    [InlineData(false, "Renovación de licencia 12345 (La Rioja)")]
    public async Task Al_confirmarse_el_pago_se_avisa_a_la_FEP_una_sola_vez(bool alta, string asunto)
    {
        var f = new Falso
        {
            Pedido = new(500, 12345, "J", "2027", 46m, null, "PE", "ANA PÉREZ", "ana@x.es", "S"),
            Aviso = new(alta, "12345678Z", new DateTime(1990, 5, 5), "600111222", "CLUB LOGROÑO", "SENIOR", null),
        };
        await Caso(f).ConfirmarPagoAsync(Respuesta("5001", "4600", "0190"), CancellationToken.None);
        Assert.Empty(f.Correos);

        await Caso(f).ConfirmarPagoAsync(Respuesta("5001", "4600"), CancellationToken.None);
        var c = Assert.Single(f.Correos);
        Assert.Equal(("avisos@ejemplo.test", asunto), (c.Para, c.Asunto));
        Assert.Contains("Pago: confirmado con tarjeta", c.Texto, StringComparison.Ordinal);
        Assert.Contains("Club: CLUB LOGROÑO", c.Texto, StringComparison.Ordinal);
        Assert.Contains("Precio: 46,00 €", c.Texto, StringComparison.Ordinal);

        f.YaPagado = true;
        Assert.True((await Caso(f).ConfirmarPagoAsync(Respuesta("5001", "4600"), CancellationToken.None)).Valor!.Pagado);
        Assert.Single(f.Correos);

        // Si fallan los datos del aviso, el pago se confirma igual y se avisa con lo que hay.
        f.YaPagado = false;
        f.Aviso = null;
        Assert.True((await Caso(f).ConfirmarPagoAsync(Respuesta("5001", "4600"), CancellationToken.None)).Valor!.Pagado);
        Assert.Equal("Alta o renovación de licencia 12345 (La Rioja)", f.Correos[^1].Asunto);
    }

    [Fact]
    public void Los_avisos_van_por_defecto_a_info() =>
        Assert.Equal(("info@padelfederacion.es", null, true), (new OpcionesAltaLicencias().EmailAvisos, new OpcionesAltaLicencias().Cuenta, new OpcionesAltaLicencias().TarifasOficiales));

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

    private static AltaClubDto ClubBueno => new("Pádel Haro", "B-12345674", "Ana Ruiz", "Luis Gómez", "C/ Mayor 1", "Haro", "26200", "600 111 222",
        "club@x.es", null, 2, null, 0, 1, null, true);

    private static string Centimos(string parametros) =>
        System.Text.Json.JsonDocument.Parse(Convert.FromBase64String(parametros)).RootElement.GetProperty("DS_MERCHANT_AMOUNT").GetString()!;

    [Fact]
    public async Task Un_club_de_La_Rioja_se_renueva_por_100_euros_con_tarjeta()
    {
        var f = new Falso();
        var formulario = await Caso(f).FormularioClubAsync(CancellationToken.None);
        Assert.Equal((2027, true, 100m, 2), (formulario.Anio, formulario.Disponible, formulario.Precio, formulario.Clubes.Count));

        var d = new RenovarClubDto("1626001", "Luis", "600111222", "club@x.es", true);
        var r = await Caso(f).RenovarClubAsync(d, CancellationToken.None);
        Assert.Equal(("1626001", "CLUB LOGROÑO", 100m, false), (r.Valor!.IdClub, r.Valor.Nombre, r.Valor.Importe, r.Valor.Nuevo));
        Assert.Equal("10000", Centimos(r.Valor.Pago.Parametros));
        Assert.Equal(["1626001 2027 100 Luis · 600111222 · club@x.es"], f.Cuotas);

        Assert.Equal(EstadoAltaLicencia.NoRenovable, (await Caso(f).RenovarClubAsync(d with { IdClub = "1626002" }, CancellationToken.None)).Estado);
        Assert.Equal(EstadoAltaLicencia.DatosIncorrectos, (await Caso(f).RenovarClubAsync(d with { IdClub = "0128001" }, CancellationToken.None)).Estado);
        Assert.Equal(EstadoAltaLicencia.DatosIncorrectos, (await Caso(f).RenovarClubAsync(d with { AceptaCondiciones = false }, CancellationToken.None)).Estado);
        Assert.Equal(EstadoAltaLicencia.NoDisponible, (await Caso(f, configurado: false).RenovarClubAsync(d, CancellationToken.None)).Estado);
        Assert.Equal(EstadoAltaLicencia.NoDisponible, (await Caso(f, simulacro: true).RenovarClubAsync(d, CancellationToken.None)).Estado);
        Assert.Equal(EstadoAltaLicencia.NoDisponible, (await Caso(f, hoy: new(2026, 12, 31, 12, 0, 0, TimeSpan.FromHours(1))).RenovarClubAsync(d, CancellationToken.None)).Estado);
        Assert.Single(f.Cuotas);
    }

    [Fact]
    public async Task El_alta_de_un_club_comprueba_los_datos_y_que_no_conste()
    {
        var f = new Falso();
        AltaClubDto[] malos =
        [
            ClubBueno with { Cif = "B12345678" }, ClubBueno with { Cif = "PASAPORTE1" }, ClubBueno with { Cp = "28001" }, ClubBueno with { Nombre = " " },
            ClubBueno with { Email = "club" }, ClubBueno with { Contacto = null }, ClubBueno with { MuroCubiertas = -1 }, ClubBueno with { AceptaCondiciones = false },
        ];
        foreach (var malo in malos)
        {
            Assert.Equal(EstadoAltaLicencia.DatosIncorrectos, (await Caso(f).AltaClubAsync(malo, CancellationToken.None)).Estado);
        }

        Assert.Null(f.ClubNuevo);
        Assert.Equal(EstadoAltaLicencia.Hecha, (await Caso(f).AltaClubAsync(ClubBueno with { Cif = "12345678Z" }, CancellationToken.None)).Estado);
        Assert.Equal(EstadoAltaLicencia.Hecha, (await Caso(f).AltaClubAsync(ClubBueno with { Cif = "X1234567L" }, CancellationToken.None)).Estado);

        var r = await Caso(f).AltaClubAsync(ClubBueno, CancellationToken.None);
        Assert.Equal(("1626013", "PÁDEL HARO", 100m, true), (r.Valor!.IdClub, r.Valor.Nombre, r.Valor.Importe, r.Valor.Nuevo));
        Assert.Equal((13, 26, "B12345674", 2, 1), (f.ClubNuevo!.Comunidad, f.ClubNuevo.Provincia, f.ClubNuevo.Cif, f.ClubNuevo.CristalCubiertas, f.ClubNuevo.MuroDescubiertas));

        f.ResultadoClub = ResultadoAltaClub.Existe;
        Assert.Contains("renovación", (await Caso(f).AltaClubAsync(ClubBueno, CancellationToken.None)).Mensaje, StringComparison.Ordinal);
        f.ResultadoClub = ResultadoAltaClub.DeBaja;
        Assert.Contains("de baja", (await Caso(f).AltaClubAsync(ClubBueno, CancellationToken.None)).Mensaje, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("B12345674", true)]
    [InlineData("G1234567D", true)]
    [InlineData("B12345678", false)]
    [InlineData("I12345674", false)]
    [InlineData("", false)]
    public void Cif_de_una_entidad(string cif, bool valido) => Assert.Equal(valido, AltaLicencias.CifValido(cif));

    [Fact]
    public async Task El_pago_de_un_club_se_confirma_con_la_firma_y_se_avisa_una_vez()
    {
        var f = new Falso { PedidoClub = new("1626001", "2027", "CLUB LOGROÑO", 100m, false, "Luis · 600111222", false) };
        Assert.False((await Caso(f).ConfirmarPagoAsync(Respuesta("6001", "10000", "0190"), CancellationToken.None)).Valor!.Pagado);
        Assert.False((await Caso(f).ConfirmarPagoAsync(Respuesta("6001", "100"), CancellationToken.None)).Valor!.Pagado);
        Assert.Empty(f.Correos);

        var bien = await Caso(f).ConfirmarPagoAsync(Respuesta("6001", "10000"), CancellationToken.None);
        Assert.Equal(("club", 1626001, 100m, true), (bien.Valor!.Tipo, bien.Valor.Licencia, bien.Valor.Importe, bien.Valor.Pagado));
        var c = Assert.Single(f.Correos);
        Assert.Equal("Renovación de club 1626001 (La Rioja)", c.Asunto);
        Assert.Contains("Contacto: Luis · 600111222", c.Texto, StringComparison.Ordinal);

        f.MarcaClub = MarcaPagoClub.Repetida;
        await Caso(f).ConfirmarPagoAsync(Respuesta("6001", "10000"), CancellationToken.None);
        Assert.Single(f.Correos);

        f.MarcaClub = MarcaPagoClub.Duplicado;
        await Caso(f).ConfirmarPagoAsync(Respuesta("6001", "10000"), CancellationToken.None);
        Assert.StartsWith("Pago repetido", f.Correos[^1].Asunto, StringComparison.Ordinal);
        Assert.Equal(["club 0190 6001", "club IMPORTE 6001", "club 1626001 6001", "club 1626001 6001", "club 1626001 6001"], f.Marcados);
    }
}
