using FEP.Application.Competicion;
using FEP.Application.Comun;
using FEP.Application.Licencias;

namespace FEP.Application.Tests.Competicion;

/// <summary>El código del equipo, al email de la licencia del capitán/a y a ningún otro.</summary>
public sealed class EnvioCodigoEquipoTests
{
    private sealed class Falso : IAlineacionesEquiposRepository, ISolicitudClaveRepository, IEnvioCorreo, IReloj
    {
        public string? Tipo { get; set; } = "J";
        public int? Licencia { get; set; } = 500;
        public bool Configurado { get; set; } = true;
        public Dictionary<(char, int), FichaClaveFila> Fichas { get; } = new()
        {
            [('J', 500)] = new(1, "ANA MARÍA", null, null, "ana.capitana@ejemplo.test"),
            [('T', 500)] = new(2, "LUIS", null, null, "luis@ejemplo.test"),
        };
        public List<CorreoSaliente> Correos { get; } = [];

        public Task<EquipoAlineacionFila?> EquipoAsync(int id, CancellationToken ct) => Task.FromResult(id == 5
            ? new EquipoAlineacionFila(5, 1, "CTO. EQUIPOS", "5-M-1234", "CLUB CINCO", "ANA MARIA PRUEBA", 2031, [], Tipo, Licencia) : null);
        public Task<FichaClaveFila?> FichaAsync(char tipo, int licencia, CancellationToken ct) => Task.FromResult(Fichas.GetValueOrDefault((tipo, licencia)));
        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Add(correo);
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<ParejaGuardadaFila>> GuardadasAsync(int idEquipo, int idTorneo, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<int, string>> CapitanesAsync(int idTorneo, IReadOnlyCollection<int> equipos, CancellationToken ct) => throw new NotSupportedException();
        public Task GuardarAsync(GuardadoAlineacion alineacion, CancellationToken ct) => throw new NotSupportedException();
        public Task<string> ClaveAsync(int idFicha, string nueva, CancellationToken ct) => throw new NotSupportedException();
        public DateTimeOffset AhoraUtc => new(2031, 6, 8, 10, 0, 0, TimeSpan.Zero);
        public DateTimeOffset AhoraMadrid => AhoraUtc.ToOffset(TimeSpan.FromHours(2));
        public DateOnly HoyMadrid => new(2031, 6, 8);
    }

    private static EnvioCodigoEquipo Caso(Falso f) => new(f, new EmailCapitan(f), f, new LimiteEnviosCodigo(f));

    [Fact]
    public async Task Va_al_email_de_la_licencia_del_capitan_y_la_respuesta_no_lleva_el_codigo()
    {
        var f = new Falso();
        var r = await Caso(f).EnviarAsync(5, 500, default);

        Assert.Equal((EstadoAccesoEquipo.Correcto, "an***@ejemplo.test"), (r.Estado, r.Valor!.Email));
        var c = Assert.Single(f.Correos);
        Assert.Equal(("ana.capitana@ejemplo.test", null), (c.Para, c.Copia));
        Assert.Contains("5-M-1234", c.Texto, StringComparison.Ordinal);
        Assert.Contains("30 minutos antes", c.Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task No_sale_ningun_correo_si_la_licencia_no_es_la_del_capitan()
    {
        var f = new Falso();
        var caso = Caso(f);
        Assert.Equal(EstadoAccesoEquipo.NoExiste, (await caso.EnviarAsync(6, 500, default)).Estado);
        Assert.Equal(EstadoAccesoEquipo.DatosIncorrectos, (await caso.EnviarAsync(5, null, default)).Estado);
        Assert.Equal(EstadoAccesoEquipo.CodigoIncorrecto, (await caso.EnviarAsync(5, 501, default)).Estado);
        Assert.Equal("sin-capitan", (await Caso(new Falso { Licencia = 0 }).EnviarAsync(5, 500, default)).Motivo);
        Assert.Empty(f.Correos);
    }

    [Fact]
    public async Task Sin_email_o_sin_correo_lo_dice()
    {
        var f = new Falso();
        f.Fichas[('J', 500)] = new(1, "ANA MARÍA", null, null, " ");
        Assert.Equal((EstadoAccesoEquipo.Cerrada, "sin-email"), await Caso(f).EnviarAsync(5, 500, default) is var r ? (r.Estado, r.Motivo) : default);
        Assert.Equal(EstadoAccesoEquipo.NoEnviado, (await Caso(new Falso { Configurado = false }).EnviarAsync(5, 500, default)).Estado);
    }

    [Fact]
    public async Task Como_mucho_tres_envios_al_dia()
    {
        var f = new Falso();
        var caso = Caso(f);
        for (var i = 0; i < LimiteEnviosClave.Maximo; i++)
        {
            Assert.Equal(EstadoAccesoEquipo.Correcto, (await caso.EnviarAsync(5, 500, default)).Estado);
        }
        Assert.Equal(EstadoAccesoEquipo.Bloqueado, (await caso.EnviarAsync(5, 500, default)).Estado);
        Assert.Equal(LimiteEnviosClave.Maximo, f.Correos.Count);
    }

    /// <summary>El 500 es Ana como jugadora y Luis como técnico: sin tipo en el equipo, decide el nombre.</summary>
    [Fact]
    public async Task Sin_tipo_de_licencia_solo_vale_la_ficha_con_el_nombre_del_capitan()
    {
        var f = new Falso { Tipo = "" };
        await Caso(f).EnviarAsync(5, 500, default);
        Assert.Equal("ana.capitana@ejemplo.test", Assert.Single(f.Correos).Para);

        f.Fichas[('T', 500)] = new(2, "ANA MARIA", null, null, "otra-ana@ejemplo.test");
        Assert.Equal("sin-email", (await Caso(f).EnviarAsync(5, 500, default)).Motivo);
        f.Fichas.Remove(('J', 500));
        f.Fichas[('T', 500)] = new(2, "LUIS", null, null, "luis@ejemplo.test");
        Assert.Equal("sin-email", (await Caso(f).EnviarAsync(5, 500, default)).Motivo);
        Assert.Single(f.Correos);
    }
}
