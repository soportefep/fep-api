using FEP.Application.Competicion;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Tests.Competicion;

/// <summary>Cuota de un equipo y equipos de una federación en la Copa, por transferencia (antes Copa_AbonoFed_Subir.asp).</summary>
public sealed class TransferenciaEquiposTests
{
    private static readonly byte[] Pdf = "%PDF-1.4 prueba"u8.ToArray();

    private sealed class Extras : IInscripcionesEquiposRepository, IDocumentosPreinscripcion, IEnvioCorreo, IReloj
    {
        public Dictionary<string, byte[]> Documentos { get; } = [];
        public List<CorreoSaliente> Correos { get; } = [];
        public DateTimeOffset AhoraUtc => AhoraMadrid.ToUniversalTime();
        public DateTimeOffset AhoraMadrid { get; } = new(2026, 12, 10, 12, 0, 0, TimeSpan.FromHours(1));
        public DateOnly HoyMadrid => DateOnly.FromDateTime(AhoraMadrid.DateTime);
        public bool Configurado => true;

        public Task<InscripcionEquipoFila?> EquipoAsync(int id, CancellationToken ct) => Task.FromResult<InscripcionEquipoFila?>(
            new(id, 30153, "CTO. EQUIPOS", null, null, "COD-EQ", "M", "LOS DE PRUEBA", null, null, 1, "CLUBES", null, false, []));

        public Task<bool> EliminarAsync(int id, DateTime ahora, CancellationToken ct) => Task.FromResult(false);

        public Task<ClubesPreinscritosDatos?> ClubesPreinscritosAsync(int idTorneo, CancellationToken ct) => Task.FromResult<ClubesPreinscritosDatos?>(null);

