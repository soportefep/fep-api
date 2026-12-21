using FEP.Application.Competicion;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Tests.Competicion;

/// <summary>Elegir qué jugadores/as puntúan en un equipo, con su código y hasta la fecha límite del torneo.</summary>
public sealed class PuntuaEquipoTests
{
    private sealed class Falso(DateTimeOffset ahora) : IPuntuaEquiposRepository, IReloj
    {
        public EquipoPuntuaFila? Equipo { get; set; }
        public PlazoPuntuaFila? Plazo { get; set; }
        public List<(int Equipo, int[] Licencias)> Guardados { get; } = [];
        public DateTimeOffset AhoraUtc => AhoraMadrid.ToUniversalTime();
        public DateTimeOffset AhoraMadrid => ahora;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(ahora.DateTime);

        public Task<PlazoPuntuaFila?> PlazoAsync(int idTorneo, CancellationToken ct) => Task.FromResult(Plazo);

        public Task<EquipoPuntuaFila?> EquipoAsync(int id, CancellationToken ct) => Task.FromResult(Equipo?.Id == id ? Equipo : null);

        public Task GuardarAsync(int idEquipo, IReadOnlyCollection<int> licencias, CancellationToken ct)
        {
            Guardados.Add((idEquipo, [.. licencias]));
            return Task.CompletedTask;
        }
    }

    private static readonly DateTimeOffset Ahora = new(2027, 3, 10, 12, 0, 0, TimeSpan.FromHours(1));
    private static readonly DateTime Limite = new(2027, 3, 12, 23, 59, 0);

    /// <summary>Dos fijos que puntúan, uno fijo que no y tres que se pueden cambiar (uno marcado); puntúan 3.</summary>
    private static EquipoPuntuaFila Equipo(DateTime? limite = null, int? puntuan = 3, bool variables = true) =>
        new(500, 29906, "CTO. EQUIPOS PRUEBA", "500-M-ABCD", null, "CLUBES", "CLUB UNO", null, 0, limite ?? Limite, puntuan,
        [
            new(1, "Uno Fijo", 300, "S", "N"),
            new(2, "Dos Fijo", 250, "S", "N"),
            new(3, "Tres Fijo No", 240, "N", "N"),
            new(4, "Cuatro", 200, "S", variables ? "S" : "N"),
            new(5, "Cinco", 150, "N", variables ? "S" : "N"),
            new(6, "Seis", 100, "N", variables ? "S" : "N"),
        ]);

    private static (PuntuaEquipo Caso, Falso Falso) Caso(EquipoPuntuaFila? equipo = null)
    {
        var f = new Falso(Ahora) { Equipo = equipo ?? Equipo() };
        return (new PuntuaEquipo(f, new IntentosCodigoEquipo(f), f), f);
    }

    [Fact]
    public async Task Con_el_codigo_da_los_jugadores_de_mas_a_menos_puntos_y_cuantos_puntuan()
    {
        var (caso, _) = Caso();

        var r = await caso.ConsultarAsync(500, " 500-m-abcd ", CancellationToken.None);

        Assert.Equal(EstadoAccesoEquipo.Correcto, r.Estado);
        var dto = r.Valor!;
        Assert.Equal("CLUB UNO", dto.Equipo);
        Assert.True(dto.Abierto);
        Assert.True(dto.Modificable);
        Assert.Equal(3, dto.Requeridos);
        Assert.Equal(new DateTimeOffset(Limite, TimeSpan.FromHours(1)), dto.FechaLimite);
        Assert.Equal([1, 2, 3, 4, 5, 6], dto.Jugadores.Select(j => j.Licencia));
        Assert.Equal([true, true, false, true, false, false], dto.Jugadores.Select(j => j.Puntua));
        Assert.Equal([false, false, false, true, true, true], dto.Jugadores.Select(j => j.Variable));
    }

    [Fact]
    public async Task Con_un_codigo_equivocado_no_da_nada_y_cuenta_el_fallo()
    {
        var (caso, f) = Caso();

        var r = await caso.ConsultarAsync(500, "OTRO", CancellationToken.None);
        var vacio = await caso.ConsultarAsync(500, "  ", CancellationToken.None);
        var otro = await caso.ConsultarAsync(501, "500-M-ABCD", CancellationToken.None);

        Assert.Equal(EstadoAccesoEquipo.CodigoIncorrecto, r.Estado);
        Assert.Null(r.Valor);
        Assert.Equal(EstadoAccesoEquipo.DatosIncorrectos, vacio.Estado);
        Assert.Equal(EstadoAccesoEquipo.NoExiste, otro.Estado);
        Assert.Empty(f.Guardados);
    }

    [Fact]
    public async Task Cinco_codigos_equivocados_bloquean_el_equipo()
    {
        var (caso, _) = Caso();
        for (var i = 0; i < IntentosClave.Maximo; i++)
        {
            await caso.ConsultarAsync(500, "MAL", CancellationToken.None);
        }

        var r = await caso.ConsultarAsync(500, "500-M-ABCD", CancellationToken.None);

        Assert.Equal(EstadoAccesoEquipo.Bloqueado, r.Estado);
    }

