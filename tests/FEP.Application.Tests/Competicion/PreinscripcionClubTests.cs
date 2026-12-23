using System.Text;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;

namespace FEP.Application.Tests.Competicion;

/// <summary>Preinscripción de un club en un torneo por equipos (antes Camp_Equipos_AltaClubAA/AC.asp + AltaSubir2.asp).</summary>
public sealed class PreinscripcionClubTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 10, 12, 0, 0, TimeSpan.FromHours(1));
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7\n%prueba\n");
    private static readonly byte[] Jpg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

    private sealed class RelojFijo(DateTimeOffset madrid) : IReloj
    {
        public DateTimeOffset AhoraUtc => madrid.ToUniversalTime();
        public DateTimeOffset AhoraMadrid => madrid;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(madrid.DateTime);
    }

    private sealed class Falso : IPreinscripcionesRepository, IDocumentosPreinscripcion, IEnvioCorreo
    {
        public DateTime? Fin { get; init; } = new(2026, 12, 20, 14, 0, 0);
        public string Torneo { get; init; } = "CTO. EQUIPOS VETERANOS";
        public string Preinscripcion { get; init; } = "S";
        public string[] Participantes { get; init; } = ["1111111"];
        public PreinscripcionPendienteFila? Pendiente { get; set; } =
            new(900, 30153, "CTO. EQUIPOS VETERANOS", "Club Ñandú", "12345678Z", "ana@ejemplo.test", 555m, null, "P", 0);
        public bool SeAdelantaElPago { get; init; }
        public List<NuevaPreinscripcion> Guardadas { get; } = [];
        public Dictionary<string, byte[]> Documentos { get; } = [];
        public List<CorreoSaliente> Correos { get; } = [];
        public bool FallaDocumento { get; init; }
        public bool FallaCorreo { get; init; }
        public DateTime? FinInscripcion { get; init; } = new(2026, 12, 31, 12, 0, 0);
        public string? Empresas { get; init; }
        public int IdFederacion { get; init; }
        public decimal? Cuota { get; init; } = 185m;


        public Task<TorneoPreinscripcionFila?> TorneoAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult(idTorneo == 30153
                ? new TorneoPreinscripcionFila(30153, Torneo, "S", Preinscripcion, "CLUBES ", Fin, Participantes,
                    Participantes.Any(p => p is "0012345" or "0011111"),   // como la BD: algún participante es un club
                    FinInscripcion, Empresas, IdFederacion)
                : idTorneo == 30154 ? new TorneoPreinscripcionFila(30154, "LIGA", "S", "S", "AUTONOMICA", Fin, []) : null);

        public Task<IReadOnlyList<CategoriaPreinscripcionFila>> CategoriasAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CategoriaPreinscripcionFila>>([
                new("F", "Cat35", Cuota, 2), new("M", "CAT40", Cuota, 3), new("F", "Cat35", Cuota, 2), new("M", "CAT45", 150m, 0)]);

        public YaPreinscritoFila[] Ya { get; init; } = [];

        public Task<IReadOnlyList<YaPreinscritoFila>> YaPreinscritosAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<YaPreinscritoFila>>(Ya);

        public Task<IReadOnlyList<ClubFila>> ClubesAsync(int idTorneo, bool todos, bool soloRenovados, int anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubFila>>(todos
                ? [new("0012345", "Club Ñandú", " Elda ", "Alicante"), new("0011111", "club alfa", " ", null), new("1111111", "TODOS")]
                : soloRenovados ? [new("0011111", "club alfa")] : [new("0012345", "Club Ñandú")]);


        public Task<bool> CodigoUsadoAsync(int idTorneo, string codigo, CancellationToken ct) => Task.FromResult(false);

        public List<ArchivosPreinscripcion> Archivos { get; } = [];

        public async Task<int> GuardarAsync(NuevaPreinscripcion p, Func<int, Task<ArchivosPreinscripcion>> guardarArchivos, CancellationToken ct)
        {
            var id = 900 + Guardadas.Count;
            Archivos.Add(await guardarArchivos(id).ConfigureAwait(false));
            Guardadas.Add(p);
            return id;
        }

        public Task<PreinscripcionPendienteFila?> PendienteAsync(int idAcceso, CancellationToken ct) =>
            Task.FromResult(idAcceso == Pendiente?.IdAcceso ? Pendiente : null);

        public async Task<bool> PorTransferenciaAsync(int idAcceso, Func<Task<string>> guardarJustificante, CancellationToken ct)
        {
            if (SeAdelantaElPago)
            {
                return false;
            }

            await guardarJustificante().ConfigureAwait(false);
            Pendiente = Pendiente! with { Fp = "T" };
            return true;
        }

        public Task GuardarAsync(string nombre, byte[] contenido, CancellationToken ct)
        {
            if (FallaDocumento)
            {
                throw new IOException("disco lleno");
            }

            Documentos[nombre] = contenido;
            return Task.CompletedTask;
        }

        public bool Configurado => true;

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Add(correo);
            return Task.FromResult(!FallaCorreo);
        }
    }

    private const string Cuenta = "ES00 0000 0000 0000 0000 0000";

    private static PreinscripcionClub Caso(Falso f, DateTimeOffset? ahora = null, string? cuenta = Cuenta) =>
        new(f, f, f, new OpcionesPreinscripcion { EmailCompeticion = "competicion@ejemplo.test", UrlPago = "https://pago.test/?Id=", Cuenta = cuenta }, new RelojFijo(ahora ?? Ahora));

    private static PreinscribirClubDto Datos(string? club = "0012345", string? libre = null, Dictionary<string, int>? equipos = null, bool privacidad = true) =>
        new(club, libre, "Ana", "Prueba Ejemplo", "12.345.678-z", "600 000 000", "ana@ejemplo.test",
            equipos ?? new() { ["M-CAT40"] = 2, ["f-cat35"] = 1 }, privacidad);

    [Fact]
    public async Task El_formulario_trae_clubes_ordenados_y_categorias_sin_repetir_ni_cerradas()
    {
        var dto = await Caso(new Falso()).FormularioAsync(30153, default);

        Assert.NotNull(dto);
        Assert.True(dto.Abierta);
        Assert.True(dto.ClubLibre);
        Assert.Equal(["club alfa", "Club Ñandú"], dto.Clubes.Select(c => c.Nombre));   // sin el marcador 1111111
        Assert.Equal([(null, null), ("Elda", "Alicante")], dto.Clubes.Select(c => (c.Localidad, c.Provincia)));
        Assert.Equal(["M-CAT40", "F-CAT35"], dto.Categorias.Select(c => c.Clave));      // sin la de máximo 0 ni repetidas
        Assert.Equal(3, dto.Categorias[0].MaxEquipos);
    }

    [Fact]
    public async Task El_formulario_dice_lo_que_cada_club_ya_tiene_preinscrito_para_avisarle()
    {
        var dto = await Caso(new Falso { Ya = [new("0012345", 2, 3, 1, 0), new("0099999", 1, 1, 0, 0)] }).FormularioAsync(30153, default);

        Assert.Equal(new YaPreinscritoDto(2, 3, 1, 0), dto!.Clubes.Single(c => c.Id == "0012345").Preinscrito);
        Assert.Null(dto.Clubes.Single(c => c.Id == "0011111").Preinscrito);   // sin ninguna: no hay aviso
        Assert.DoesNotContain(dto.Clubes, c => c.Id == "0099999");
    }

    [Fact]
    public async Task Un_torneo_cerrado_solo_deja_los_clubes_de_su_lista_y_sin_club_libre()
    {
        var dto = await Caso(new Falso { Participantes = ["0012345"] }).FormularioAsync(30153, default);

        Assert.False(dto!.ClubLibre);
        Assert.Equal(["Club Ñandú"], dto.Clubes.Select(c => c.Nombre));
    }

    [Fact]
    public async Task Fuera_de_plazo_el_formulario_dice_cerrada_y_no_deja_preinscribir()
    {
        var f = new Falso { Fin = new DateTime(2026, 12, 1) };

        var dto = await Caso(f).FormularioAsync(30153, default);
        Assert.False(dto!.Abierta);
        Assert.Equal("cerrada", dto.Motivo);
        Assert.Empty(dto.Clubes);

        var r = await Caso(f).PreinscribirAsync(30153, Datos(), Pdf, null, default);
        Assert.Equal(EstadoPreinscripcion.Cerrada, r.Estado);
        Assert.Empty(f.Guardadas);
    }

    [Theory]
    [InlineData(-1, 2, true)]     // se empezó a enviar antes del cierre y termina de subir después
    [InlineData(-1, 5, false)]    // han pasado los 5 minutos
    [InlineData(0, 1, false)]     // se empezó a enviar a la hora de cierre
    [InlineData(null, 1, false)]
    public async Task A_la_hora_de_cierre_solo_se_admite_lo_que_ya_se_estaba_enviando(int? iniciada, int ahora, bool seAdmite)
    {
        var f = new Falso();
        var cierre = FEP.Application.Comun.HoraMadrid.ConDesfase(f.Fin!.Value);
        var datos = Datos() with { FormaPago = "T", Iniciada = iniciada is { } i ? cierre.AddMinutes(i).ToUniversalTime() : null };

        var r = await Caso(f, cierre.AddMinutes(ahora)).PreinscribirAsync(30153, datos, Pdf, Pdf, default);

        Assert.Equal(seAdmite ? EstadoPreinscripcion.Hecha : EstadoPreinscripcion.Cerrada, r.Estado);
        Assert.Equal(seAdmite ? 1 : 0, f.Guardadas.Count);
    }

    [Theory]
    [InlineData(4, "pendiente", EstadoPreinscripcion.Hecha)]
    [InlineData(5, "fuera-de-plazo", EstadoPreinscripcion.Cerrada)]
    public async Task Sin_finalizar_se_termina_por_transferencia_hasta_5_minutos_tras_el_cierre(int minutos, string estado, EstadoPreinscripcion esperado)
    {
        var f = new Falso();
        f.Pendiente = f.Pendiente! with { Cierre = f.Fin };
        var caso = Caso(f, FEP.Application.Comun.HoraMadrid.ConDesfase(f.Fin!.Value).AddMinutes(minutos));

        var p = await caso.PendienteAsync(900, default);
        Assert.Equal((estado, minutos < 5), (p!.Estado, p.Cuenta is not null));
        Assert.Equal(esperado, (await caso.TransferenciaAsync(900, "12345678Z", Pdf, default)).Estado);
    }

    [Fact]
    public async Task Un_torneo_que_no_es_por_clubes_no_existe_para_la_preinscripcion()
    {
        Assert.Null(await Caso(new Falso()).FormularioAsync(30154, default));
        Assert.Equal(EstadoPreinscripcion.NoExiste, (await Caso(new Falso()).PreinscribirAsync(30154, Datos(), Pdf, null, default)).Estado);
    }

    [Fact]
    public async Task Preinscribe_con_el_importe_de_cada_categoria_guarda_el_pdf_y_avisa_por_email()
    {
        var f = new Falso();

        var r = await Caso(f).PreinscribirAsync(30153, Datos(), Pdf, null, default);

        Assert.Equal(EstadoPreinscripcion.Hecha, r.Estado);
        Assert.Equal(900, r.Valor!.Id);
        Assert.Equal(3, r.Valor.Equipos);
        Assert.Equal(555m, r.Valor.Importe);
        Assert.Equal("https://pago.test/?Id=900", r.Valor.UrlPago);
        var g = Assert.Single(f.Guardadas);
        Assert.Equal("0012345", g.IdClub);
        Assert.Equal("Club Ñandú", g.NombreClub);
        Assert.Equal("12345678Z", g.Dni);
        Assert.Equal("Ana Prueba Ejemplo", g.Responsable);
        Assert.Equal((2, 1, 0), (g.EquiposMasc, g.EquiposFem, g.EquiposMix));
        Assert.Matches(@"^CLUB-10122026-\d{6}$", g.Codigo);
        Assert.Equal(Pdf, f.Documentos["900-autorizacion.pdf"]);
        var correo = Assert.Single(f.Correos);
        Assert.Equal("ana@ejemplo.test", correo.Para);
        Assert.Equal("competicion@ejemplo.test", correo.Copia);
        Assert.Contains("Importe total: 555 €", correo.Texto, StringComparison.Ordinal);
        Assert.Contains("https://pago.test/?Id=900", correo.Texto, StringComparison.Ordinal);
        Assert.DoesNotContain(g.Codigo, correo.Texto, StringComparison.Ordinal);   // la clave la manda la FEP tras revisar
        Assert.Equal(("900-autorizacion.pdf", "application/pdf"), (correo.Adjunto!.Nombre, correo.Adjunto.Tipo));   // como el ASP: la FEP la revisa ahí
        Assert.Equal(Pdf, correo.Adjunto.Contenido);
    }

    [Theory]
    [InlineData("N")]
    [InlineData(null)]
    public async Task Sin_preinscripcion_aparte_el_club_paga_sus_equipos_mientras_esta_abierta_la_inscripcion(string? preinscripcion)
    {
        var f = new Falso { Preinscripcion = preinscripcion!, Fin = null };

        var dto = await Caso(f).FormularioAsync(30153, default);
        Assert.True(dto!.Abierta);
        Assert.Equal(f.FinInscripcion, dto.FinPreinscripcion);
        Assert.Equal(EstadoPreinscripcion.Hecha, (await Caso(f).PreinscribirAsync(30153, Datos(), Pdf, null, default)).Estado);

        var cerrado = await Caso(f, new DateTimeOffset(2027, 1, 2, 12, 0, 0, TimeSpan.FromHours(1))).FormularioAsync(30153, default);
        Assert.Equal("cerrada", cerrado!.Motivo);
    }

    [Fact]
    public async Task Con_preinscripcion_manda_su_plazo_aunque_siga_abierta_la_inscripcion()
    {
        var dto = await Caso(new Falso { Fin = new DateTime(2026, 12, 1) }).FormularioAsync(30153, default);

        Assert.Equal(("cerrada", new DateTime(2026, 12, 1)), (dto!.Motivo, dto.FinPreinscripcion!.Value));
    }

    [Fact]
    public async Task En_un_torneo_de_empresas_no_se_preinscriben_clubes()
    {
        var f = new Falso { Empresas = "S" };

        Assert.Equal("sin-preinscripcion", (await Caso(f).FormularioAsync(30153, default))!.Motivo);
        Assert.Equal(EstadoPreinscripcion.Cerrada, (await Caso(f).PreinscribirAsync(30153, Datos(), Pdf, null, default)).Estado);
        Assert.Empty(f.Guardadas);
    }

    [Theory]
    [InlineData("1111111")]   // «todos los equipos»
    [InlineData("0099999")]   // «no lo encuentro»
    public async Task Los_marcadores_no_son_clubes_que_se_puedan_preinscribir(string marcador)
    {
        var f = new Falso();

        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await Caso(f).PreinscribirAsync(30153, Datos(club: marcador), Pdf, null, default)).Estado);
        Assert.Empty(f.Guardadas);
    }

    [Theory]
    [InlineData("P", 185, 0, true, true)]       // con tarjeta: sin finalizar (Borrado S) hasta que Redsys lo confirme
    [InlineData("T", 185, 0, true, false)]      // con el justificante ya recibido
    [InlineData("P", 0, 0, true, false)]        // sin nada que pagar
    [InlineData("P", 185, 3, true, false)]      // la cobra otra federación
    [InlineData("P", 185, 0, false, false)]     // sin pasarela nadie lo confirmaría
    public async Task Solo_queda_sin_finalizar_lo_que_se_va_a_pagar_con_tarjeta_aqui(string forma, int cuota, int federacion, bool pasarela, bool sinFinalizar)
    {
        var f = new Falso { Cuota = cuota, IdFederacion = federacion };
        var pago = new OpcionesPagoInscripcion
        {
            UrlRedsys = "https://sis-t.redsys.es:25443/sis/realizarPago", CodigoComercio = pasarela ? "999008881" : null, Terminal = "1",
            Clave = "MDEyMzQ1Njc4OWFiY2RlZmdoaWprbG1u", UrlNotificacion = "https://api.test/x", UrlWeb = "https://web.test/",
        };
        var caso = new PreinscripcionClub(f, f, f, new OpcionesPreinscripcion { EmailCompeticion = "competicion@ejemplo.test", Cuenta = Cuenta }, new RelojFijo(Ahora), pago);

        var r = await caso.PreinscribirAsync(30153, Datos() with { FormaPago = forma }, Pdf, forma == "T" ? Pdf : null, default);

        Assert.Equal(EstadoPreinscripcion.Hecha, r.Estado);
        Assert.Equal(sinFinalizar, Assert.Single(f.Guardadas).SinFinalizar);
        Assert.Equal(sinFinalizar, Assert.Single(f.Correos).Texto.Contains("Proceso no finalizado", StringComparison.Ordinal));
        if (sinFinalizar)
        {
            Assert.DoesNotContain("https://web.test", f.Correos[0].Texto, StringComparison.Ordinal);   // no se retoma: se hace otra
        }
    }

    [Fact]
    public async Task Por_transferencia_guarda_el_justificante_y_lo_adjunta_sin_pedir_el_pago()
    {
        var f = new Falso();
        Assert.Equal(Cuenta, (await Caso(f).FormularioAsync(30153, default))!.Cuenta);

        var r = await Caso(f).PreinscribirAsync(30153, Datos() with { FormaPago = "t" }, Pdf, Jpg, default);

        Assert.Equal((EstadoPreinscripcion.Hecha, "T", 555m), (r.Estado, r.Valor!.FormaPago, r.Valor.Importe));
        Assert.True(Assert.Single(f.Guardadas).PorTransferencia);
        Assert.Equal(new ArchivosPreinscripcion("900-autorizacion.pdf", "900-pago.jpg"), Assert.Single(f.Archivos));
        Assert.Equal(Jpg, f.Documentos["900-pago.jpg"]);
        var correo = Assert.Single(f.Correos);
        Assert.Contains("Forma de pago: Transferencia", correo.Texto, StringComparison.Ordinal);
        Assert.DoesNotContain("pago.test", correo.Texto, StringComparison.Ordinal);
        Assert.Equal(("900-autorizacion.pdf", "900-pago.jpg", "image/jpeg"), (correo.Adjunto!.Nombre, correo.OtroAdjunto!.Nombre, correo.OtroAdjunto.Tipo));
    }

    [Fact]
    public async Task Por_transferencia_hace_falta_un_justificante_que_valga()
    {
        var f = new Falso();
        var transferencia = Datos() with { FormaPago = "T" };
        foreach (var justificante in new[] { null, Encoding.ASCII.GetBytes("MZ ejecutable"), new byte[PreinscripcionClub.MaximoPdf + 1] })
        {
            Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await Caso(f).PreinscribirAsync(30153, transferencia, Pdf, justificante, default)).Estado);
        }

        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await Caso(f).PreinscribirAsync(30153, Datos() with { FormaPago = "X" }, Pdf, Pdf, default)).Estado);
        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await Caso(f, cuenta: "").PreinscribirAsync(30153, transferencia, Pdf, Pdf, default)).Estado);
        Assert.Empty(f.Guardadas);
        Assert.Empty(f.Documentos);
    }

    [Fact]
    public async Task Una_pendiente_se_termina_por_transferencia_con_el_dni_del_responsable()
    {
        var f = new Falso();
        var pendiente = await Caso(f).PendienteAsync(900, default);
        Assert.Equal(("pendiente", 555m, Cuenta, "Club Ñandú"), (pendiente!.Estado, pendiente.Importe, pendiente.Cuenta, pendiente.Nombre));

        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await Caso(f).TransferenciaAsync(900, "00000000T", Pdf, default)).Estado);
        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await Caso(f).TransferenciaAsync(900, null, Pdf, default)).Estado);
        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await Caso(f).TransferenciaAsync(900, "12345678Z", null, default)).Estado);
        Assert.Empty(f.Documentos);

        var r = await Caso(f).TransferenciaAsync(900, "12.345.678-z", Pdf, default);

        Assert.Equal((EstadoPreinscripcion.Hecha, 555m, true), (r.Estado, r.Valor!.Importe, r.Valor.EmailEnviado));
        Assert.Equal(Pdf, f.Documentos["900-pago.pdf"]);
        var correo = Assert.Single(f.Correos);
        Assert.Equal(("ana@ejemplo.test", "competicion@ejemplo.test", "900-pago.pdf"), (correo.Para, correo.Copia, correo.Adjunto!.Nombre));
        Assert.Equal("en-verificacion", (await Caso(f).PendienteAsync(900, default))!.Estado);
        Assert.Equal("ya-pagado", (await Caso(f).TransferenciaAsync(900, "12345678Z", Pdf, default)).Motivo);   // no se cambia el que ya hay
    }

    [Fact]
    public async Task Una_pagada_o_de_empresa_o_de_otra_federacion_no_se_termina_por_transferencia()
    {
        async Task<EstadoPreinscripcion> Con(Func<PreinscripcionPendienteFila, PreinscripcionPendienteFila> cambio, bool adelantado = false)
        {
            var f = new Falso { SeAdelantaElPago = adelantado };
            f.Pendiente = cambio(f.Pendiente!);
            var r = await Caso(f).TransferenciaAsync(900, "12345678Z", Pdf, default);
            Assert.Empty(f.Documentos);
            Assert.Empty(f.Correos);
            return r.Estado;
        }

        Assert.Equal(EstadoPreinscripcion.Cerrada, await Con(p => p with { CodigoPasarela = "0000" }));
        Assert.Equal(EstadoPreinscripcion.Cerrada, await Con(p => p, adelantado: true));
        Assert.Equal(EstadoPreinscripcion.Cerrada, await Con(p => p with { IdFederacion = 3 }));
        Assert.Equal(EstadoPreinscripcion.NoExiste, await Con(p => p with { Empresas = "S" }));
        Assert.Equal(EstadoPreinscripcion.NoExiste, await Con(p => p with { Precio = 0 }));
        Assert.Equal(EstadoPreinscripcion.NoExiste, (await Caso(new Falso()).TransferenciaAsync(1, "12345678Z", Pdf, default)).Estado);
    }

    [Fact]
    public async Task Sin_cuota_no_se_pide_el_pago()
    {
        var f = new Falso { Cuota = 0m };

        var r = await Caso(f).PreinscribirAsync(30153, Datos(), Pdf, null, default);

        Assert.Equal(0m, r.Valor!.Importe);
        Assert.DoesNotContain("pago.test", Assert.Single(f.Correos).Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_importe_que_se_ensena_es_el_que_se_guarda_y_se_cobra_en_euros_enteros()
    {
        var f = new Falso { Cuota = 92.5m };

        var r = await Caso(f).PreinscribirAsync(30153, Datos(), Pdf, null, default);   // 3 × 92,50 = 277,50

        Assert.Equal(278m, r.Valor!.Importe);
        Assert.Equal(278m, Assert.Single(f.Guardadas).Precio);
        Assert.Contains("Importe total: 278 €", Assert.Single(f.Correos).Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_un_torneo_abierto_hay_que_elegir_club_o_decir_que_no_esta()
    {
        var f = new Falso();
        var r = await Caso(f).PreinscribirAsync(30153, Datos(club: null, libre: "Club Nuevo"), Pdf, null, default);

        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, r.Estado);
        Assert.Equal(PreinscripcionClub.ClubSinAlta, r.Mensaje);
        var sinNombre = await Caso(f).PreinscribirAsync(30153, Datos(club: "0099999", libre: " - "), Pdf, null, default);
        Assert.Equal((EstadoPreinscripcion.DatosIncorrectos, PreinscripcionClub.FaltaNombreClub), (sinNombre.Estado, sinNombre.Mensaje));
        Assert.Empty(f.Guardadas);
    }

    [Fact]
    public async Task Un_club_que_no_esta_en_la_lista_se_preinscribe_con_su_nombre_y_competicion_recibe_un_email_para_revisarlo()
    {
        var f = new Falso();

        var r = await Caso(f).PreinscribirAsync(30153, Datos(club: "0099999", libre: " C.D. Pádel Nandu "), Pdf, null, default);

        Assert.Equal((EstadoPreinscripcion.Hecha, "C.D. Pádel Nandu"), (r.Estado, r.Valor!.Club));
        var g = Assert.Single(f.Guardadas);
        Assert.Equal(("0099999", "C.D. Pádel Nandu"), (g.IdClub, g.NombreClub));
        Assert.Equal(2, f.Correos.Count);
        Assert.Equal("ana@ejemplo.test", f.Correos[0].Para);
        Assert.Contains("El club no estaba en la lista", f.Correos[0].Texto, StringComparison.Ordinal);
        var aviso = f.Correos[1];
        Assert.Equal(("competicion@ejemplo.test", "ana@ejemplo.test"), (aviso.Para, aviso.ResponderA));
        Assert.StartsWith("REVISAR CLUB: C.D. Pádel Nandu", aviso.Asunto, StringComparison.Ordinal);
        Assert.Contains("0012345 · Club Ñandú (Elda, Alicante)", aviso.Texto, StringComparison.Ordinal);   // el que se parece
        Assert.DoesNotContain("club alfa", aviso.Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_un_club_de_la_lista_competicion_no_recibe_el_aviso_de_revisarlo()
    {
        var f = new Falso();

        await Caso(f).PreinscribirAsync(30153, Datos(), Pdf, null, default);

        Assert.DoesNotContain("no estaba en la lista", Assert.Single(f.Correos).Texto, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(new[] { "1111111" }, true)]               // «TODOS LOS EQUIPOS»
    [InlineData(new[] { "9999999", "OTRO" }, true)]       // ningún participante es un club: abierto
    [InlineData(new[] { "1111111", "0012345" }, false)]   // alguno es un club: cerrado, solo esos
    [InlineData(new[] { "0012345" }, false)]
    public async Task Es_cerrado_si_algun_participante_es_un_club_y_abierto_si_ninguno(string[] participantes, bool abierto)
    {
        var dto = await Caso(new Falso { Participantes = participantes }).FormularioAsync(30153, default);

        Assert.Equal(abierto, dto!.ClubLibre);
        Assert.Equal(abierto ? ["club alfa", "Club Ñandú"] : ["Club Ñandú"], dto.Clubes.Select(c => c.Nombre));
    }

    [Fact]
    public async Task Solo_para_renovados_es_cerrado_y_no_deja_otro_club_ni_escribirlo()
    {
        var f = new Falso { Participantes = ["1111110"] };

        var dto = await Caso(f).FormularioAsync(30153, default);
        Assert.False(dto!.ClubLibre);
        Assert.True(dto.SoloRenovados);
        Assert.Equal(["club alfa"], dto.Clubes.Select(c => c.Nombre));

        var otro = await Caso(f).PreinscribirAsync(30153, Datos("0012345"), Pdf, null, default);
        Assert.Equal((EstadoPreinscripcion.DatosIncorrectos, PreinscripcionClub.ClubSinRenovar), (otro.Estado, otro.Mensaje));
        var escrito = await Caso(f).PreinscribirAsync(30153, Datos(PreinscripcionClub.ClubNoEsta, "Club Sin Renovar"), Pdf, null, default);
        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, escrito.Estado);
        Assert.Empty(f.Guardadas);
        Assert.Empty(f.Correos);

        Assert.Equal(EstadoPreinscripcion.Hecha, (await Caso(f).PreinscribirAsync(30153, Datos("0011111"), Pdf, null, default)).Estado);
    }

    [Fact]
    public async Task En_un_torneo_cerrado_no_vale_un_club_de_fuera_de_la_lista()
    {
        var f = new Falso { Participantes = ["0012345"] };

        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await Caso(f).PreinscribirAsync(30153, Datos(club: null, libre: "Club Nuevo"), Pdf, null, default)).Estado);
        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await Caso(f).PreinscribirAsync(30153, Datos(club: "0011111"), Pdf, null, default)).Estado);
        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await Caso(f).PreinscribirAsync(30153, Datos(club: "0099999", libre: "Club Nuevo"), Pdf, null, default)).Estado);
        Assert.Empty(f.Guardadas);
    }

    [Fact]
    public async Task Un_club_puede_preinscribirse_otra_vez_y_es_otra_solicitud_con_su_clave()
    {
        var f = new Falso();

        var una = await Caso(f).PreinscribirAsync(30153, Datos(), Pdf, null, default);
        var otra = await Caso(f).PreinscribirAsync(30153, Datos(), Pdf, null, default);

        Assert.Equal((900, 901), (una.Valor!.Id, otra.Valor!.Id));
        Assert.Equal(["0012345", "0012345"], f.Guardadas.Select(g => g.IdClub));
        Assert.Equal(["900-autorizacion.pdf", "901-autorizacion.pdf"], f.Documentos.Keys.Order());
    }

    public static TheoryData<string, PreinscribirClubDto, byte[]?> DatosQueNoValen => new()
    {
        { "sin equipos", Datos(equipos: new() { ["M-CAT40"] = 0 }), Pdf },
        { "más del máximo", Datos(equipos: new() { ["M-CAT40"] = 4 }), Pdf },
        { "categoría de otro torneo", Datos(equipos: new() { ["X-JUNIOR"] = 1 }), Pdf },
        { "sin privacidad", Datos(privacidad: false), Pdf },
        { "email malo", Datos() with { Email = "ana@" }, Pdf },
        { "sin dni", Datos() with { Dni = "--" }, Pdf },
        { "sin pdf", Datos(), null },
        { "no es pdf", Datos(), Encoding.ASCII.GetBytes("MZ ejecutable") },
        { "pdf enorme", Datos(), new byte[PreinscripcionClub.MaximoPdf + 1] },
    };

    [Theory]
    [MemberData(nameof(DatosQueNoValen))]
    public async Task Con_datos_que_no_valen_no_guarda_nada(string caso, PreinscribirClubDto datos, byte[]? pdf)
    {
        var f = new Falso();

        var r = await Caso(f).PreinscribirAsync(30153, datos, pdf, null, default);

        Assert.True(r.Estado == EstadoPreinscripcion.DatosIncorrectos, caso);
        Assert.False(string.IsNullOrWhiteSpace(r.Mensaje));
        Assert.Empty(f.Guardadas);
        Assert.Empty(f.Correos);
    }

    [Fact]
    public async Task Si_no_se_puede_guardar_no_queda_nada_y_se_avisa_a_la_federacion_con_los_datos()
    {
        var f = new Falso { FallaDocumento = true };

        var r = await Caso(f).PreinscribirAsync(30153, Datos(), Pdf, null, default);

        Assert.Equal(EstadoPreinscripcion.Fallo, r.Estado);
        Assert.IsType<IOException>(r.Error);
        Assert.Contains("La federación ya ha recibido un aviso", r.Mensaje, StringComparison.Ordinal);
        Assert.Contains(r.Referencia!, r.Mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("disco lleno", r.Mensaje, StringComparison.Ordinal);
        Assert.Empty(f.Guardadas);
        var aviso = Assert.Single(f.Correos);   // ninguno al responsable diciendo que está hecha
        Assert.Equal(("tics@padelfederacion.es", "competicion@ejemplo.test", "ana@ejemplo.test"), (aviso.Para, aviso.Copia, aviso.ResponderA));
        Assert.Equal("ERROR PREINSCRIPCIÓN: Club Ñandú · CTO. EQUIPOS VETERANOS", aviso.Asunto);
        Assert.All(["12345678Z", "600 000 000", "M-CAT40: 2", r.Referencia!, "No se le ha cobrado nada"], x => Assert.Contains(x, aviso.Texto, StringComparison.Ordinal));
        Assert.Same(Pdf, aviso.Adjunto!.Contenido);
    }

    [Fact]
    public async Task Si_tampoco_sale_el_aviso_no_dice_que_la_federacion_lo_sabe()
    {
        var f = new Falso { FallaDocumento = true, FallaCorreo = true };

        var r = await Caso(f).PreinscribirAsync(30153, Datos(), Pdf, null, default);

        Assert.Equal(EstadoPreinscripcion.Fallo, r.Estado);
        Assert.DoesNotContain("ha recibido un aviso", r.Mensaje, StringComparison.Ordinal);
        Assert.Contains("915 103 400", r.Mensaje, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unos_datos_que_no_valen_no_avisan_a_la_federacion()
    {
        var f = new Falso { FallaDocumento = true };

        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await Caso(f).PreinscribirAsync(30153, Datos(), null, null, default)).Estado);

        Assert.Empty(f.Correos);
    }

    [Fact]
    public async Task En_un_torneo_cancelado_no_se_preinscribe_ni_se_paga_la_preinscripcion()
    {
        var f = new Falso { Torneo = "📢CANCELADO ❌ CTO. EQUIPOS VETERANOS" };
        f.Pendiente = f.Pendiente! with { Torneo = f.Torneo };

        var dto = await Caso(f).FormularioAsync(30153, default);
        Assert.Equal((false, "cancelado"), (dto!.Abierta, dto.Motivo));
        var r = await Caso(f).PreinscribirAsync(30153, Datos(), Pdf, null, default);
        Assert.Equal((EstadoPreinscripcion.Cerrada, "cancelado"), (r.Estado, r.Motivo));
        Assert.Contains("se ha cancelado", r.Mensaje!, StringComparison.Ordinal);
        Assert.Empty(f.Guardadas);

        var p = await Caso(f).PendienteAsync(900, default);
        Assert.Equal(("cancelado", null, false), (p!.Estado, p.Cuenta, p.ConTarjeta));
        var t = await Caso(f).TransferenciaAsync(900, "12345678Z", Pdf, default);
        Assert.Equal((EstadoPreinscripcion.Cerrada, "cancelado"), (t.Estado, t.Motivo));
        Assert.Empty(f.Documentos);

        // Lo que ya estaba pagado lo sigue diciendo.
        f.Pendiente = f.Pendiente! with { CodigoPasarela = "0000" };
        Assert.Equal("pagada", (await Caso(f).PendienteAsync(900, default))!.Estado);
    }
}