        public Task GuardarAsync(string nombre, byte[] contenido, CancellationToken ct)
        {
            Documentos[nombre] = contenido;
            return Task.CompletedTask;
        }

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Add(correo);
            return Task.FromResult(true);
        }
    }

    private static TransferenciaEquipos Caso(PagoEquiposTests.Falso f, Extras x, string? cuenta = "ES00") => new(
        f, PagoEquiposTests.Caso(f, true, cuenta), x, new IntentosCodigoEquipo(x), new IntentosClaveClub(x), x, x,
        new OpcionesPreinscripcion { EmailCompeticion = "competicion@ejemplo.test", Cuenta = cuenta }, x);

    [Fact]
    public async Task La_cuota_del_equipo_se_paga_con_su_codigo_y_la_recibe_competicion()
    {
        var (f, x) = (new PagoEquiposTests.Falso(), new Extras());

        var r = await Caso(f, x).EquipoAsync(10, " cod-eq ", Pdf, default);

        Assert.Equal((EstadoPreinscripcion.Hecha, 60m, "LOS DE PRUEBA", false), (r.Estado, r.Valor!.Importe, r.Valor.Nombre, r.Valor.EmailEnviado));
        Assert.Equal([(10, 60m)], f.Transferidos);
        Assert.Matches("^10-transferencia-[0-9a-f]{12}\\.pdf$", Assert.Single(x.Documentos).Key);
        var correo = Assert.Single(x.Correos);
        Assert.Equal(("competicion@ejemplo.test", null), (correo.Para, correo.Copia));
        Assert.Equal(Pdf, correo.Adjunto!.Contenido);
        Assert.DoesNotContain("COD-EQ", correo.Texto, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Sin_el_codigo_o_sin_un_justificante_bueno_no_se_guarda_nada_y_a_los_cinco_fallos_se_bloquea()
    {
        var (f, x) = (new PagoEquiposTests.Falso(), new Extras());
        var caso = Caso(f, x);

        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await caso.EquipoAsync(10, "COD-EQ", "MZ ejecutable"u8.ToArray(), default)).Estado);
        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await caso.EquipoAsync(10, "COD-EQ", null, default)).Estado);
        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await caso.EquipoAsync(10, null, Pdf, default)).Estado);
        for (var i = 0; i < IntentosClave.Maximo; i++)
        {
            Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await caso.EquipoAsync(10, "MAL", Pdf, default)).Estado);
        }

        Assert.Contains("Demasiados intentos", (await caso.EquipoAsync(10, "COD-EQ", Pdf, default)).Mensaje!, StringComparison.Ordinal);
        Assert.Empty(x.Documentos);
        Assert.Empty(x.Correos);
        Assert.Empty(f.Transferidos);
    }

    [Fact]
    public async Task Un_equipo_pagado_de_otra_federacion_o_sin_cuenta_no_se_paga_por_transferencia()
    {
        async Task<(EstadoPreinscripcion, string?)> Con(PagoEquiposTests.Falso f, string? cuenta = "ES00")
        {
            var x = new Extras();
            var r = await Caso(f, x, cuenta).EquipoAsync(10, "COD-EQ", Pdf, default);
            Assert.Empty(x.Documentos);
            Assert.Empty(x.Correos);
            return (r.Estado, r.Motivo);
        }

        var base_ = new PagoEquiposTests.Falso().Equipo!;
        Assert.Equal((EstadoPreinscripcion.Cerrada, "ya-pagado"), await Con(new() { Equipo = base_ with { ResultadoTpv = "0000" } }));
        Assert.Equal((EstadoPreinscripcion.Cerrada, "ya-pagado"), await Con(new() { Equipo = base_ with { Transferencia = "10.pdf" } }));
        Assert.Equal((EstadoPreinscripcion.Cerrada, "ya-pagado"), await Con(new() { SeAdelantaElPago = true }));
        Assert.Equal((EstadoPreinscripcion.Cerrada, "no-disponible"), await Con(new() { Equipo = base_ with { IdFederacion = 3 } }));
        Assert.Equal((EstadoPreinscripcion.Cerrada, "no-disponible"), await Con(new(), cuenta: null));
        Assert.Equal((EstadoPreinscripcion.NoExiste, null), await Con(new() { Equipo = base_ with { Cuota = 0 } }));
    }

    [Fact]
    public async Task La_pendiente_dice_como_esta_y_como_se_puede_pagar()
    {
        var (f, x) = (new PagoEquiposTests.Falso(), new Extras());
        Assert.Equal(new PagoPendienteDto(10, 30153, "CTO. EQUIPOS", "LOS DE PRUEBA", 60m, "pendiente", "ES00", true), await Caso(f, x).EquipoPendienteAsync(10, default));
        f.Equipo = f.Equipo! with { Transferencia = "10.pdf" };
        Assert.Equal("en-verificacion", (await Caso(f, x).EquipoPendienteAsync(10, default))!.Estado);
        f.Equipo = f.Equipo with { ResultadoTpv = "0000" };
        Assert.Equal("pagada", (await Caso(f, x).EquipoPendienteAsync(10, default))!.Estado);
        Assert.Null(await Caso(f, x).EquipoPendienteAsync(99, default));
    }

    [Fact]
    public async Task La_Copa_anota_solo_los_equipos_marcados_con_la_clave_de_la_federacion()
    {
        var (f, x) = (new PagoEquiposTests.Falso(), new Extras());

        var r = await Caso(f, x).CopaAsync(28854, new PagarCopaDto(1, [801, 802]), "fed-mad-1", Pdf, default);

        Assert.Equal((EstadoPreinscripcion.Hecha, 320m, true), (r.Estado, r.Valor!.Importe, r.Valor.EmailEnviado));
        Assert.Equal([(801, 160m), (802, 160m)], f.Transferidos);
        Assert.StartsWith("28854-fed1-transferencia-", Assert.Single(x.Documentos).Key, StringComparison.Ordinal);
        var correo = Assert.Single(x.Correos);
        Assert.Equal(("fed@ejemplo.test", "competicion@ejemplo.test"), (correo.Para, correo.Copia));
        Assert.Contains("MADRID 2 (Femenino)", correo.Texto, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, "MAL", new[] { 801 }, EstadoPreinscripcion.DatosIncorrectos)]
    [InlineData(1, "", new[] { 801 }, EstadoPreinscripcion.DatosIncorrectos)]
    [InlineData(1, "FED-MAD-1", new int[0], EstadoPreinscripcion.DatosIncorrectos)]
    [InlineData(1, "FED-MAD-1", new[] { 801, 803 }, EstadoPreinscripcion.Cerrada)]
    [InlineData(9, "FED-MAD-1", new[] { 801 }, EstadoPreinscripcion.DatosIncorrectos)]
    public async Task La_Copa_no_anota_lo_que_no_vale(int federacion, string clave, int[] equipos, EstadoPreinscripcion esperado)
    {
        var (f, x) = (new PagoEquiposTests.Falso(), new Extras());
        Assert.Equal(esperado, (await Caso(f, x).CopaAsync(28854, new PagarCopaDto(federacion, equipos), clave, Pdf, default)).Estado);
        Assert.Empty(f.Transferidos);
        Assert.Empty(x.Documentos);
    }

    [Fact]
    public async Task Una_federacion_sin_clave_en_el_torneo_tiene_que_hablar_con_la_FEP()
    {
        var (f, x) = (new PagoEquiposTests.Falso(), new Extras());
        f.Claves.Clear();
        Assert.Equal("no-disponible", (await Caso(f, x).CopaAsync(28854, new PagarCopaDto(1, [801]), "X", Pdf, default)).Motivo);
    }

    [Fact]
    public async Task En_un_torneo_cancelado_no_se_paga_por_transferencia()
    {
        var (f, x) = (new PagoEquiposTests.Falso { NombreCopa = "COPA DE ESPAÑA (cancelada)" }, new Extras());
        f.Equipo = f.Equipo! with { Torneo = "CTO. EQUIPOS (cancelado)" };

        var pendiente = await Caso(f, x).EquipoPendienteAsync(10, default);
        Assert.Equal(("cancelado", null, false), (pendiente!.Estado, pendiente.Cuenta, pendiente.ConTarjeta));
        var equipo = await Caso(f, x).EquipoAsync(10, "COD-EQ", Pdf, default);
        var copa = await Caso(f, x).CopaAsync(28854, new PagarCopaDto(1, [801]), "FED-MAD-1", Pdf, default);
        Assert.Equal((EstadoPreinscripcion.Cerrada, "cancelado"), (equipo.Estado, equipo.Motivo));
        Assert.Equal((EstadoPreinscripcion.Cerrada, "cancelado"), (copa.Estado, copa.Motivo));
        Assert.Empty(f.Transferidos);
        Assert.Empty(x.Documentos);
    }
}