    [Fact]
    public async Task Guarda_los_marcados_y_devuelve_como_queda()
    {
        var (caso, f) = Caso();

        var r = await caso.GuardarAsync(500, new GuardarPuntuaDto("500-M-ABCD", [6, 6]), CancellationToken.None);

        Assert.Equal(EstadoAccesoEquipo.Correcto, r.Estado);
        var (equipo, licencias) = Assert.Single(f.Guardados);
        Assert.Equal(500, equipo);
        Assert.Equal([6], licencias);
        Assert.Equal([1, 2, 6], r.Valor!.Jugadores.Where(j => j.Puntua).Select(j => j.Licencia));
    }

    [Theory]
    [InlineData(new int[0], "has dejado 2")]
    [InlineData(new[] { 4, 5 }, "has dejado 4")]
    public async Task No_guarda_si_no_puntuan_los_que_tienen_que_puntuar(int[] licencias, string texto)
    {
        var (caso, f) = Caso();

        var r = await caso.GuardarAsync(500, new GuardarPuntuaDto("500-M-ABCD", licencias), CancellationToken.None);

        Assert.Equal(EstadoAccesoEquipo.DatosIncorrectos, r.Estado);
        Assert.Contains("Tienen que puntuar 3", r.Mensaje, StringComparison.Ordinal);
        Assert.Contains(texto, r.Mensaje, StringComparison.Ordinal);
        Assert.Empty(f.Guardados);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(99)]
    public async Task No_deja_marcar_a_un_fijo_ni_a_alguien_de_fuera(int licencia)
    {
        var (caso, f) = Caso();

        var r = await caso.GuardarAsync(500, new GuardarPuntuaDto("500-M-ABCD", [licencia]), CancellationToken.None);

        Assert.Equal(EstadoAccesoEquipo.DatosIncorrectos, r.Estado);
        Assert.Empty(f.Guardados);
    }

    [Fact]
    public async Task Pasada_la_fecha_limite_se_ve_pero_no_se_guarda()
    {
        var (caso, f) = Caso(Equipo(limite: new DateTime(2027, 3, 10, 11, 59, 0)));

        var ver = await caso.ConsultarAsync(500, "500-M-ABCD", CancellationToken.None);
        var r = await caso.GuardarAsync(500, new GuardarPuntuaDto("500-M-ABCD", [4]), CancellationToken.None);

        Assert.False(ver.Valor!.Abierto);
        Assert.Equal(EstadoAccesoEquipo.Cerrada, r.Estado);
        Assert.Equal(PuntuaEquipo.PlazoCerrado, r.Motivo);
        Assert.Contains("10/03/2027 a las 11:59", r.Mensaje, StringComparison.Ordinal);
        Assert.Empty(f.Guardados);
    }

    [Fact]
    public async Task Sin_fecha_limite_o_con_todos_fijados_no_se_guarda()
    {
        var sinPlazo = new Falso(Ahora) { Equipo = Equipo() with { FechaLimite = null } };
        var fijados = new Falso(Ahora) { Equipo = Equipo(variables: false) };

        var r1 = await new PuntuaEquipo(sinPlazo, new IntentosCodigoEquipo(sinPlazo), sinPlazo)
            .GuardarAsync(500, new GuardarPuntuaDto("500-M-ABCD", []), CancellationToken.None);
        var r2 = await new PuntuaEquipo(fijados, new IntentosCodigoEquipo(fijados), fijados)
            .GuardarAsync(500, new GuardarPuntuaDto("500-M-ABCD", []), CancellationToken.None);

        Assert.Equal(PuntuaEquipo.SinPlazo, r1.Motivo);
        Assert.Equal(PuntuaEquipo.Fijados, r2.Motivo);
        Assert.Empty(sinPlazo.Guardados);
        Assert.Empty(fijados.Guardados);
    }

    [Fact]
    public async Task Si_el_desglose_no_dice_cuantos_valen_los_que_ya_puntuan_y_nunca_mas_que_los_jugadores()
    {
        var (sinDesglose, _) = Caso(Equipo(puntuan: null));
        var (muchos, _) = Caso(Equipo(puntuan: 10));

        Assert.Equal(3, (await sinDesglose.ConsultarAsync(500, "500-M-ABCD", CancellationToken.None)).Valor!.Requeridos);
        Assert.Equal(6, (await muchos.ConsultarAsync(500, "500-M-ABCD", CancellationToken.None)).Valor!.Requeridos);
    }

    [Fact]
    public async Task El_plazo_del_torneo_dice_si_sigue_abierto()
    {
        var f = new Falso(Ahora) { Plazo = new PlazoPuntuaFila(29906, Limite) };
        var caso = new PuntuaEquipo(f, new IntentosCodigoEquipo(f), f);

        var abierto = await caso.PlazoAsync(29906, CancellationToken.None);
        f.Plazo = new PlazoPuntuaFila(29906, null);
        var sinFecha = await caso.PlazoAsync(29906, CancellationToken.None);
        f.Plazo = null;
        var noExiste = await caso.PlazoAsync(29906, CancellationToken.None);

        Assert.True(abierto!.Abierto);
        Assert.False(sinFecha!.Abierto);
        Assert.Null(sinFecha.FechaLimite);
        Assert.Null(noExiste);
    }
}
