using FEP.Application.Competicion;
using FEP.Application.Comun;

namespace FEP.Application.Tests.Competicion;

/// <summary>Al cierre de la inscripción, el equipo que no llega al mínimo de jugadores/as se cancela y se avisa.</summary>
public sealed class CancelacionEquiposIncompletosTests
{
    private sealed class Falso(DateTimeOffset ahora) : IEquiposIncompletosRepository, IInscripcionesEquiposRepository, IEnvioCorreo, IReloj
    {
        public List<EquipoIncompletoFila> Incompletos { get; } = [];
        public List<(DateTime Desde, DateTime Hasta)> Busquedas { get; } = [];
        public List<int> Eliminados { get; } = [];
        public HashSet<int> YaEliminados { get; } = [];
        public List<CorreoSaliente> Correos { get; } = [];
        public bool Configurado { get; set; } = true;
        public DateTimeOffset AhoraUtc => AhoraMadrid.ToUniversalTime();
        public DateTimeOffset AhoraMadrid => ahora;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(ahora.DateTime);

        public Task<IReadOnlyList<EquipoIncompletoFila>> IncompletosAsync(DateTime desde, DateTime hasta, CancellationToken ct)
        {
            Busquedas.Add((desde, hasta));
            return Task.FromResult<IReadOnlyList<EquipoIncompletoFila>>(Incompletos);
        }

        public Task<bool> EliminarAsync(int id, DateTime ahora, CancellationToken ct)
        {
            if (YaEliminados.Contains(id))
            {
                return Task.FromResult(false);
            }

            Eliminados.Add(id);
            return Task.FromResult(true);
        }

        public Task<InscripcionEquipoFila?> EquipoAsync(int id, CancellationToken ct) => Task.FromResult<InscripcionEquipoFila?>(null);

        public Task<ClubesPreinscritosDatos?> ClubesPreinscritosAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<ClubesPreinscritosDatos?>(null);

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Add(correo);
            return Task.FromResult(true);
        }
    }

    private static readonly DateTimeOffset Ahora = new(2027, 1, 15, 10, 0, 0, TimeSpan.FromHours(1));

    private static CancelacionEquiposIncompletos Caso(Falso f) =>
        new(f, f, f, new OpcionesPreinscripcion { EmailCompeticion = "competicion@ejemplo.test" }, f);

    private static EquipoIncompletoFila Equipo(int id, int jugadores, int minimo, string? email = "equipo@ejemplo.test",
        string? responsable = "club@ejemplo.test") =>
        new(id, 28676, "COPA DE PRUEBA", new DateTime(2027, 1, 15, 9, 45, 0), "M", null, "CLUB UNO", null, 2, "CLUBES",
            jugadores, minimo, email, responsable);

    [Fact]
    public async Task El_que_no_llega_al_minimo_se_elimina_y_se_avisa_al_equipo_al_responsable_y_a_competicion()
    {
        var f = new Falso(Ahora);
        f.Incompletos.Add(Equipo(7, 6, 10));

        var cancelados = await Caso(f).EjecutarAsync(default);

        Assert.Equal([7], cancelados);
        Assert.Equal([7], f.Eliminados);
        Assert.Equal(2, f.Correos.Count);
        var aviso = f.Correos[0];
        Assert.Equal(("equipo@ejemplo.test", "club@ejemplo.test", "competicion@ejemplo.test"), (aviso.Para, aviso.Copia, aviso.ResponderA));
        Assert.Contains("CLUB UNO - Equipo 2", aviso.Asunto, StringComparison.Ordinal);
        Assert.Contains("tenía 6 jugadores/as y el torneo pide al menos 10", aviso.Texto, StringComparison.Ordinal);
        Assert.Contains("15/01/2027 09:45", aviso.Texto, StringComparison.Ordinal);
        Assert.Contains("eliminados", aviso.Texto, StringComparison.Ordinal);
        Assert.Equal("competicion@ejemplo.test", f.Correos[1].Para);
    }

    [Fact]
    public async Task Solo_mira_los_torneos_cerrados_en_la_ultima_semana_y_nunca_antes_de_la_norma()
    {
        var f = new Falso(Ahora);
        await Caso(f).EjecutarAsync(default);
        Assert.Equal((Ahora.DateTime.AddDays(-7), Ahora.DateTime), Assert.Single(f.Busquedas));

        var g = new Falso(new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.FromHours(1)));
        await Caso(g).EjecutarAsync(default);
        Assert.Equal(CancelacionEquiposIncompletos.InicioNorma, Assert.Single(g.Busquedas).Desde);

        var h = new Falso(new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.FromHours(1)));
        Assert.Empty(await Caso(h).EjecutarAsync(default));
        Assert.Empty(h.Busquedas);
    }

    [Fact]
    public async Task No_toca_los_que_llegan_ni_avisa_de_los_que_ya_estaban_eliminados()
    {
        var f = new Falso(Ahora);
        f.Incompletos.AddRange([Equipo(1, 10, 10), Equipo(2, 3, 0), Equipo(3, 2, 8)]);
        f.YaEliminados.Add(3);

        Assert.Empty(await Caso(f).EjecutarAsync(default));
        Assert.Empty(f.Eliminados);
        Assert.Empty(f.Correos);
    }

    [Fact]
    public async Task Sin_email_del_equipo_va_al_responsable_y_sin_correo_configurado_solo_se_elimina()
    {
        var f = new Falso(Ahora);
        f.Incompletos.Add(Equipo(4, 1, 5, email: null));
        await Caso(f).EjecutarAsync(default);
        Assert.Equal(("club@ejemplo.test", null), (f.Correos[0].Para, f.Correos[0].Copia));

        var g = new Falso(Ahora) { Configurado = false };
        g.Incompletos.Add(Equipo(5, 1, 5));
        Assert.Equal([5], await Caso(g).EjecutarAsync(default));
        Assert.Empty(g.Correos);
    }

    [Fact]
    public async Task En_un_torneo_cancelado_no_se_elimina_ni_se_avisa_a_nadie()
    {
        var f = new Falso(Ahora);
        f.Incompletos.Add(Equipo(9, 1, 5) with { Torneo = "COPA DE PRUEBA (cancelada)" });

        Assert.Empty(await Caso(f).EjecutarAsync(default));
        Assert.Empty(f.Eliminados);
        Assert.Empty(f.Correos);
    }
}
