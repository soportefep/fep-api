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

    private sealed class RelojFijo(DateTimeOffset madrid) : IReloj
    {
        public DateTimeOffset AhoraUtc => madrid.ToUniversalTime();
        public DateTimeOffset AhoraMadrid => madrid;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(madrid.DateTime);
    }

    private sealed class Falso : IPreinscripcionesRepository, IDocumentosPreinscripcion, IEnvioCorreo
    {
        public DateTime? Fin { get; init; } = new(2026, 12, 20, 14, 0, 0);
        public string Preinscripcion { get; init; } = "S";
        public string[] Participantes { get; init; } = ["1111111"];
        public HashSet<string> YaPreinscritos { get; } = [];
        public List<NuevaPreinscripcion> Guardadas { get; } = [];
        public Dictionary<string, byte[]> Documentos { get; } = [];
        public List<CorreoSaliente> Correos { get; } = [];
        public bool FallaDocumento { get; init; }

        public Task<TorneoPreinscripcionFila?> TorneoAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult(idTorneo == 30153
                ? new TorneoPreinscripcionFila(30153, "CTO. EQUIPOS VETERANOS", "S", Preinscripcion, "CLUBES ", Fin, Participantes,
                    Participantes.Any(p => p is "0012345" or "0011111"))   // como la BD: algún participante es un club
                : idTorneo == 30154 ? new TorneoPreinscripcionFila(30154, "LIGA", "S", "S", "AUTONOMICA", Fin, []) : null);

        public Task<IReadOnlyList<CategoriaPreinscripcionFila>> CategoriasAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CategoriaPreinscripcionFila>>([
                new("F", "Cat35", 185m, 2), new("M", "CAT40", 185m, 3), new("F", "Cat35", 185m, 2), new("M", "CAT45", 150m, 0)]);

        public Task<IReadOnlyList<ClubFila>> ClubesAsync(int idTorneo, bool todos, bool soloRenovados, int anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubFila>>(todos
                ? [new("0012345", "Club Ñandú"), new("0011111", "club alfa"), new("1111111", "TODOS")]
                : soloRenovados ? [new("0011111", "club alfa")] : [new("0012345", "Club Ñandú")]);

        public Task<bool> YaPreinscritoAsync(int idTorneo, string idClub, CancellationToken ct) => Task.FromResult(YaPreinscritos.Contains(idClub));

        public Task<bool> CodigoUsadoAsync(int idTorneo, string codigo, CancellationToken ct) => Task.FromResult(false);

        public async Task<int> GuardarAsync(NuevaPreinscripcion p, Func<int, Task<string>> guardarAutorizacion, CancellationToken ct)
        {
            await guardarAutorizacion(900).ConfigureAwait(false);
            Guardadas.Add(p);
            return 900;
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
            return Task.FromResult(true);
        }
    }

    private static PreinscripcionClub Caso(Falso f, DateTimeOffset? ahora = null) =>
        new(f, f, f, new OpcionesPreinscripcion { EmailCompeticion = "competicion@ejemplo.test", UrlPago = "https://pago.test/?Id=" }, new RelojFijo(ahora ?? Ahora));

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
        Assert.Equal(["M-CAT40", "F-CAT35"], dto.Categorias.Select(c => c.Clave));      // sin la de máximo 0 ni repetidas
        Assert.Equal(3, dto.Categorias[0].MaxEquipos);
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

        var r = await Caso(f).PreinscribirAsync(30153, Datos(), Pdf, default);
        Assert.Equal(EstadoPreinscripcion.Cerrada, r.Estado);
        Assert.Empty(f.Guardadas);
    }

    [Fact]
    public async Task Un_torneo_que_no_es_por_clubes_no_existe_para_la_preinscripcion()
    {
        Assert.Null(await Caso(new Falso()).FormularioAsync(30154, default));
        Assert.Equal(EstadoPreinscripcion.NoExiste, (await Caso(new Falso()).PreinscribirAsync(30154, Datos(), Pdf, default)).Estado);
    }

    [Fact]
    public async Task Preinscribe_con_el_importe_de_cada_categoria_guarda_el_pdf_y_avisa_por_email()
    {
        var f = new Falso();

        var r = await Caso(f).PreinscribirAsync(30153, Datos(), Pdf, default);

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
    }

    [Fact]
    public async Task En_un_torneo_abierto_un_club_sin_alta_en_la_FEP_no_se_preinscribe_y_se_le_manda_a_su_federacion()
    {
        var f = new Falso();
        var r = await Caso(f).PreinscribirAsync(30153, Datos(club: null, libre: "Club Nuevo"), Pdf, default);

        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, r.Estado);
        Assert.Equal(PreinscripcionClub.ClubSinAlta, r.Mensaje);
        Assert.Empty(f.Guardadas);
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
    public async Task En_un_torneo_cerrado_no_vale_un_club_de_fuera_de_la_lista()
    {
        var f = new Falso { Participantes = ["0012345"] };

        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await Caso(f).PreinscribirAsync(30153, Datos(club: null, libre: "Club Nuevo"), Pdf, default)).Estado);
        Assert.Equal(EstadoPreinscripcion.DatosIncorrectos, (await Caso(f).PreinscribirAsync(30153, Datos(club: "0011111"), Pdf, default)).Estado);
        Assert.Empty(f.Guardadas);
    }

    [Fact]
    public async Task Un_club_ya_preinscrito_no_se_preinscribe_otra_vez()
    {
        var f = new Falso();
        f.YaPreinscritos.Add("0012345");

        var r = await Caso(f).PreinscribirAsync(30153, Datos(), Pdf, default);

        Assert.Equal(EstadoPreinscripcion.YaPreinscrito, r.Estado);
        Assert.Equal("ya-preinscrito", r.Motivo);
        Assert.Empty(f.Guardadas);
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

        var r = await Caso(f).PreinscribirAsync(30153, datos, pdf, default);

        Assert.True(r.Estado == EstadoPreinscripcion.DatosIncorrectos, caso);
        Assert.False(string.IsNullOrWhiteSpace(r.Mensaje));
        Assert.Empty(f.Guardadas);
        Assert.Empty(f.Correos);
    }

    [Fact]
    public async Task Si_no_se_puede_guardar_el_pdf_no_queda_nada_ni_se_manda_email()
    {
        var f = new Falso { FallaDocumento = true };

        await Assert.ThrowsAsync<IOException>(() => Caso(f).PreinscribirAsync(30153, Datos(), Pdf, default));

        Assert.Empty(f.Guardadas);
        Assert.Empty(f.Correos);
    }
}
