using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;

namespace FEP.Application.Tests.Competicion;

/// <summary>
/// Los equipos inscritos solo se publican tras el cierre de la inscripción de equipos (o al empezar el torneo); antes,
/// cada club ve los suyos con la clave de su preinscripción.
/// </summary>
public sealed class PublicacionEquiposTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 10, 12, 0, 0, TimeSpan.FromHours(1));

    private sealed class RelojFijo(DateTimeOffset madrid) : IReloj
    {
        public DateTimeOffset AhoraUtc => madrid.ToUniversalTime();
        public DateTimeOffset AhoraMadrid => madrid;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(madrid.DateTime);
    }

    private sealed class Torneos(DateTime? cierre, DateTime? inicio) : ITorneoCompeticionRepository
    {
        public Task<InscritosTorneoDatos?> InscritosAsync(int idPrueba, CancellationToken ct) => Task.FromResult<InscritosTorneoDatos?>(null);

        public Task<CuadrosTorneoDatos?> CuadrosAsync(int idPrueba, CancellationToken ct) => Task.FromResult<CuadrosTorneoDatos?>(null);

        public Task<EquiposTorneoDatos?> EquiposAsync(int idPrueba, CancellationToken ct) => Task.FromResult<EquiposTorneoDatos?>(new(
            new(idPrueba, "S", null, "EQUIPOS", "VETERANOS", inicio, cierre),
            [new(1, "M", null, "Club Uno", 10m)],
            [new(1, "Ana", "Prueba", null, "MAD", 5m)],
            Coaches: [new(1, 2, "PEPE COACH", true, false, true), new(1, 1, "LUISA COACH", true, true, false), new(1, 3, "  ", false, false, false),
                new(99, 1, "DE OTRO EQUIPO", true, true, true)]));
    }

    private sealed class Preinscripciones : IAccesoClubRepository
    {
        public DateTime? Cierre { get; init; } = new(2026, 12, 20, 23, 59, 0);

        public Task<PreinscripcionesTorneo?> PreinscripcionesAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult(idTorneo == 30153
                ? new PreinscripcionesTorneo("CTO. EQUIPOS", "S", new DateTime(2027, 1, 10), Cierre,
                    [new(1, "Club Uno", "CLUB-1122026-123456"), new(2, "Club Dos", "CLUB-2122026-654321"), new(3, "Sin clave", null)])
                : null);

        public Task<IReadOnlyList<InscripcionEquipoFila>> EquiposAsync(int idTorneo, int idAcceso, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<InscripcionEquipoFila>>(idAcceso switch
            {
                1 => [
                    new(10, idTorneo, null, null, null, null, "M", null, "Club Uno", null, 1, null, "ANA PRUEBA", false, ["ANA PRUEBA", " LUIS PRUEBA "]),
                    new(11, idTorneo, null, null, null, null, "F", "Las de Uno", "Club Uno", null, 2, null, null, false, [])],
                2 => [new(20, idTorneo, null, null, null, null, "M", null, "Club Dos", null, null, null, null, false, ["PEPE DOS"])],
                _ => [],
            });
    }

    private static AccesoClub Acceso(Preinscripciones? repo = null, DateTimeOffset? ahora = null)
    {
        var reloj = new RelojFijo(ahora ?? Ahora);
        return new(repo ?? new Preinscripciones(), new IntentosClaveClub(reloj), reloj);
    }

    [Theory]
    [InlineData("2026-12-20T23:59", null, false)]          // abierta
    [InlineData("2026-12-10T12:00", null, true)]           // justo al cerrar
    [InlineData("2026-12-01T00:00", null, true)]           // cerrada
    [InlineData("2026-12-20T23:59", "2026-12-10", true)]   // ha empezado el torneo
    [InlineData(null, null, true)]                         // sin plazo
    public void Se_publican_solo_tras_el_cierre_o_al_empezar(string? cierre, string? inicio, bool publicados) =>
        Assert.Equal(publicados, PublicacionInscritos.Publicados(
            cierre is null ? null : DateTime.Parse(cierre, System.Globalization.CultureInfo.InvariantCulture),
            inicio is null ? null : DateOnly.Parse(inicio, System.Globalization.CultureInfo.InvariantCulture),
            Ahora.DateTime));

    [Fact]
    public async Task Con_la_inscripcion_abierta_el_listado_publico_solo_dice_que_equipos_hay()
    {
        var consulta = new ConsultarCompeticionTorneo(new Torneos(new DateTime(2026, 12, 20), new DateTime(2027, 1, 10)), new RelojFijo(Ahora));

        var dto = await consulta.EquiposAsync(30153, default);

        Assert.NotNull(dto);
        Assert.False(dto.Publicado);
        var e = Assert.Single(Assert.Single(dto.Grupos).Equipos);
        Assert.Equal((1, "Club Uno"), (e.Id, e.Nombre));
        Assert.Empty(e.Jugadores);
        Assert.Empty(e.Coaches!);
        Assert.Null(e.Puntos);
        Assert.Null(e.Capitan);
    }

    [Fact]
    public async Task Tras_el_cierre_el_listado_publico_tiene_los_equipos()
    {
        var consulta = new ConsultarCompeticionTorneo(new Torneos(new DateTime(2026, 12, 1), new DateTime(2027, 1, 10)), new RelojFijo(Ahora));

        var dto = await consulta.EquiposAsync(30153, default);

        Assert.NotNull(dto);
        Assert.True(dto.Publicado);
        Assert.Single(dto.Grupos);
    }

    [Fact]
    public async Task Cada_equipo_lleva_sus_coach_en_su_orden_y_sin_los_que_no_tienen_nombre()
    {
        var consulta = new ConsultarCompeticionTorneo(new Torneos(new DateTime(2026, 12, 1), new DateTime(2027, 1, 10)), new RelojFijo(Ahora));

        var equipo = Assert.Single(Assert.Single((await consulta.EquiposAsync(30153, default))!.Grupos).Equipos);

        Assert.Equal(
            [new CoachEquipoDto("LUISA COACH", true, true, false, 1), new CoachEquipoDto("PEPE COACH", true, false, true, 2)],
            equipo.Coaches);
    }

    [Fact]
    public async Task Con_su_clave_el_club_ve_solo_sus_equipos()
    {
        var r = await Acceso().EquiposAsync(30153, new AccesoClubDto("  club-1122026-123456 "), default);

        Assert.Equal(EstadoAccesoClub.Correcto, r.Estado);
        var club = r.Valor!;
        Assert.Equal("Club Uno", club.Club);
        Assert.Equal("CTO. EQUIPOS", club.Torneo);
        Assert.True(club.Abierta);
        Assert.Equal([10, 11], club.Equipos.Select(e => e.Id));
        Assert.Equal("Club Uno - Equipo 1", club.Equipos[0].Nombre);
        Assert.Equal("Las de Uno", club.Equipos[1].Nombre);
        Assert.Equal("Masculino", club.Equipos[0].Genero);
        Assert.Equal(["ANA PRUEBA", "LUIS PRUEBA"], club.Equipos[0].Jugadores);
        Assert.All(club.Equipos, e => Assert.True(e.SePuedeCambiar));
    }

    [Fact]
    public async Task Tras_el_cierre_el_club_ve_sus_equipos_pero_ya_no_se_pueden_cambiar()
    {
        var r = await Acceso(new Preinscripciones { Cierre = new DateTime(2026, 12, 1) }).EquiposAsync(30153, new AccesoClubDto("CLUB-2122026-654321"), default);

        Assert.Equal(EstadoAccesoClub.Correcto, r.Estado);
        Assert.False(r.Valor!.Abierta);
        Assert.False(Assert.Single(r.Valor.Equipos).SePuedeCambiar);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Sin_clave_son_datos_incorrectos(string? clave) =>
        Assert.Equal(EstadoAccesoClub.DatosIncorrectos, (await Acceso().EquiposAsync(30153, new AccesoClubDto(clave), default)).Estado);

    [Fact]
    public async Task Un_torneo_que_no_existe_da_no_existe() =>
        Assert.Equal(EstadoAccesoClub.NoExiste, (await Acceso().EquiposAsync(999, new AccesoClubDto("CLUB-1122026-123456"), default)).Estado);

    [Fact]
    public async Task Una_clave_equivocada_no_da_nada_y_muchas_bloquean_el_torneo()
    {
        var acceso = Acceso();

        var r = await acceso.EquiposAsync(30153, new AccesoClubDto("CLUB-1122026-000000"), default);
        Assert.Equal(EstadoAccesoClub.ClaveIncorrecta, r.Estado);
        Assert.Null(r.Valor);

        for (var i = 1; i < IntentosClaveClub.Maximo; i++)
        {
            await acceso.EquiposAsync(30153, new AccesoClubDto("MAL"), default);
        }

        // Bloqueado aunque ahora la clave sea buena.
        Assert.Equal(EstadoAccesoClub.Bloqueado, (await acceso.EquiposAsync(30153, new AccesoClubDto("CLUB-1122026-123456"), default)).Estado);
    }
}
