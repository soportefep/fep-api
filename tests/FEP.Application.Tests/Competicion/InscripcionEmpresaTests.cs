using System.Text;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;

namespace FEP.Application.Tests.Competicion;

/// <summary>Inscripción de una empresa en un torneo de empresas (antes Empr_Equipos*.asp y Empr_Parejas*.asp).</summary>
public sealed class InscripcionEmpresaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 10, 12, 0, 0, TimeSpan.FromHours(1));
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7\n%prueba\n");

    private sealed class RelojFijo(DateTimeOffset madrid) : IReloj
    {
        public DateTimeOffset AhoraUtc => madrid.ToUniversalTime();
        public DateTimeOffset AhoraMadrid => madrid;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(madrid.DateTime);
    }

    private sealed class Falso : IInscripcionesEmpresaRepository, IDocumentosPreinscripcion, IEnvioCorreo
    {
        public DateTime? Cierre { get; init; } = new(2026, 12, 20, 14, 0, 0);
        public List<NuevaInscripcionEmpresa> Guardadas { get; } = [];
        public Dictionary<string, byte[]> Documentos { get; } = [];
        public List<CorreoSaliente> Correos { get; } = [];

        public Task<TorneoEmpresaFila?> TorneoAsync(int idTorneo, CancellationToken ct) => Task.FromResult(idTorneo switch
        {
            40001 => new TorneoEmpresaFila(40001, "CTO. ESPAÑA EMPRESAS", "S", "S", "EQUIPOS ", "ABSOLUTO", Cierre, 0, "2026"),
            40002 => new TorneoEmpresaFila(40002, "CTO. EQUIPOS", "S", "N", "EQUIPOS", "ABSOLUTO", Cierre, 0, "2026"),
            _ => (TorneoEmpresaFila?)null,
        });

        public Task<IReadOnlyList<DesgloseEmpresaFila>> DesgloseAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DesgloseEmpresaFila>>([new("M", 8, 10), new("F", 1, 99)]);

        public Task<IReadOnlyList<FichaEmpresaFila>> FichasPorLicenciaAsync(IReadOnlyCollection<int> licencias, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<FichaEmpresaFila>>([.. licencias.Where(l => l < 900).Select(l =>
                new FichaEmpresaFila(l * 10, l, l == 555 ? "T-123" : null, "JUG", "UNO", "DOS", $"{l}X", new DateTime(1990, 1, 1), "600000000", "j@x.es"))]);

        public Task<IReadOnlyList<FichaEmpresaFila>> FichasPorDniAsync(IReadOnlyCollection<string> dnis, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<FichaEmpresaFila>>(dnis.Contains("12345678Z")
                ? [new FichaEmpresaFila(77, null, null, "ANA", "SIN", "LICENCIA", "12345678-z", new DateTime(1985, 5, 5), "611111111", "ana@x.es")]
                : []);

        public Task<bool> CodigoUsadoAsync(int idTorneo, string codigo, CancellationToken ct) => Task.FromResult(false);

        public async Task<EmpresaGuardada> GuardarAsync(NuevaInscripcionEmpresa e, Func<int, Task<string>>? guardarJustificante, CancellationToken ct)
        {
            if (guardarJustificante is not null)
            {
                await guardarJustificante(700).ConfigureAwait(false);
            }

            Guardadas.Add(e);
            return new EmpresaGuardada(700, 8000);
        }

        public Task GuardarAsync(string nombre, byte[] contenido, CancellationToken ct)
        {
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

    private static InscripcionEmpresa Caso(Falso f, bool conPasarela = true) => new(
        f, f, f, new OpcionesInscripcionEmpresas(), new OpcionesPreinscripcion(), new RelojFijo(Ahora),
        conPasarela ? new OpcionesPagoInscripcion { UrlRedsys = "https://sis-t.redsys.es:25443/sis/realizarPago", CodigoComercio = "999008881", Terminal = "1", Clave = "sq7HjrUOBfKmC576ILgskD5srU870gJ7", UrlNotificacion = "https://api/x", UrlWeb = "https://web/" } : null);

    private static JugadorEmpresaDto ConLicencia(int licencia, int? pareja = null, bool vinculado = true) =>
        new(licencia, null, null, null, null, null, null, null, "L", vinculado, false, pareja);

    private static InscribirEmpresaDto Datos(string genero, string fp, params JugadorEmpresaDto[] jugadores) =>
        new("ACME S.L.", "B-12.345.678", "C/ Mayor 1", "28001", "Madrid", "Pepa Pérez", "pepa@acme.es", "600 123 456", genero, fp, true, jugadores);

    private static JugadorEmpresaDto[] Ocho() => [.. Enumerable.Range(101, 8).Select(l => ConLicencia(l))];

    [Fact]
    public async Task Solo_hay_formulario_en_los_torneos_de_empresas()
    {
        var f = await Caso(new Falso()).FormularioAsync(40001, CancellationToken.None);
        Assert.NotNull(f);
        Assert.True(f.Abierta);
        Assert.True(f.PagoConTarjeta);
        Assert.Equal((8, 10, 150m, 25m), (f.Modalidades[0].Minimo, f.Modalidades[0].Maximo, f.Modalidades[0].PrecioBase, f.Modalidades[0].PrecioPorUnidad));
        Assert.Null(await Caso(new Falso()).FormularioAsync(40002, CancellationToken.None));
        Assert.Null(await Caso(new Falso()).FormularioAsync(1, CancellationToken.None));
    }

    [Fact]
    public async Task Un_equipo_masculino_paga_150_mas_25_por_jugador_mas_IVA()
    {
        var falso = new Falso();
        var r = await Caso(falso).InscribirAsync(40001, Datos("M", "P", Ocho()), null, null, CancellationToken.None);

        Assert.Equal(EstadoInscripcionEmpresa.Hecha, r.Estado);
        Assert.Equal((350m, 423.5m, "P", "https://web/pago-equipos?empresa=700"), (r.Valor!.Precio, r.Valor.Importe, r.Valor.FormaPago, r.Valor.UrlPago));
        var g = Assert.Single(falso.Guardadas);
        Assert.Equal(("B12345678", "M", 8), (g.Cif, g.Genero, g.Jugadores.Count));
        Assert.StartsWith("40001-M-", g.Codigo, StringComparison.Ordinal);
        Assert.Contains(g.Codigo, Assert.Single(falso.Correos).Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Las_parejas_pagan_100_cada_una_y_quien_no_tiene_licencia_se_inscribe_con_sus_datos()
    {
        var falso = new Falso();
        var nueva = new JugadorEmpresaDto(null, "98765432m", "eva", "gómez", "ruiz", new DateOnly(1990, 3, 3), "622222222", "eva@x.es", "M", false, true, 1);
        var conFicha = new JugadorEmpresaDto(null, "12345678Z", "Ana", "Sin", "Licencia", new DateOnly(1985, 5, 5), "611111111", "ana@x.es", "S", true, false, 2);
        var r = await Caso(falso).InscribirAsync(40001, Datos("F", "T", ConLicencia(101, 1), nueva, conFicha, ConLicencia(102, 2, false)), Pdf, "j.pdf", CancellationToken.None);

        Assert.Equal(EstadoInscripcionEmpresa.Hecha, r.Estado);
        Assert.Equal((200m, 242m, 2, null), (r.Valor!.Precio, r.Valor.Importe, r.Valor.Jugadores, r.Valor.UrlPago));
        var g = Assert.Single(falso.Guardadas);
        Assert.Equal((null, null, "EVA"), (g.Jugadores[1].IdFicha, g.Jugadores[1].Licencia, g.Jugadores[1].Nombre));   // sin ficha: se crea
        Assert.Equal((77, null), (g.Jugadores[2].IdFicha, g.Jugadores[2].Licencia));                                    // ficha sin licencia
        Assert.True(falso.Documentos.ContainsKey("700-justificante-empresa.pdf"));
    }

    [Theory]
    [InlineData("pocos")]
    [InlineData("tecnico")]
    [InlineData("repetido")]
    [InlineData("no-existe")]
    [InlineData("sin-justificante")]
    [InlineData("pareja-sin-empresa")]
    [InlineData("pareja-incompleta")]
    public async Task No_inscribe_lo_que_no_vale(string caso)
    {
        var falso = new Falso();
        var ocho = Ocho();
        var datos = caso switch
        {
            "pocos" => Datos("M", "P", ocho[..7]),
            "tecnico" => Datos("M", "P", [.. ocho[..7], ConLicencia(555)]),
            "repetido" => Datos("M", "P", [.. ocho[..7], ConLicencia(101)]),
            "no-existe" => Datos("M", "P", [.. ocho[..7], ConLicencia(999)]),
            "sin-justificante" => Datos("M", "T", ocho),
            "pareja-sin-empresa" => Datos("F", "P", ConLicencia(101, 1, false), ConLicencia(102, 1, false)),
            _ => Datos("F", "P", ConLicencia(101, 1), ConLicencia(102, 1), ConLicencia(103, 2)),
        };
        var r = await Caso(falso).InscribirAsync(40001, datos, null, null, CancellationToken.None);

        Assert.Equal(EstadoInscripcionEmpresa.DatosIncorrectos, r.Estado);
        Assert.Empty(falso.Guardadas);
    }

    [Fact]
    public async Task Cerrada_o_sin_pasarela()
    {
        var cerrada = new Falso { Cierre = new DateTime(2026, 12, 1) };
        Assert.Equal(EstadoInscripcionEmpresa.Cerrada, (await Caso(cerrada).InscribirAsync(40001, Datos("M", "P", Ocho()), null, null, CancellationToken.None)).Estado);

        var sinPasarela = new Falso();
        var r = await Caso(sinPasarela, conPasarela: false).InscribirAsync(40001, Datos("M", "P", Ocho()), null, null, CancellationToken.None);
        Assert.Equal(EstadoInscripcionEmpresa.DatosIncorrectos, r.Estado);
        Assert.Contains("transferencia", r.Mensaje, StringComparison.Ordinal);
    }
}
