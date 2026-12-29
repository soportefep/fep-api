using System.Text.Json;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Application.Contenidos;
using FEP.Contracts.Competicion;

namespace FEP.Application.Tests.Competicion;

/// <summary>Inscripción de una pareja con pago por Redsys (antes Camp_Parejas.asp, Camp_Parejas_intro.asp y Camp_Parejas_TPV*.asp).</summary>
public sealed class AltaInscripcionParejaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 10, 12, 0, 0, TimeSpan.FromHours(1));

    /// <summary>Clave inventada (24 bytes en base64), solo para los tests.</summary>
    private const string Clave = "MDEyMzQ1Njc4OWFiY2RlZmdoaWprbG1u";

    private static OpcionesPagoInscripcion Pago(bool configurado = true) => new()
    {
        UrlRedsys = "https://sis-t.redsys.es:25443/sis/realizarPago",
        CodigoComercio = configurado ? "999008881" : null,
        Terminal = "001",
        Clave = configurado ? Clave : null,
        UrlNotificacion = "https://api.ejemplo.test/api/v1/competicion/inscripciones/parejas/pago/notificacion",
        UrlWeb = "https://web.ejemplo.test/",
    };

    private sealed class RelojFijo(DateTimeOffset madrid) : IReloj
    {
        public DateTimeOffset AhoraUtc => madrid.ToUniversalTime();
        public DateTimeOffset AhoraMadrid => madrid;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(madrid.DateTime);
    }

    private sealed class HtmlTal : IHtmlSeguro
    {
        public string? Sanear(string? html) => html;

        public string? Texto(string? html) => html;
    }

    private sealed class Falso : IAltaInscripcionesRepository, IEnvioCorreo
    {
        public string Nombre { get; init; } = "OPEN PRUEBA ";
        public string Modalidad { get; init; } = "ABSOLUTO";
        public string Liga { get; init; } = "N";
        public string Circuito { get; init; } = "";
        public int Anio { get; init; } = 2026;
        public DateTime Fin { get; init; } = new(2026, 12, 20, 14, 0, 0);
        public string Solo { get; init; } = "N";
        public int? ClubAutonomia { get; init; }
        public int? ResidenciaAutonomia { get; init; }
        public int? ResidenciaProvincia { get; init; }
        public string Mixta { get; init; } = "N";

        /// <summary>Silla: la cuota de la categoría mixta, la única de esos torneos.</summary>
        public decimal? CuotaSilla { get; init; }
        public List<NuevaInscripcionPareja> SinPago { get; } = [];

        /// <summary>La cuota de todas las categorías, en vez de la de cada una: 0 o sin escribir.</summary>
        public bool SinCuota { get; init; }
        public decimal? Cuota { get; init; }

        /// <summary>Dónde se ha buscado a los repetidos al guardar sin pago: género y categoría.</summary>
        public List<(string? Genero, string? Categoria)> Repetidos { get; } = [];
        public bool SeAdelanta { get; init; }
        public HashSet<int> YaInscritos { get; } = [];

        public bool SinMixta { get; init; }

        /// <summary>Si el torneo admite comunitarios, residentes y extranjeros.</summary>
        public string Admite { get; init; } = "SSS";

        /// <summary>Si la jugadora 1002 es española, comunitaria y residente (un espacio: en blanco en la ficha).</summary>
        public string Origen { get; init; } = "SNN";

        /// <summary>La FEP ya ha puesto el DNI o la fecha que faltaba en la ficha.</summary>
        public bool FichaArreglada { get; set; }
        public List<NuevaInscripcionPareja> Guardadas { get; } = [];
        public List<CorreoSaliente> Correos { get; } = [];
        public List<string> Rechazos { get; } = [];
        public bool Pagada { get; set; }

        public Task<TorneoAltaFila?> TorneoAsync(int idTorneo, CancellationToken ct) => Task.FromResult(idTorneo == 31400
            ? new TorneoAltaFila(31400, Nombre, "S", 0, Anio, "PAREJAS", Modalidad, Circuito, Liga, Fin, Solo, "S", 50, "<p>Info</p>", "<p>&nbsp;</p>")
            : null);

        public async Task<IReadOnlyList<DesgloseAltaFila>> DesglosesAsync(int idTorneo, CancellationToken ct) =>
            await Desgloses() is var filas && SinCuota ? [.. filas.Select(d => d with { Cuota = Cuota })] : filas;

        private Task<IReadOnlyList<DesgloseAltaFila>> Desgloses() =>
            Task.FromResult<IReadOnlyList<DesgloseAltaFila>>(Circuito == "SILLA" ? [new("X", "ABSOLUTO", CuotaSilla, 1920, 2007, 0, 0, 0, 0, "S", "S", "S", 15)] : Modalidad == "MENORES" ? [
                new("M", "ALEVIN", 19m, 2014, 2024, 0, 0, 0, 0, "S", "S", "S", 7, "S", "S"),
                new("F", "ALEVIN", 19m, 2014, 2024, 0, 0, 0, 0, "S", "S", "S", 7, "S", "S"),
                new("X", "ALEVIN", 18m, 2014, 2024, 0, 0, 0, 0, "S", "S", "S", 7, Mixta, "S"),
                new("M", "INFANTIL", 19m, 2012, 2024, 0, 0, 0, 0, "S", "S", "S", 7, "S", "N"),
                new("M", "JUNIOR", 19m, 2008, 2024, 0, 0, 0, 0, "S", "S", "S", 7, "N", "S")] : Modalidad == "VETERANOS" ? [
                new("M", "Cat40 ", 23m, 1920, 1991, 0, 0, 0, 0, "S", "S", "S", 7, "S"),
                new("X", "Cat35", 24m, 1920, 1992, 0, 0, 0, 0, "S", "S", "S", 7, "S"),
                new("M", "Cat35", 23m, 1920, 1992, 0, 0, 0, 0, "S", "S", "S", 7, "S"),
                new("M", "Cat60", 23m, 1920, 1966, 0, 0, 0, 0, "S", "S", "S", 7, "N")] : [
                new("M", "ABSOLUTO", 25m, 0, 2010, ResidenciaAutonomia, ResidenciaProvincia, ClubAutonomia, 0, Admite[..1], Admite[1..2], Admite[2..], 7, null, null, "Galicia ", "Lugo", "Madrid"),
                .. SinMixta ? Array.Empty<DesgloseAltaFila>() : [new("X", "ABSOLUTO", 20m, 0, 0, 0, 0, 0, 0, "S", "S", "S", 0)]]);

        public Task<JugadorAltaFila?> JugadorAsync(int licencia, int anio, CancellationToken ct, bool silla = false) => Task.FromResult(silla != (Circuito == "SILLA") ? null : licencia switch
        {
            1001 => new JugadorAltaFila(1001, "ANA", "PRUEBA", "UNO", new DateTime(1990, 5, 3), "12345678Z", "M", 13, 28, "S", "0012345", 13, 28, "S", "N", "N"),
            1002 => new JugadorAltaFila(1002, "BEA", "PRUEBA", "DOS", new DateTime(1992, 1, 9), "X1234567L", "M", 13, 28, "S", "0012345", 9, 8, Origen[..1], Origen[1..2], Origen[2..]),
            1003 => new JugadorAltaFila(1003, "CAR", "PRUEBA", null, new DateTime(1991, 2, 2), "11111111H", "F", 13, 28, "S", null, null, null, "S", "N", "N"),
            1005 => new JugadorAltaFila(1005, "EVA", "PRUEBA", null, new DateTime(2012, 4, 4), "33333333P", "M", 13, 28, "S", null, null, null, "S", "N", "N"),
            1004 => new JugadorAltaFila(1004, "DAN", "PRUEBA", null, new DateTime(1993, 3, 3), "22222222J", "M", 13, 28, "N", null, null, null, "S", "N", "N"),
            1006 => new JugadorAltaFila(1006, "FER", "PRUEBA", null, new DateTime(1994, 6, 6), FichaArreglada ? "44444444A" : " ", "M", 13, 28, "S", null, null, null, "S", "N", "N"),
            1007 => new JugadorAltaFila(1007, "GIL", "PRUEBA", null, FichaArreglada ? new DateTime(1994, 6, 6) : null, "44444444A", "M", 13, 28, "S", null, null, null, "S", "N", "N"),
            2001 => new JugadorAltaFila(2001, "HUGO", "MENOR", null, new DateTime(2015, 3, 1), null, "M", 13, 28, "S", null, null, null, "S", "N", "N"),
            2002 => new JugadorAltaFila(2002, "IVAN", "MENOR", null, new DateTime(2014, 6, 2), "", "M", 13, 28, "S", null, null, null, "S", "N", "N", "N"),
            2003 => new JugadorAltaFila(2003, "JULIA", "MENOR", null, new DateTime(2015, 7, 3), null, "F", 13, 28, "S", null, null, null, "S", "N", "N"),
            2004 => new JugadorAltaFila(2004, "KEVIN", "MENOR", null, new DateTime(2014, 8, 4), null, "M", 13, 28, "S", null, null, null, "N", "S", "N", "N"),
            2005 => new JugadorAltaFila(2005, "LUCA", "MENOR", null, new DateTime(2014, 9, 5), null, "M", 13, 28, "S", null, null, null, "N", "S", "N", "S"),
            _ => (JugadorAltaFila?)null,
        });

        public Task<NombreTecnicoFila?> NombreTecnicoAsync(int licencia, int anio, CancellationToken ct) => Task.FromResult(licencia switch
        {
            777 => new NombreTecnicoFila("TINA PRUEBA ", true),
            778 => new NombreTecnicoFila("TONI PRUEBA", false),
            _ => null,
        });

        public Task<bool> TecnicoAsync(int licencia, int anio, CancellationToken ct) => Task.FromResult(licencia == 777);

        public Task<bool> YaInscritoAsync(int idTorneo, int licencia, string genero, CancellationToken ct) => Task.FromResult(YaInscritos.Contains(licencia));

        /// <summary>Menores: con qué categoría se ha preguntado si ya está inscrito/a (<c>null</c>: en todo el torneo).</summary>
        public List<string?> CategoriasMiradas { get; } = [];
        public List<int> MenoresAnotados { get; } = [];
        public int InhabilitadoNacional { get; init; }

        public Task<bool> YaInscritoMenoresAsync(int idTorneo, int licencia, string? categoria, CancellationToken ct)
        {
            CategoriasMiradas.Add(categoria);
            return Task.FromResult(YaInscritos.Contains(licencia));
        }

        public Task<bool> SancionadoAsync(int licencia, CancellationToken ct, bool silla = false) => Task.FromResult(licencia == InhabilitadoNacional);

        public Task AnotarMenoresAsync(int id, DateTime ahora, CancellationToken ct)
        {
            MenoresAnotados.Add(id);
            return Task.CompletedTask;
        }

        public Task<decimal> PuntosAsync(int licencia, int idFederacion, int tipoRanking, CancellationToken ct) => Task.FromResult(licencia == 1001 ? 150.4m : 90m);

        public Task<InscripcionGuardada> GuardarAsync(NuevaInscripcionPareja p, CancellationToken ct)
        {
            Guardadas.Add(p);
            return Task.FromResult(new InscripcionGuardada(5001, 42, $"31400-5001-{p.Sufijo}"));
        }

        public Task<InscripcionGuardada?> GuardarSinPagoAsync(NuevaInscripcionPareja p, CancellationToken ct, string? genero = null, string? categoria = null)
        {
            Repetidos.Add((genero, categoria));
            SinPago.Add(p);
            return Task.FromResult(SeAdelanta ? null : new InscripcionGuardada(5002, 43, $"31400-5002-{p.Sufijo}"));
        }

        public List<InscripcionPendienteFila> Pendientes { get; } = [];
        public List<(int Id, decimal Cuota)> Preparadas { get; } = [];

        public Task<IReadOnlyList<InscripcionPendienteFila>> PendientesAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<InscripcionPendienteFila>>(Pendientes);

        public Task<InscripcionGuardada?> PrepararPagoAsync(int id, decimal cuota, int sufijo, CancellationToken ct)
        {
            Preparadas.Add((id, cuota));
            return Task.FromResult<InscripcionGuardada?>(id == 63 ? null : new(id, 42, $"31400-{id}-{sufijo}"));   // la 63 se acaba de pagar
        }

        public Task<InscripcionPagoFila?> PorPedidoAsync(int pedido, CancellationToken ct) => Task.FromResult(pedido == 42
            ? new InscripcionPagoFila(5001, 31400, "OPEN PRUEBA", "31400-5001-1234", "M", "ABSOLUTO", ["Ana Prueba Uno", "Bea Prueba Dos"],
                ["ana@ejemplo.test", "bea@ejemplo.test"], 25m, Pagada, Modalidad)
            : null);

        public Task<bool> MarcarPagadaAsync(int id, string respuesta, CancellationToken ct)
        {
            var antes = Pagada;
            Pagada = true;
            return Task.FromResult(!antes);
        }

        public Task AnotarRechazoAsync(int id, string respuesta, CancellationToken ct)
        {
            Rechazos.Add(respuesta);
            return Task.CompletedTask;
        }

        public bool FallaCorreo { get; init; }
        public bool Configurado => true;

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Add(correo);
            return Task.FromResult(!FallaCorreo);
        }
    }

    private static AltaInscripcionPareja Caso(Falso f, bool configurado = true, DateTimeOffset? ahora = null) =>
        new(f, f, new HtmlTal(), Pago(configurado), new RelojFijo(ahora ?? Ahora));

    private static JugadorAltaDto Ana(string dni = "12.345.678-z", DateOnly? nac = null) =>
        new(1001, dni, nac ?? new DateOnly(1990, 5, 3), "600000000", "ana@ejemplo.test");

    private static readonly JugadorAltaDto Bea = new(1002, "x1234567l", new DateOnly(1992, 1, 9), null, "bea@ejemplo.test");

    private static InscribirParejaDto Pareja(JugadorAltaDto? j1 = null, JugadorAltaDto? j2 = null, int? coach = null) =>
        new(j1 ?? Ana(), j2 ?? Bea, coach, "Preferimos jugar por la tarde", true);

    /// <summary>Lo que Redsys devolvería, firmado con la clave del comercio.</summary>
    private static ConfirmarPagoInscripcionDto Respuesta(string respuesta = "0000", string importe = "5000", string pedido = "0042", string clave = Clave)
    {
        var parametros = FirmaRedsys.Parametros(new Dictionary<string, string>
        {
            ["Ds_Order"] = pedido, ["Ds_Response"] = respuesta, ["Ds_Amount"] = importe, ["Ds_MerchantCode"] = "999008881",
            ["Ds_Date"] = "10%2F12%2F2026",
        });
        // Redsys devuelve la firma en base64 «URL».
        var firma = FirmaRedsys.Firmar(clave, pedido, parametros).Replace('+', '-').Replace('/', '_');
        return new(FirmaRedsys.Version, parametros, firma);
    }

    [Fact]
    public void La_firma_de_Redsys_se_verifica_y_no_vale_si_se_toca_algo()
    {
        var r = Respuesta();
        var valores = FirmaRedsys.Verificar(Clave, r.VersionFirma, r.Parametros, r.Firma);
        Assert.NotNull(valores);
        Assert.Equal("0042", FirmaRedsys.Valor(valores!, "DS_ORDER"));
        Assert.Equal("10/12/2026", FirmaRedsys.Valor(valores!, "Ds_Date"));

        Assert.Null(FirmaRedsys.Verificar("YWJjZGVmZ2hpamtsbW5vcHFyc3R1dnd4", r.VersionFirma, r.Parametros, r.Firma));   // otra clave
        var tocados = Respuesta(importe: "1");
        Assert.Null(FirmaRedsys.Verificar(Clave, r.VersionFirma, tocados.Parametros, r.Firma));                          // otros parámetros
        Assert.Null(FirmaRedsys.Verificar(Clave, "HMAC_SHA512_V2", r.Parametros, r.Firma));
        Assert.Null(FirmaRedsys.Verificar(Clave, r.VersionFirma, "no-es-base64!", r.Firma));
        Assert.True(FirmaRedsys.Autorizado("0000"));
        Assert.True(FirmaRedsys.Autorizado("0099"));
        Assert.False(FirmaRedsys.Autorizado("0190"));
        Assert.False(FirmaRedsys.Autorizado(""));
    }

    [Fact]
    public async Task El_formulario_dice_si_se_puede_inscribir_aqui()
    {
        var f = new Falso();
        var dto = await Caso(f).FormularioAsync(31400, default);
        Assert.NotNull(dto);
        Assert.True(dto!.Abierta);
        Assert.Equal("OPEN PRUEBA", dto.Torneo);
        Assert.Equal(50, dto.MaxObservaciones);
        Assert.Equal(2010, dto.AnioMax);
        Assert.Null(dto.AnioMin);
        Assert.Equal("<p>Info</p>", dto.Informacion);
        Assert.Null(dto.Condiciones);   // solo un &nbsp; del editor
        Assert.Equal(["M", "X"], dto.Cuotas.Select(c => c.Genero));
        Assert.Equal(25m, dto.Cuotas[0].Cuota);

        Assert.Equal("sin-pago", (await Caso(f, configurado: false).FormularioAsync(31400, default))!.Motivo);
        Assert.Equal("web-actual", (await Caso(new Falso { Modalidad = "PROMESAS" }).FormularioAsync(31400, default))!.Motivo);
        Assert.Equal("liga", (await Caso(new Falso { Liga = "S" }).FormularioAsync(31400, default))!.Motivo);
        Assert.Equal("cerrada", (await Caso(new Falso { Liga = "S" }, ahora: new DateTimeOffset(2026, 12, 20, 14, 0, 0, TimeSpan.FromHours(1))).FormularioAsync(31400, default))!.Motivo);
        Assert.Equal("cerrada", (await Caso(f, ahora: new DateTimeOffset(2026, 12, 20, 14, 0, 0, TimeSpan.FromHours(1))).FormularioAsync(31400, default))!.Motivo);
        Assert.Null(await Caso(f).FormularioAsync(1, default));
    }

    [Fact]
    public async Task Inscribe_la_pareja_pendiente_de_pago_y_da_el_pago_de_Redsys_firmado()
    {
        var f = new Falso();
        var r = await Caso(f).InscribirAsync(31400, Pareja(coach: 777), default);

        Assert.Equal(EstadoAltaInscripcion.Creada, r.Estado);
        var g = Assert.Single(f.Guardadas);
        Assert.Equal("M", g.Genero);
        Assert.Equal("ABSOLUTO", g.Categoria);
        Assert.Equal(777, g.Coach);
        Assert.Equal(150.4m, g.Jugador1.Puntos);
        Assert.Equal("ana@ejemplo.test", g.Jugador1.Email);
        Assert.Equal("Preferimos jugar por la tarde", g.Observaciones);
        Assert.InRange(g.Sufijo, 1000, 9999);

        var dto = r.Valor!;
        Assert.Equal(50m, dto.Importe);   // 25 € × 2
        Assert.Equal(["ANA PRUEBA UNO", "BEA PRUEBA DOS"], dto.Jugadores);
        Assert.Equal("https://sis-t.redsys.es:25443/sis/realizarPago", dto.Pago!.Url);
        var parametros = JsonDocument.Parse(Convert.FromBase64String(dto.Pago.Parametros)).RootElement;
        Assert.Equal("5000", parametros.GetProperty("DS_MERCHANT_AMOUNT").GetString());
        Assert.Equal("0042", parametros.GetProperty("DS_MERCHANT_ORDER").GetString());
        Assert.Equal("https://web.ejemplo.test/inscripcion-pago", parametros.GetProperty("DS_MERCHANT_URLOK").GetString());
        Assert.Equal(FirmaRedsys.Firmar(Clave, "0042", dto.Pago.Parametros), dto.Pago.Firma);
    }

    [Theory]
    [InlineData(1006)]   // ficha sin DNI
    [InlineData(1007)]   // ficha sin fecha de nacimiento
    public async Task Si_a_la_ficha_le_falta_el_DNI_o_la_fecha_no_se_guarda_nada_y_al_arreglarla_entra_con_los_mismos_datos(int licencia)
    {
        var f = new Falso();
        var pareja = Pareja(j2: new(licencia, "44444444A", new DateOnly(1994, 6, 6), null, "dos@ejemplo.test"));

        var r = await Caso(f).InscribirAsync(31400, pareja, default);
        Assert.Equal(EstadoAltaInscripcion.DatosIncorrectos, r.Estado);
        Assert.StartsWith("Jugador/a 2: en la FEP no tenemos su DNI o su fecha de nacimiento", r.Mensaje, StringComparison.Ordinal);
        Assert.Contains("vuelve a mandar este formulario, antes del cierre", r.Mensaje, StringComparison.Ordinal);
        Assert.Empty(f.Guardadas);

        f.FichaArreglada = true;
        Assert.Equal(EstadoAltaInscripcion.Creada, (await Caso(f).InscribirAsync(31400, pareja, default)).Estado);
        Assert.Single(f.Guardadas);
    }

    [Theory]
    [InlineData("99999999R", null, "el DNI no coincide")]
    [InlineData(null, "1990-05-04", "la fecha de nacimiento no coincide")]
    public async Task Si_el_DNI_o_la_fecha_no_son_los_de_la_ficha_no_se_inscribe(string? dni, string? nac, string error)
    {
        var f = new Falso();
        var r = await Caso(f).InscribirAsync(31400, Pareja(Ana(dni ?? "12345678Z", nac is null ? null : DateOnly.Parse(nac, System.Globalization.CultureInfo.InvariantCulture))), default);
        Assert.Equal(EstadoAltaInscripcion.DatosIncorrectos, r.Estado);
        Assert.Contains("Jugador/a 1: " + error, r.Mensaje, StringComparison.Ordinal);
        Assert.Empty(f.Guardadas);
    }

    /// <summary>La web actual se para al comparar las fechas (Camp_Parejas_intro.asp:83).</summary>
    [Fact]
    public async Task Si_al_jugador_1_le_falta_la_fecha_en_la_ficha_sale_el_aviso_y_no_el_de_la_licencia()
    {
        var f = new Falso { SinMixta = true };
        var r = await Caso(f).InscribirAsync(31400, Pareja(new(1007, "44444444A", new DateOnly(1998, 6, 15), null, "uno@ejemplo.test")), default);
        Assert.Equal(EstadoAltaInscripcion.DatosIncorrectos, r.Estado);
        Assert.StartsWith("Jugador/a 1: en la FEP no tenemos su DNI o su fecha de nacimiento", r.Mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("no encontramos su licencia", r.Mensaje, StringComparison.Ordinal);
        Assert.Empty(f.Guardadas);
    }

    [Theory]
    [InlineData(999999, 1002, "Jugador/a 1: no encontramos su licencia")]
    [InlineData(1001, 999999, "Jugador/a 2: no encontramos su licencia")]
    [InlineData(999998, 999999, "Jugador/a 2: no encontramos su licencia")]
    public async Task Una_licencia_que_no_existe_da_su_aviso_aunque_el_torneo_no_tenga_categoria_mixta(int una, int otra, string aviso)
    {
        var f = new Falso { SinMixta = true };
        var r = await Caso(f).InscribirAsync(31400, Pareja(Ana() with { Licencia = una }, Bea with { Licencia = otra }), default);
        Assert.Equal(EstadoAltaInscripcion.DatosIncorrectos, r.Estado);
        Assert.Contains(aviso, r.Mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("categoría", r.Mensaje, StringComparison.Ordinal);
        Assert.Empty(f.Guardadas);
    }

    [Theory]
    [InlineData("SSS", "NNN", true)]     // el torneo admite a todos
    [InlineData("NNN", "SNN", true)]     // solo españoles, y lo es
    [InlineData("NSS", "NSN", false)]    // no admite comunitarios
    [InlineData("SNS", "NNS", false)]    // no admite residentes
    [InlineData("SSN", "NNN", false)]    // no admite extranjeros
    [InlineData("SSN", "NSN", true)]     // comunitaria: no cuenta como extranjera
    [InlineData("SSN", "NNS", true)]     // residente: tampoco
    [InlineData("SNN", "NSN", true)]
    [InlineData("SSN", "   ", true)]     // ficha en blanco: no se rechaza
    [InlineData("SSN", "N  ", true)]
    [InlineData("  N", "NNN", false)]    // sin marcar en el torneo: se admite, menos lo que diga «N»
    public async Task La_nacionalidad_se_mira_segun_lo_que_admite_el_torneo(string admite, string origen, bool entra)
    {
        var f = new Falso { Admite = admite, Origen = origen };
        var r = await Caso(f).InscribirAsync(31400, Pareja(Ana()), default);
        if (entra)
        {
            Assert.Equal(EstadoAltaInscripcion.Creada, r.Estado);
            Assert.Single(f.Guardadas);
        }
        else
        {
            Assert.Equal(EstadoAltaInscripcion.DatosIncorrectos, r.Estado);
            Assert.Contains("Jugador/a 2: no cumple las restricciones de nacionalidad del torneo", r.Mensaje, StringComparison.Ordinal);
            Assert.Empty(f.Guardadas);
        }
    }

    [Theory]
    [InlineData("12345678z")]
    [InlineData(" 12 345 678 Z ")]
    [InlineData("0012345678Z")]
    public async Task El_DNI_vale_en_minusculas_con_espacios_y_con_ceros_delante(string dni)
    {
        var f = new Falso();
        var r = await Caso(f).InscribirAsync(31400, Pareja(Ana(dni)), default);
        Assert.Equal(EstadoAltaInscripcion.Creada, r.Estado);
        Assert.Single(f.Guardadas);
    }

    [Fact]
    public async Task El_email_de_los_dos_es_obligatorio_y_el_movil_no()
    {
        var f = new Falso();
        var m = new Falso { Modalidad = "MENORES" };
        foreach (var (falso, pareja, n) in new[]
        {
            (f, Pareja(Ana() with { Email = null }), 1), (f, Pareja(j2: Bea with { Email = "  " }), 2),
            (m, Menores(Ivan) with { Jugador1 = Hugo with { Email = null } }, 1), (m, Menores(Ivan with { Email = null }), 2),
        })
        {
            var mal = await Caso(falso).InscribirAsync(31400, pareja, default);
            Assert.StartsWith($"Escribe el email del jugador/a {n}", mal.Mensaje, StringComparison.Ordinal);
            Assert.Empty(falso.Guardadas);
        }

        var r = await Caso(f).InscribirAsync(31400, Pareja(Ana() with { Movil = null }, Bea), default);
        Assert.Equal(EstadoAltaInscripcion.Creada, r.Estado);
        Assert.Equal("bea@ejemplo.test", Assert.Single(f.Guardadas).Jugador2!.Email);
    }

    [Fact]
    public async Task Los_avisos_de_la_licencia_dicen_el_anio_del_torneo_no_el_de_hoy()
    {
        var caso = Caso(new Falso { Anio = 2027 });   // hoy es diciembre de 2026
        Assert.Equal(2027, (await caso.NombreAsync(31400, 9999, false, default))!.Anio);
        Assert.Contains("jugador/a de 2027 en la FEP", (await caso.InscribirAsync(31400, Pareja(j2: Bea with { Licencia = 9999 }), default)).Mensaje, StringComparison.Ordinal);
        Assert.Contains("renovada para 2027", (await caso.InscribirAsync(31400, Pareja() with { LicenciaCoach = 1001 }, default)).Mensaje, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dice_de_quien_es_una_licencia_mientras_la_inscripcion_esta_abierta()
    {
        var caso = Caso(new Falso());
        Assert.Equal(new NombreLicenciaDto(true, "ANA PRUEBA UNO"), await caso.NombreAsync(31400, 1001, false, default));
        Assert.Equal(new NombreLicenciaDto(false, null, Anio: 2026), await caso.NombreAsync(31400, 9999, false, default));
        Assert.Equal(new NombreLicenciaDto(true, "TINA PRUEBA"), await caso.NombreAsync(31400, 777, true, default));
        Assert.Equal(new NombreLicenciaDto(true, null), await caso.NombreAsync(31400, 778, true, default));    // no está en el registro
        Assert.Equal(new NombreLicenciaDto(false, null, Anio: 2026), await caso.NombreAsync(31400, 1001, true, default));  // no es de técnico

        Assert.Equal("LUCA", (await Caso(new Falso { Modalidad = "MENORES" }).NombreAsync(31400, 2005, false, default))!.Nombre);
        // El género, solo en veteranos: decide las categorías que se ofrecen.
        Assert.Equal(new NombreLicenciaDto(true, "CAR PRUEBA", "F"), await Caso(new Falso { Modalidad = "VETERANOS" }).NombreAsync(31400, 1003, false, default));
        Assert.Null((await Caso(new Falso { Modalidad = "MENORES" }).NombreAsync(31400, 2005, false, default))!.Genero);
        Assert.Null(await caso.NombreAsync(1, 1001, false, default));
        Assert.Null(await Caso(new Falso(), ahora: new DateTimeOffset(2026, 12, 20, 14, 0, 0, TimeSpan.FromHours(1))).NombreAsync(31400, 1001, false, default));
    }

    [Fact]
    public async Task Comprueba_lo_que_comprobaba_el_ASP_y_algo_mas()
    {
        var f = new Falso();
        async Task<string?> Error(InscribirParejaDto p, Falso? otro = null) => (await Caso(otro ?? f).InscribirAsync(31400, p, default)).Mensaje;

        Assert.Contains("no encontramos su licencia de jugador/a de 2026", await Error(Pareja(j2: Bea with { Licencia = 9999 })), StringComparison.Ordinal);
        Assert.Contains("incidencia en la renovación de su licencia de 2026", await Error(Pareja(j2: new(1004, "22222222J", new DateOnly(1993, 3, 3), null, "otro@ejemplo.test"))), StringComparison.Ordinal);
        Assert.Contains("misma licencia", await Error(Pareja(j2: Ana())), StringComparison.Ordinal);
        Assert.Contains("no es de un técnico", await Error(Pareja(coach: 123)), StringComparison.Ordinal);
        Assert.Contains("Jugador/a 2: su año de nacimiento", await Error(Pareja(j2: new(1005, "33333333P", new DateOnly(2012, 4, 4), null, "otro@ejemplo.test"))), StringComparison.Ordinal);

        var ya = new Falso();
        ya.YaInscritos.Add(1002);
        Assert.Contains("Jugador/a 2: ya está inscrito/a en este torneo. Si es por un cambio de pareja, elimina antes", await Error(Pareja(), ya), StringComparison.Ordinal);
        ya.YaInscritos.Add(1001);   // los dos: cómo se elimina, una sola vez
        var losDos = await Error(Pareja(), ya);
        Assert.StartsWith("Jugador/a 1: ya está inscrito/a en este torneo. Jugador/a 2: ya está inscrito/a en este torneo. Si es", losDos, StringComparison.Ordinal);
        Assert.Contains("«Eliminar o modificar»", losDos, StringComparison.Ordinal);

        // Restricción de comunidad del club: Bea es de un club de otra comunidad.
        Assert.Contains("Jugador/a 2: el club de su licencia no es de la comunidad autónoma que admite el torneo (Madrid). Si ese dato", await Error(Pareja(), new Falso { ClubAutonomia = 13 }), StringComparison.Ordinal);
        Assert.Empty(f.Guardadas);
    }

    [Fact]
    public async Task El_formulario_dice_de_que_comunidad_o_provincia_hay_que_ser_solo_en_la_categoria_que_lo_pide()
    {
        var cuotas = (await Caso(new Falso { ClubAutonomia = 13, ResidenciaProvincia = 27 }).FormularioAsync(31400, default))!.Cuotas;
        Assert.Equal([("Madrid", "Lugo"), (null, null)], cuotas.Select(c => (c.ComunidadClub, c.ProvinciaResidencia)));
        Assert.All(cuotas, c => Assert.Null(c.ComunidadResidencia));
        Assert.All((await Caso(new Falso()).FormularioAsync(31400, default))!.Cuotas, c => Assert.Null(c.ComunidadClub));
    }

    [Theory]
    [InlineData("ABSOLUTO", 1001, 1)]
    [InlineData("ABSOLUTO", 1002, 2)]
    [InlineData("VETERANOS", 1002, 2)]
    public async Task Con_una_inhabilitacion_nacional_no_se_inscribe(string modalidad, int licencia, int jugador)
    {
        var f = new Falso { Modalidad = modalidad, InhabilitadoNacional = licencia };
        var r = await Caso(f).InscribirAsync(31400, Pareja() with { Categoria = "cat35", AceptaReubicacion = true }, default);
        Assert.Equal($"Jugador/a {jugador}: tiene una incidencia en un torneo anterior. Ponte en contacto con tu federación para aclararlo.", r.Mensaje);
        Assert.Empty(f.Guardadas);
    }

    [Fact]
    public async Task Con_la_comunidad_o_la_provincia_de_residencia_restringida_dice_cual_se_admite_y_como_corregirla()
    {
        const string corregir = " Si ese dato no es correcto, pide a la federación autonómica que lo corrija y después vuelve a mandar este formulario, antes del cierre de la inscripción.";
        var f = new Falso { ResidenciaAutonomia = 12 };   // los dos viven en la 13
        var r = await Caso(f).InscribirAsync(31400, Pareja(), default);
        Assert.Equal(EstadoAltaInscripcion.DatosIncorrectos, r.Estado);
        Assert.Equal("Jugador/a 1: su comunidad autónoma de residencia no es la que admite el torneo (Galicia). "
            + "Jugador/a 2: su comunidad autónoma de residencia no es la que admite el torneo (Galicia)." + corregir, r.Mensaje);
        Assert.Empty(f.Guardadas);

        var provincia = await Caso(new Falso { ResidenciaProvincia = 27 }).InscribirAsync(31400, Pareja(), default);
        Assert.Contains("su provincia de residencia no es la que admite el torneo (Lugo).", provincia.Mensaje, StringComparison.Ordinal);

        var bien = new Falso { ResidenciaAutonomia = 13, ResidenciaProvincia = 28 };
        await Caso(bien).InscribirAsync(31400, Pareja(), default);
        Assert.Single(bien.Guardadas);
    }

    [Fact]
    public async Task Una_pareja_mixta_va_a_la_categoria_mixta_con_su_cuota()
    {
        var f = new Falso();
        var r = await Caso(f).InscribirAsync(31400, Pareja(j2: new(1003, "11111111H", new DateOnly(1991, 2, 2), null, "otro@ejemplo.test")), default);
        Assert.Equal(EstadoAltaInscripcion.Creada, r.Estado);
        Assert.Equal("X", f.Guardadas[0].Genero);
        Assert.Equal(40m, r.Valor!.Importe);
    }

    [Fact]
    public async Task En_veteranos_el_formulario_da_las_categorias_visibles_con_sus_anios()
    {
        var dto = await Caso(new Falso { Modalidad = "VETERANOS", Solo = "S" }).FormularioAsync(31400, default);
        Assert.True(dto!.Abierta);
        Assert.True(dto.Veteranos);
        Assert.False(dto.SoloUnJugador);   // en veteranos siempre es una pareja
        Assert.Equal([("Cat35", "M"), ("Cat35", "X"), ("Cat40", "M")], dto.Cuotas.Select(c => (c.Categoria!, c.Genero)));
        Assert.Equal(1992, dto.Cuotas[0].AnioMax);
        Assert.Equal("Categoría +40 años masculina", dto.Cuotas[2].Nombre);
    }

    [Theory]
    [InlineData(true, "S")]
    [InlineData(false, "N")]
    public async Task En_veteranos_se_guarda_la_categoria_elegida_y_la_reubicacion(bool acepta, string guardado)
    {
        // Bea nació en 1992: en +35 de 2027 cabe (el formulario antiguo no dejaba elegir ese año).
        var f = new Falso { Modalidad = "VETERANOS" };
        var r = await Caso(f).InscribirAsync(31400, Pareja() with { Categoria = "cat35", AceptaReubicacion = acepta }, default);
        Assert.Equal(EstadoAltaInscripcion.Creada, r.Estado);
        Assert.Equal(("Cat35", "M", guardado), (f.Guardadas[0].Categoria, f.Guardadas[0].Genero, f.Guardadas[0].Reubicar));
        Assert.Equal("Categoría +35 años masculina", r.Valor!.Categoria);
        Assert.Equal(46m, r.Valor.Importe);
    }

    [Fact]
    public async Task En_veteranos_faltan_datos_o_no_se_cabe_en_la_categoria()
    {
        var f = new Falso { Modalidad = "VETERANOS" };
        async Task<string?> Error(InscribirParejaDto p) => (await Caso(f).InscribirAsync(31400, p, default)).Mensaje;
        var carlos = new JugadorAltaDto(1003, "11111111H", new DateOnly(1991, 2, 2), null, "otro@ejemplo.test");

        Assert.Contains("Elige la categoría", await Error(Pareja() with { AceptaReubicacion = true }), StringComparison.Ordinal);
        Assert.Contains("Elige la categoría", await Error(Pareja() with { Categoria = "Cat60", AceptaReubicacion = true }), StringComparison.Ordinal);   // no visible
        Assert.Contains("os cambiemos de categoría", await Error(Pareja() with { Categoria = "Cat35" }), StringComparison.Ordinal);
        Assert.Contains("Jugador/a 2: su año de nacimiento", await Error(Pareja() with { Categoria = "Cat40", AceptaReubicacion = true }), StringComparison.Ordinal);
        Assert.Contains("no tiene categoría +40 años mixta", await Error(Pareja(j2: carlos) with { Categoria = "Cat40", AceptaReubicacion = true }), StringComparison.Ordinal);
        Assert.Empty(f.Guardadas);
    }

    private static JugadorAltaDto Menor(int licencia, DateOnly nac) => new(licencia, null, nac, null, "tutor@ejemplo.test");

    private static readonly JugadorAltaDto Hugo = Menor(2001, new(2015, 3, 1)), Ivan = Menor(2002, new(2014, 6, 2)), Julia = Menor(2003, new(2015, 7, 3));

    private static InscribirParejaDto Menores(JugadorAltaDto j2, string? categoria = "alevin") => new(Hugo, j2, null, null, true, categoria);

    [Fact]
    public async Task En_menores_el_formulario_da_las_categorias_visibles_de_mayores_a_pequenos()
    {
        var dto = await Caso(new Falso { Modalidad = "MENORES", Solo = "S" }).FormularioAsync(31400, default);
        Assert.True(dto!.Abierta);
        Assert.Equal((true, false, false), (dto.Menores, dto.Veteranos, dto.SoloUnJugador));
        Assert.Equal([("INFANTIL", "M"), ("ALEVIN", "M"), ("ALEVIN", "F")], dto.Cuotas.Select(c => (c.Categoria!, c.Genero)));
        Assert.Equal((2014, 2024), (dto.Cuotas[1].AnioMin, dto.Cuotas[1].AnioMax));
    }

    [Fact]
    public async Task En_menores_se_inscriben_sin_DNI_ni_reubicacion_en_la_categoria_elegida()
    {
        var f = new Falso { Modalidad = "MENORES" };
        var r = await Caso(f).InscribirAsync(31400, Menores(Ivan), default);
        Assert.Equal(EstadoAltaInscripcion.Creada, r.Estado);
        var g = Assert.Single(f.Guardadas);
        Assert.Equal(("ALEVIN", "M", null, 19m), (g.Categoria, g.Genero, g.Reubicar, g.CuotaMenores));
        Assert.Equal(38m, r.Valor!.Importe);   // las dos cuotas juntas
        Assert.Equal(["ALEVIN", "ALEVIN"], f.CategoriasMiradas);   // puede jugar otra categoría
        Assert.Empty(f.MenoresAnotados);   // hasta que paguen, ni coach ni Busco pareja

        await Caso(f).InscribirAsync(31400, Menores(Ivan, "INFANTIL"), default);
        Assert.Equal([null, null], f.CategoriasMiradas[2..]);   // DosCategorias N: ninguna otra del torneo
    }

    [Fact]
    public async Task En_menores_chico_y_chica_solo_si_hay_categoria_mixta()
    {
        var sin = await Caso(new Falso { Modalidad = "MENORES" }).InscribirAsync(31400, Menores(Julia), default);
        Assert.Equal("Este torneo no tiene categoría alevín mixta.", sin.Mensaje);

        var f = new Falso { Modalidad = "MENORES", Mixta = "S" };
        var con = await Caso(f).InscribirAsync(31400, Menores(Julia), default);
        Assert.Equal(("X", 36m), (f.Guardadas[0].Genero, con.Valor!.Importe));
    }

    [Fact]
    public async Task En_menores_comprueba_lo_que_comprobaba_la_web_del_circuito()
    {
        var f = new Falso { Modalidad = "MENORES", InhabilitadoNacional = 2005 };
        async Task<string?> Error(InscribirParejaDto p, Falso? otro = null) => (await Caso(otro ?? f).InscribirAsync(31400, p, default)).Mensaje;

        Assert.Contains("Elige la categoría", await Error(Menores(Ivan, null)), StringComparison.Ordinal);
        Assert.Contains("Elige la categoría", await Error(Menores(Ivan, "JUNIOR")), StringComparison.Ordinal);   // no visible
        Assert.Contains("la fecha de nacimiento no coincide", await Error(Menores(Ivan with { FechaNacimiento = new(2014, 6, 3) })), StringComparison.Ordinal);
        Assert.Contains("Jugador/a 2: no tiene nacionalidad española y le falta la autorización", await Error(Menores(Menor(2004, new(2014, 8, 4)))), StringComparison.Ordinal);
        Assert.Contains("Jugador/a 2: tiene una incidencia", await Error(Menores(Menor(2005, new(2014, 9, 5)))), StringComparison.Ordinal);
        Assert.Contains("Jugador/a 2: su año de nacimiento", await Error(Menores(new(1005, null, new(2012, 4, 4), null, "otro@ejemplo.test"))), StringComparison.Ordinal);

        var ya = new Falso { Modalidad = "MENORES" };
        ya.YaInscritos.Add(2002);
        Assert.Contains("Jugador/a 2: ya está inscrito", await Error(Menores(Ivan), ya), StringComparison.Ordinal);
        Assert.Empty(f.Guardadas);

        // Autorizado por la FEP y sin inhabilitar, sí.
        Assert.Null(await Error(Menores(Menor(2005, new(2014, 9, 5))), new Falso { Modalidad = "MENORES" }));
    }

    [Theory]
    [InlineData("MENORES", 1)]
    [InlineData("ABSOLUTO", 0)]
    public async Task Al_pagar_solo_en_menores_se_anotan_el_coach_y_Busco_pareja_una_vez(string modalidad, int veces)
    {
        var f = new Falso { Modalidad = modalidad };
        await Caso(f).ConfirmarPagoAsync(Respuesta(), default);
        await Caso(f).ConfirmarPagoAsync(Respuesta(), default);   // la notificación y la vuelta
        Assert.Equal(veces, f.MenoresAnotados.Count);
        Assert.Equal(veces == 1, Assert.Single(f.Correos).Texto.Contains("tutor/a legal", StringComparison.Ordinal));
    }

    /// <summary>Un TyC Premium: 61 y 60 son la misma pareja, 62 tiene que llamar, 63 se acaba de pagar y 64 no tiene cuota.</summary>
    private static Falso Premium(string modalidad = "MENORES", DateTime? fin = null)
    {
        var f = new Falso { Modalidad = modalidad, Fin = fin ?? new(2026, 12, 20, 14, 0, 0) };
        f.Pendientes.AddRange([
            new(64, "F", "JUNIOR", null, false, [2009, 2010], ["Uno", "Dos"]),
            new(63, "M", "ALEVIN", "", false, [2007, 2008], ["Uno", "Dos"]),
            new(62, "M", "INFANTIL", "MADRILEÑA", true, [2005, 2006], ["Uno", "Dos"]),
            new(61, "M", "ALEVIN ", "TYC", false, [2001, 2002], ["Hugo Menor", "Ivan Menor"]),
            new(60, "m", "alevin", "TYC", false, [2002, 2001], ["Ivan Menor", "Hugo Menor"])]);
        return f;
    }

    [Fact]
    public async Task Las_parejas_pendientes_de_menores_salen_una_vez_con_su_importe()
    {
        var lista = await Caso(Premium()).PendientesAsync(31400, default);
        Assert.Equal([64, 63, 62, 61], lista!.Select(p => p.IdInscripcion));
        var hugo = lista![3];
        Assert.Equal(("Alevín masculina", "TYC", 38m, false), (hugo.Categoria, hugo.Plaza, hugo.Importe, hugo.Llamar));
        Assert.True(lista[2].Llamar);

        Assert.Empty((await Caso(Premium("ABSOLUTO")).PendientesAsync(31400, default))!);
        Assert.Empty((await Caso(Premium(fin: new(2025, 1, 1))).PendientesAsync(31400, default))!);   // cerrada
        Assert.Null(await Caso(Premium()).PendientesAsync(1, default));
    }

    [Fact]
    public async Task Una_pareja_pendiente_se_paga_con_la_cuota_de_su_categoria()
    {
        var f = Premium();
        var r = await Caso(f).PagarPendienteAsync(31400, 61, default);

        Assert.Equal(EstadoAltaInscripcion.Creada, r.Estado);
        Assert.Equal((61, "Alevín masculina", 38m), (r.Valor!.IdInscripcion, r.Valor.Categoria, r.Valor.Importe));
        Assert.Equal((61, 19m), Assert.Single(f.Preparadas));
        Assert.Contains("\"DS_MERCHANT_AMOUNT\":\"3800\"", System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(r.Valor!.Pago!.Parametros)), StringComparison.Ordinal);
        Assert.Empty(f.Guardadas);
    }

    [Theory]
    [InlineData(62, EstadoAltaInscripcion.NoDisponible, "llamar")]   // la FEP pide que llamen
    [InlineData(64, EstadoAltaInscripcion.NoDisponible, "llamar")]   // sin cuota en su categoría
    [InlineData(63, EstadoAltaInscripcion.NoExiste, null)]           // se ha pagado mientras tanto
    [InlineData(99, EstadoAltaInscripcion.NoExiste, null)]           // no está entre las pendientes
    public async Task Lo_que_no_se_paga_por_la_web(int id, EstadoAltaInscripcion estado, string? motivo)
    {
        var r = await Caso(Premium()).PagarPendienteAsync(31400, id, default);
        Assert.Equal((estado, motivo), (r.Estado, r.Motivo));
        Assert.Null(r.Valor);
    }

    [Fact]
    public async Task Con_la_inscripcion_cerrada_o_fuera_de_menores_no_se_paga_una_pendiente()
    {
        var cerrada = Premium(fin: new(2025, 1, 1));
        Assert.Equal("cerrada", (await Caso(cerrada).PagarPendienteAsync(31400, 61, default)).Motivo);
        var absoluto = Premium("ABSOLUTO");
        Assert.Equal(EstadoAltaInscripcion.NoExiste, (await Caso(absoluto).PagarPendienteAsync(31400, 61, default)).Estado);
        Assert.Empty(cerrada.Preparadas);
        Assert.Empty(absoluto.Preparadas);
    }

    [Fact]
    public async Task En_menores_un_pago_rechazado_no_anota_nada()
    {
        var f = new Falso { Modalidad = "MENORES" };
        await Caso(f).ConfirmarPagoAsync(Respuesta("0190"), default);
        Assert.Empty(f.MenoresAnotados);
    }

    [Fact]
    public async Task En_un_torneo_absoluto_no_se_guarda_reubicacion()
    {
        var f = new Falso();
        await Caso(f).InscribirAsync(31400, Pareja() with { Categoria = "Cat40", AceptaReubicacion = true }, default);
        Assert.Equal(("ABSOLUTO", null), (f.Guardadas[0].Categoria, f.Guardadas[0].Reubicar));
    }

    [Theory]
    [InlineData("&#128226;CANCELADO  &#10060; CIRCUITO DE VETERANOS 3")]
    [InlineData("TYC 1 (cancelado)")]
    [InlineData("Copa Cancelada")]
    public async Task En_un_torneo_cancelado_no_se_inscribe_aunque_el_plazo_siga_abierto(string nombre)
    {
        var f = new Falso { Nombre = nombre };
        var formulario = await Caso(f).FormularioAsync(31400, default);
        Assert.Equal((false, "cancelado"), (formulario!.Abierta, formulario.Motivo));
        var r = await Caso(f).InscribirAsync(31400, Pareja(), default);
        Assert.Equal((EstadoAltaInscripcion.NoDisponible, "cancelado"), (r.Estado, r.Motivo));
        Assert.Contains("se ha cancelado", r.Mensaje, StringComparison.Ordinal);
        Assert.Empty(f.Guardadas);
    }

    [Fact]
    public async Task Fuera_de_plazo_o_sin_pasarela_no_se_guarda_nada()
    {
        var f = new Falso();
        var cerrada = await Caso(f, ahora: new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.FromHours(1))).InscribirAsync(31400, Pareja(), default);
        Assert.Equal((EstadoAltaInscripcion.NoDisponible, "cerrada"), (cerrada.Estado, cerrada.Motivo));
        var sinPago = await Caso(f, configurado: false).InscribirAsync(31400, Pareja(), default);
        Assert.Equal((EstadoAltaInscripcion.NoDisponible, "sin-pago"), (sinPago.Estado, sinPago.Motivo));
        Assert.Empty(f.Guardadas);
    }

    [Fact]
    public async Task Un_pago_autorizado_con_la_firma_del_comercio_da_de_alta_la_inscripcion_y_manda_el_resguardo_una_vez()
    {
        var f = new Falso();
        var caso = Caso(f);
        var r = await caso.ConfirmarPagoAsync(Respuesta(), default);

        Assert.Equal(EstadoPagoInscripcion.Valida, r.Estado);
        Assert.True(r.Valor!.Pagada);
        Assert.Equal("31400-5001-1234", r.Valor.Codigo);
        Assert.Equal(50m, r.Valor.Importe);
        var correo = Assert.Single(f.Correos);
        Assert.Equal("ana@ejemplo.test", correo.Para);
        Assert.Equal("bea@ejemplo.test", correo.Copia);
        Assert.Contains("31400-5001-1234", correo.Texto, StringComparison.Ordinal);
        Assert.Contains("https://web.ejemplo.test/eliminar-inscripcion?pareja=5001", correo.Texto, StringComparison.Ordinal);

        // La notificación y la vuelta llegan las dos: el resguardo sale una vez.
        var otra = await caso.ConfirmarPagoAsync(Respuesta(), default);
        Assert.True(otra.Valor!.Pagada);
        Assert.Single(f.Correos);
    }

    [Fact]
    public async Task Sin_firma_valida_con_otro_importe_o_denegado_no_se_da_por_pagada()
    {
        var f = new Falso();
        var caso = Caso(f);

        Assert.Equal(EstadoPagoInscripcion.FirmaIncorrecta, (await caso.ConfirmarPagoAsync(Respuesta(clave: "YWJjZGVmZ2hpamtsbW5vcHFyc3R1dnd4"), default)).Estado);
        Assert.Equal(EstadoPagoInscripcion.FirmaIncorrecta, (await caso.ConfirmarPagoAsync(new(null, null, null), default)).Estado);
        Assert.Equal(EstadoPagoInscripcion.NoExiste, (await caso.ConfirmarPagoAsync(Respuesta(pedido: "0043"), default)).Estado);

        var otroImporte = await caso.ConfirmarPagoAsync(Respuesta(importe: "100"), default);
        Assert.False(otroImporte.Valor!.Pagada);
        Assert.Null(otroImporte.Valor.Codigo);
        Assert.True(otroImporte.Valor.CobradaSinContar);   // el banco sí ha cobrado: no se puede decir que no

        var denegado = await caso.ConfirmarPagoAsync(Respuesta(respuesta: "0190"), default);
        Assert.False(denegado.Valor!.Pagada);
        Assert.False(denegado.Valor.CobradaSinContar);
        Assert.False(denegado.Valor.PorPagar);   // se vuelve a rellenar el formulario
        Assert.Equal(["IMPORTE", "0190"], f.Rechazos);
        Assert.False(f.Pagada);
        Assert.Empty(f.Correos);
    }

    [Fact]
    public void La_ficha_lleva_al_formulario_nuevo_solo_en_los_torneos_de_Camp_Parejas_y_con_pasarela()
    {
        Assert.True(AltaInscripcionPareja.SeInscribeAqui(Pago(), 0, "PAREJAS", "ABSOLUTO", null, "N"));
        Assert.True(AltaInscripcionPareja.SeInscribeAqui(Pago(), 0, "PAREJAS", "absoluto ", "", null));
        Assert.True(AltaInscripcionPareja.SeInscribeAqui(Pago(), 0, "PAREJAS", "VETERANOS", "", null));   // Camp_Parejas_Veteranos.asp
        Assert.True(AltaInscripcionPareja.ConCuota("VETERANOS", "Cat40", 23m));
        Assert.False(AltaInscripcionPareja.ConCuota("VETERANOS", "Cat40", null));
        Assert.False(AltaInscripcionPareja.ConCuota("ABSOLUTO", "Cat40", 23m));
        Assert.False(AltaInscripcionPareja.SeInscribeAqui(Pago(false), 0, "PAREJAS", "ABSOLUTO", null, "N"));
        Assert.False(AltaInscripcionPareja.SeInscribeAqui(Pago(), 13, "PAREJAS", "ABSOLUTO", null, "N"));
        Assert.False(AltaInscripcionPareja.SeInscribeAqui(Pago(), 0, "EQUIPOS", "ABSOLUTO", null, "N"));
        Assert.True(AltaInscripcionPareja.SeInscribeAqui(Pago(), 0, "PAREJAS", "MENORES", null, "N"));   // web del circuito de menores
        Assert.False(AltaInscripcionPareja.SeInscribeAqui(Pago(), 0, "EQUIPOS", "MENORES", null, "N"));
        Assert.True(AltaInscripcionPareja.ConCuota("MENORES", "ALEVIN", 19m));
        Assert.True(AltaInscripcionPareja.SeInscribeAqui(Pago(), 0, "PAREJAS", "ABSOLUTO", "SILLA", "N"));   // Camp_Silla.asp
        Assert.True(AltaInscripcionPareja.ConCuota("ABSOLUTO", "ABSOLUTO", 0m, "SILLA"));
        Assert.True(AltaInscripcionPareja.ConCuota("ABSOLUTO", "ABSOLUTO", null, "SILLA"));
        Assert.True(AltaInscripcionPareja.SeInscribeAqui(Pago(false), 0, "PAREJAS", "ABSOLUTO", "SILLA", "N"));   // no se cobra: sin pasarela también
        Assert.False(AltaInscripcionPareja.ConCuota("ABSOLUTO", "ABSOLUTO", null, null));
        Assert.False(AltaInscripcionPareja.SeInscribeAqui(Pago(), 0, "PAREJAS", "ABSOLUTO", "INCLUSIVO", "N"));
        Assert.False(AltaInscripcionPareja.SeInscribeAqui(Pago(), 0, "PAREJAS", "ABSOLUTO", null, "S"));
    }

    private static InscribirParejaDto Silla(int? c1 = 2, int? c2 = 4) =>
        Pareja(Ana() with { ClasificacionFuncional = c1 }, Bea with { ClasificacionFuncional = c2 });

    /// <summary>Como Camp_Silla_intro.asp: con cuota, sin ella o sin escribir, no se cobra en la web.</summary>
    [Theory]
    [InlineData(25, true)]
    [InlineData(25, false)]
    [InlineData(0, true)]
    [InlineData(null, true)]
    public async Task En_silla_no_se_cobra_y_va_a_la_mixta_con_su_clasificacion(int? cuota, bool pasarela)
    {
        var f = new Falso { Circuito = "SILLA", CuotaSilla = cuota };
        var dto = await Caso(f, pasarela).FormularioAsync(31400, default);
        Assert.Equal((true, true, "X"), (dto!.Abierta, dto.Silla, Assert.Single(dto.Cuotas).Genero));
        Assert.Equal("ANA PRUEBA UNO", (await Caso(f, pasarela).NombreAsync(31400, 1001, false, default))!.Nombre);

        var r = await Caso(f, pasarela).InscribirAsync(31400, Silla(), default);
        Assert.Equal(EstadoAltaInscripcion.Creada, r.Estado);
        Assert.Equal((0m, true), (r.Valor!.Importe, r.Valor.Pago is null));
        var g = Assert.Single(f.SinPago);   // aunque los dos sean del mismo género, va a la mixta
        Assert.Equal(("X", 2, 4), (g.Genero, g.Jugador1.ClasificacionFuncional, g.Jugador2!.ClasificacionFuncional));
        Assert.Empty(f.Guardadas);
        Assert.Single(f.Correos);
        Assert.Equal([null, null], f.CategoriasMiradas);   // se mira en todo el torneo
    }

    [Fact]
    public async Task En_silla_queda_hecha_al_momento_y_se_manda_el_resguardo()
    {
        var f = new Falso { Circuito = "SILLA", CuotaSilla = 25m };
        var r = await Caso(f).InscribirAsync(31400, Silla(), default);
        Assert.Equal(EstadoAltaInscripcion.Creada, r.Estado);
        Assert.Null(r.Valor!.Pago);
        Assert.Single(f.SinPago);
        Assert.Empty(f.Guardadas);
        var correo = Assert.Single(f.Correos);
        SinCodigo(correo.Texto);
        Assert.DoesNotContain("Importe", correo.Texto, StringComparison.Ordinal);

        // Dos envíos a la vez: el segundo no entra ni manda otro correo.
        var doble = new Falso { Circuito = "SILLA", CuotaSilla = 0m, SeAdelanta = true };
        Assert.Contains("ya está inscrito", (await Caso(doble).InscribirAsync(31400, Silla(), default)).Mensaje, StringComparison.Ordinal);
        Assert.Empty(doble.Correos);
    }

    [Fact]
    public async Task En_silla_comprueba_clasificacion_DNI_repetidos_y_sanciones()
    {
        async Task<string?> Error(InscribirParejaDto p, Falso f)
        {
            var r = await Caso(f).InscribirAsync(31400, p, default);
            Assert.Empty(f.SinPago);
            return r.Mensaje;
        }

        Falso Nuevo(int sancionado = 0) => new() { Circuito = "SILLA", CuotaSilla = 0m, InhabilitadoNacional = sancionado };
        Assert.Contains("clasificación funcional del jugador/a 2", await Error(Silla(c2: null), Nuevo()), StringComparison.Ordinal);
        Assert.Contains("clasificación funcional del jugador/a 1", await Error(Silla(c1: 5), Nuevo()), StringComparison.Ordinal);
        Assert.Contains("licencia de silla", await Error(Silla() with { Jugador2 = Bea with { Licencia = 9999, ClasificacionFuncional = 1 } }, Nuevo()), StringComparison.Ordinal);
        Assert.Contains("el DNI no coincide", await Error(Silla() with { Jugador1 = Ana("99999999R") with { ClasificacionFuncional = 1 } }, Nuevo()), StringComparison.Ordinal);
        Assert.Contains("incidencia", await Error(Silla(), Nuevo(1002)), StringComparison.Ordinal);
        var ya = Nuevo();
        ya.YaInscritos.Add(1001);
        var repetido = await Error(Silla(), ya);
        Assert.Contains("Jugador/a 1: ya está inscrito", repetido, StringComparison.Ordinal);
        Assert.Contains("llama antes a la FEP (91 510 34 00)", repetido, StringComparison.Ordinal);   // sin código
        Assert.DoesNotContain("código", repetido, StringComparison.Ordinal);

    }

    /// <summary>El código es solo de los torneos que se pagan: sin él, se firma con licencia y clave y se elimina llamando.</summary>
    private static void SinCodigo(string correo)
    {
        Assert.DoesNotContain("ódigo", correo, StringComparison.Ordinal);
        Assert.DoesNotContain("31400-5002-", correo, StringComparison.Ordinal);
        Assert.DoesNotContain("eliminar-inscripcion", correo, StringComparison.Ordinal);
        Assert.Contains("llama a la federación: 91 510 34 00", correo, StringComparison.Ordinal);
        Assert.Contains("su número de licencia y su clave personal", correo, StringComparison.Ordinal);
    }

    /// <summary>Torneo de 0 €: el mismo formulario y, sin pasar por el banco (el ASP mandaba a pagar 0 €), queda hecha.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Con_cuota_0_queda_hecha_sin_pago_aunque_no_haya_pasarela(bool pasarela)
    {
        var f = new Falso { SinCuota = true, Cuota = 0m };
        var dto = await Caso(f, pasarela).FormularioAsync(31400, default);
        Assert.Equal((true, false), (dto!.Abierta, dto.Silla));
        Assert.All(dto.Cuotas, c => Assert.Equal(0m, c.Cuota));

        var r = await Caso(f, pasarela).InscribirAsync(31400, Pareja(Ana(), Bea), default);
        Assert.Equal(EstadoAltaInscripcion.Creada, r.Estado);
        Assert.Equal((0m, true), (r.Valor!.Importe, r.Valor.Pago is null));
        Assert.Null(Assert.Single(f.SinPago).Jugador1.ClasificacionFuncional);
        Assert.Empty(f.Guardadas);
        SinCodigo(Assert.Single(f.Correos).Texto);
        Assert.Equal((f.SinPago[0].Genero, null), Assert.Single(f.Repetidos));   // se puede jugar también en la otra categoría
        Assert.True(r.Valor.Resguardo);

        // Si el correo falla, la inscripción queda hecha y se dice que no ha salido el resguardo.
        var falla = await Caso(new Falso { SinCuota = true, Cuota = 0m, FallaCorreo = true }, pasarela).InscribirAsync(31400, Pareja(Ana(), Bea), default);
        Assert.Equal((EstadoAltaInscripcion.Creada, false), (falla.Estado, falla.Valor!.Resguardo));

        var sinEmail = (await Caso(new Falso { SinCuota = true, Cuota = 0m }, pasarela).InscribirAsync(31400, Pareja(Ana() with { Email = null }, Bea), default)).Mensaje;
        Assert.Contains("Escribe el email del jugador/a 1", sinEmail, StringComparison.Ordinal);
        Assert.DoesNotContain("código", sinEmail, StringComparison.Ordinal);
    }

    /// <summary>La cuota sin escribir no es 0 €: no se sabe si se cobra, así que no se abre aquí.</summary>
    [Fact]
    public async Task Con_la_cuota_sin_escribir_no_se_inscribe_aqui()
    {
        var f = new Falso { SinCuota = true };
        Assert.Equal("web-actual", (await Caso(f).FormularioAsync(31400, default))!.Motivo);
        Assert.Equal("web-actual", (await Caso(f).InscribirAsync(31400, Pareja(Ana(), Bea), default)).Motivo);
        Assert.Empty(f.SinPago);
        Assert.Empty(f.Guardadas);
        Assert.True(AltaInscripcionPareja.ConCuota("ABSOLUTO", "ABSOLUTO", 0m));
        Assert.False(AltaInscripcionPareja.ConCuota("ABSOLUTO", "ABSOLUTO", null));
        Assert.True(AltaInscripcionPareja.SeInscribeAqui(Pago(false), 0, "PAREJAS", "ABSOLUTO", null, "N", cobra: false));
        Assert.False(AltaInscripcionPareja.SeInscribeAqui(Pago(false), 0, "PAREJAS", "ABSOLUTO", "INCLUSIVO", "N", cobra: false));
    }

    /// <summary>Copa por parejas, con dos federaciones con clave (inventada).</summary>
    private sealed class Copa : ICopaParejasRepository
    {
        public PendienteCopaFila? Pendiente { get; init; } = new(5001, "M", "ABSOLUTO", [1001, 1002], ["Ana Prueba Uno", "Bea Prueba Dos"], false, false);
        public int Preparados { get; private set; }
        public bool SinClaves { get; init; }

        public Task<IReadOnlyList<FederacionConClaveFila>> FederacionesAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<FederacionConClaveFila>>(SinClaves ? [] : [new(1, "Federación Uno", "UNO-111 "), new(13, "Federación Trece", "TRECE-333"), new(17, "Sin clave", " ")]);

        public Task<PendienteCopaFila?> PorCodigoAsync(int idTorneo, string codigo, CancellationToken ct) =>
            Task.FromResult(codigo == "31400-5001-1234" ? Pendiente : null);

        public List<InscripcionPendienteFila> SinPagar { get; } = [];

        public Task<IReadOnlyList<InscripcionPendienteFila>> PendientesAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<InscripcionPendienteFila>>(SinPagar);

        public Task<InscripcionGuardada?> PrepararPagoAsync(int id, CancellationToken ct)
        {
            Preparados++;
            return Task.FromResult<InscripcionGuardada?>(new(id, 42, "31400-5001-1234"));
        }
    }

    private static AltaInscripcionPareja CasoCopa(Falso f, Copa copa, DateTimeOffset? ahora = null)
    {
        var reloj = new RelojFijo(ahora ?? Ahora);
        return new(f, f, new HtmlTal(), Pago(), reloj, copa, new IntentosClaveClub(reloj));
    }

    [Fact]
    public async Task En_la_Copa_inscribe_la_federacion_con_su_clave_y_la_pareja_recibe_el_enlace_para_pagar()
    {
        var f = new Falso();
        var caso = CasoCopa(f, new Copa());
        Assert.Equal([1, 13], (await caso.FormularioAsync(31400, default))!.Federaciones!.Select(x => x.Id));

        var r = await caso.InscribirAsync(31400, Pareja() with { IdFederacion = 13, ClaveFederacion = " trece-333 " }, default);
        Assert.Equal(EstadoAltaInscripcion.Creada, r.Estado);
        Assert.True(r.Valor!.AvisoPago);
        Assert.Equal(13, Assert.Single(f.Guardadas).Federacion);
        var aviso = Assert.Single(f.Correos);
        Assert.Equal(("ana@ejemplo.test", "bea@ejemplo.test"), (aviso.Para, aviso.Copia));
        Assert.Contains("Federación Trece os ha inscrito", aviso.Texto, StringComparison.Ordinal);
        Assert.Contains("https://web.ejemplo.test/inscribirse?torneo=31400&codigo=31400-5001-", aviso.Texto, StringComparison.Ordinal);
        Assert.Contains("Importe: 50,00 €", aviso.Texto, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, "TRECE-333", "Elige la federación")]
    [InlineData(17, "x", "Elige la federación")]
    [InlineData(13, " ", "Escribe la clave")]
    [InlineData(13, "UNO-111", "La clave no es la de esta federación")]   // la de otra
    public async Task En_la_Copa_sin_la_clave_de_la_federacion_no_se_guarda_ni_se_mira_a_los_jugadores(int? federacion, string clave, string mensaje)
    {
        var f = new Falso();
        var r = await CasoCopa(f, new Copa()).InscribirAsync(31400,
            Pareja(new(9999, "1", null, null, null)) with { IdFederacion = federacion, ClaveFederacion = clave }, default);
        Assert.Equal(EstadoAltaInscripcion.DatosIncorrectos, r.Estado);
        Assert.StartsWith(mensaje, r.Mensaje, StringComparison.Ordinal);
        Assert.Empty(f.Guardadas);
        Assert.Empty(f.Correos);
    }

    [Fact]
    public async Task En_la_Copa_tras_muchas_claves_mal_se_bloquea_aunque_luego_sea_buena()
    {
        var f = new Falso();
        var caso = CasoCopa(f, new Copa());
        for (var i = 0; i < IntentosClaveClub.Maximo; i++)
        {
            await caso.InscribirAsync(31400, Pareja() with { IdFederacion = 13, ClaveFederacion = "mal" }, default);
        }

        var r = await caso.InscribirAsync(31400, Pareja() with { IdFederacion = 13, ClaveFederacion = "TRECE-333" }, default);
        Assert.StartsWith("Demasiados intentos", r.Mensaje, StringComparison.Ordinal);
        Assert.Empty(f.Guardadas);
    }

    [Fact]
    public async Task En_la_Copa_se_siguen_mirando_el_DNI_y_el_plazo()
    {
        var f = new Falso();
        var buena = Pareja(Ana("00000000T")) with { IdFederacion = 13, ClaveFederacion = "TRECE-333" };
        Assert.Contains("DNI", (await CasoCopa(f, new Copa()).InscribirAsync(31400, buena, default)).Mensaje, StringComparison.Ordinal);
        Assert.Equal("cerrada", (await CasoCopa(f, new Copa(), Ahora.AddDays(20)).InscribirAsync(31400, buena, default)).Motivo);
        Assert.Empty(f.Guardadas);
    }

    [Fact]
    public async Task En_la_Copa_se_paga_con_el_codigo_solo_mientras_esta_pendiente()
    {
        var copa = new Copa();
        var r = await CasoCopa(new Falso(), copa).PagarConCodigoAsync(31400, " 31400-5001-1234 ", default);
        Assert.Equal((EstadoAltaInscripcion.Creada, 50m, "Absoluta masculina"), (r.Estado, r.Valor!.Importe, r.Valor.Categoria));
        Assert.Equal(1, copa.Preparados);

        Assert.Equal(EstadoAltaInscripcion.NoExiste, (await CasoCopa(new Falso(), copa).PagarConCodigoAsync(31400, "31400-5001-9999", default)).Estado);
        Assert.Equal(EstadoAltaInscripcion.NoExiste, (await Caso(new Falso()).PagarConCodigoAsync(31400, "31400-5001-1234", default)).Estado);
        Assert.Equal("cerrada", (await CasoCopa(new Falso(), copa, Ahora.AddDays(20)).PagarConCodigoAsync(31400, "31400-5001-1234", default)).Motivo);

        var otra = new Falso();
        otra.YaInscritos.Add(1002);
        Assert.Equal("ya-inscrito", (await CasoCopa(otra, copa).PagarConCodigoAsync(31400, "31400-5001-1234", default)).Motivo);
        var pagada = new Copa { Pendiente = copa.Pendiente! with { Cuenta = true } };
        Assert.Equal("pagada", (await CasoCopa(new Falso(), pagada).PagarConCodigoAsync(31400, "31400-5001-1234", default)).Motivo);
        var revision = new Copa { Pendiente = copa.Pendiente! with { EnRevision = true } };
        Assert.Equal("revision", (await CasoCopa(new Falso(), revision).PagarConCodigoAsync(31400, "31400-5001-1234", default)).Motivo);
        Assert.Equal(1, copa.Preparados);
        Assert.Equal(0, pagada.Preparados + revision.Preparados);
    }

    [Theory]
    [InlineData("0190", "5000", true, false)]
    [InlineData("0000", "100", false, true)]    // cobrado por otro importe: no se vuelve a pagar
    [InlineData("0000", "5000", false, false)]
    public async Task Un_pago_rechazado_de_la_lista_de_pendientes_se_repite_desde_ella(string respuesta, string importe, bool porPagar, bool cobradaSinContar)
    {
        var copa = new Copa();
        copa.SinPagar.Add(new(5001, "M", "ABSOLUTO", null, false, [1001, 1002], ["Ana Prueba", "Bea Prueba"], "Federación Uno"));
        var deCopa = (await CasoCopa(new Falso(), copa).ConfirmarPagoAsync(Respuesta(respuesta, importe), default)).Valor!;
        Assert.Equal((porPagar, cobradaSinContar), (deCopa.PorPagar, deCopa.CobradaSinContar));

        var menores = new Falso { Modalidad = "MENORES", Fin = new(2026, 12, 20, 14, 0, 0) };
        menores.Pendientes.Add(new(5001, "M", "ALEVIN", "TYC", false, [2001, 2002], ["Hugo Menor", "Ivan Menor"]));
        var deMenores = (await Caso(menores).ConfirmarPagoAsync(Respuesta(respuesta, importe), default)).Valor!;
        Assert.Equal((porPagar, cobradaSinContar), (deMenores.PorPagar, deMenores.CobradaSinContar));

        // Con el plazo cerrado o si no está en la lista, no hay nada que pagar desde ella.
        var cerrado = CasoCopa(new Falso { Fin = new(2025, 1, 1) }, copa);
        Assert.False((await cerrado.ConfirmarPagoAsync(Respuesta("0190"), default)).Valor!.PorPagar);
        Assert.False((await CasoCopa(new Falso(), new Copa()).ConfirmarPagoAsync(Respuesta("0190"), default)).Valor!.PorPagar);
    }

    [Fact]
    public async Task En_la_Copa_las_parejas_sin_pagar_salen_en_la_lista_y_se_pagan_desde_ella()
    {
        var copa = new Copa();
        copa.SinPagar.Add(new(72, "M", "ABSOLUTO", null, false, [1002, 1001], ["Bea Prueba", "Ana Prueba"], "Federación Trece "));
        copa.SinPagar.Add(new(71, "M", "ABSOLUTO", null, false, [1001, 1002], ["Ana Prueba", "Bea Prueba"], "Federación Trece"));   // la misma, repetida
        copa.SinPagar.Add(new(70, "M", "ABSOLUTO", null, true, [1003, 1004], ["Eva Prueba", "Isa Prueba"], "Federación Uno"));   // Redsys cobró otro importe
        var f = new Falso();
        f.Pendientes.Add(new(99, "M", "ABSOLUTO", "TYC", false, [1], ["De menores"]));   // esa consulta no es la de la Copa
        var caso = CasoCopa(f, copa);

        var lista = (await caso.PendientesAsync(31400, default))!;
        Assert.Equal([72, 70], lista.Select(p => p.IdInscripcion));
        Assert.Equal(("Federación Trece", null, 50m, "Absoluta masculina", false), (lista[0].Federacion, lista[0].Plaza, lista[0].Importe, lista[0].Categoria, lista[0].Llamar));

        var r = await caso.PagarPendienteAsync(31400, 72, default);
        Assert.Equal((EstadoAltaInscripcion.Creada, 50m), (r.Estado, r.Valor!.Importe));
        Assert.Equal((1, 0), (copa.Preparados, f.Preparadas.Count));   // el mismo pedido que con el enlace del email
        Assert.Equal("llamar", (await caso.PagarPendienteAsync(31400, 70, default)).Motivo);
        Assert.Equal(EstadoAltaInscripcion.NoExiste, (await caso.PagarPendienteAsync(31400, 99, default)).Estado);
        Assert.Equal(1, copa.Preparados);
    }

    [Fact]
    public async Task En_la_Copa_cerrada_o_sin_ser_Copa_no_hay_parejas_que_pagar()
    {
        var copa = new Copa();
        copa.SinPagar.Add(new(72, "M", "ABSOLUTO", null, false, [1001, 1002], ["Ana Prueba", "Bea Prueba"], "Federación Trece"));
        var cerrada = CasoCopa(new Falso(), copa, Ahora.AddDays(20));
        Assert.Empty((await cerrada.PendientesAsync(31400, default))!);
        Assert.Equal("cerrada", (await cerrada.PagarPendienteAsync(31400, 72, default)).Motivo);

        var normal = new Copa { SinClaves = true };
        normal.SinPagar.AddRange(copa.SinPagar);
        Assert.Empty((await CasoCopa(new Falso(), normal).PendientesAsync(31400, default))!);
        Assert.Equal(EstadoAltaInscripcion.NoExiste, (await CasoCopa(new Falso(), normal).PagarPendienteAsync(31400, 72, default)).Estado);
        Assert.Equal(0, copa.Preparados + normal.Preparados);
    }

    [Fact]
    public async Task Un_torneo_del_circuito_COPA_sin_claves_no_se_abre_a_cualquiera()
    {
        var f = new Falso { Circuito = "COPA" };
        var caso = CasoCopa(f, new Copa { SinClaves = true });
        var dto = await caso.FormularioAsync(31400, default);
        Assert.Equal((false, "sin-claves"), (dto!.Abierta, dto.Motivo));
        Assert.Equal("sin-claves", (await caso.InscribirAsync(31400, Pareja(), default)).Motivo);
        Assert.Empty(f.Guardadas);
        Assert.True((await CasoCopa(new Falso(), new Copa { SinClaves = true }).FormularioAsync(31400, default))!.Abierta);   // los normales, igual
    }

    [Fact]
    public async Task En_la_Copa_hace_falta_el_email_de_los_dos()
    {
        var f = new Falso();
        var r = await CasoCopa(f, new Copa()).InscribirAsync(31400, Pareja(j2: Bea with { Email = null }) with { IdFederacion = 13, ClaveFederacion = "TRECE-333" }, default);
        Assert.StartsWith("Escribe el email del jugador/a 2", r.Mensaje, StringComparison.Ordinal);
        Assert.Empty(f.Guardadas);
    }

    [Theory]
    [InlineData("ABSOLUTO", "", false, true)]
    [InlineData("ABSOLUTO", "", true, false)]
    [InlineData("ABSOLUTO", "COPA", true, true)]
    [InlineData("MENORES", "COPA", false, false)]
    public async Task La_ficha_sabe_si_inscribe_la_federacion(string modalidad, string circuito, bool sinClaves, bool copa) =>
        Assert.Equal(copa, await AltaInscripcionPareja.EsCopaAsync(new Copa { SinClaves = sinClaves }, 31400, modalidad, circuito, default));

    [Fact]
    public async Task En_menores_no_se_pide_clave_de_federacion() =>
        Assert.Null((await CasoCopa(new Falso { Modalidad = "MENORES" }, new Copa()).FormularioAsync(31400, default))!.Federaciones);
}
