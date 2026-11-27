using FEP.Application.Comun;
using FEP.Application.Formacion;

namespace FEP.Application.Tests.Formacion;

/// <summary>Reglas del caso de uso, sin BD: validación de la categoría, hora de Madrid y normalización de las filas.</summary>
public sealed class ObtenerConvocatoriasAbiertasTests
{
    private sealed class RelojFijo(DateTimeOffset madrid) : IReloj
    {
        public DateTimeOffset AhoraUtc => madrid.ToUniversalTime();
        public DateTimeOffset AhoraMadrid => madrid;
        public DateOnly HoyMadrid => DateOnly.FromDateTime(madrid.DateTime);
    }

    private sealed class RepositorioFalso(params ConvocatoriaFormacion[] filas) : IConvocatoriasRepository
    {
        public IReadOnlyCollection<string>? CategoriasPedidas { get; private set; }
        public DateTime? AhoraPedido { get; private set; }

        public Task<IReadOnlyList<ConvocatoriaFormacion>> ObtenerAbiertasAsync(
            IReadOnlyCollection<string> categoriasBd, DateTime ahoraMadrid, CancellationToken ct)
        {
            CategoriasPedidas = categoriasBd;
            AhoraPedido = ahoraMadrid;
            return Task.FromResult<IReadOnlyList<ConvocatoriaFormacion>>(filas);
        }
    }

    // 27/11/2026 12:00 en Madrid (+01:00, invierno) = 11:00 UTC.
    private static readonly DateTimeOffset MediodiaMadrid = new(2026, 11, 27, 12, 0, 0, TimeSpan.FromHours(1));

    [Fact]
    public async Task Sin_categoria_pide_los_tres_grupos()
    {
        var repo = new RepositorioFalso();

        await new ObtenerConvocatoriasAbiertas(repo, new RelojFijo(MediodiaMadrid)).EjecutarAsync(null, default);

        Assert.Equal(CategoriasFormacion.TodosLosValoresBd(), repo.CategoriasPedidas);
    }

    [Theory]
    [InlineData("juez")]
    [InlineData(" JUEZ ")]
    public async Task La_categoria_no_distingue_mayusculas_ni_espacios(string categoria)
    {
        var repo = new RepositorioFalso();

        var resultado = await new ObtenerConvocatoriasAbiertas(repo, new RelojFijo(MediodiaMadrid)).EjecutarAsync(categoria, default);

        Assert.True(resultado.EsValido);
        Assert.Equal(["Juez"], repo.CategoriasPedidas);
    }

    [Fact]
    public async Task Una_categoria_desconocida_es_un_error_de_validacion_y_no_consulta_la_BD()
    {
        var repo = new RepositorioFalso();

        var resultado = await new ObtenerConvocatoriasAbiertas(repo, new RelojFijo(MediodiaMadrid)).EjecutarAsync("tenis", default);

        Assert.False(resultado.EsValido);
        Assert.Equal("categoria", resultado.Error!.Campo);
        Assert.Null(repo.CategoriasPedidas);
    }

    [Fact]
    public async Task Usa_la_hora_de_Madrid_aunque_el_servidor_este_en_UTC()
    {
        var repo = new RepositorioFalso();

        await new ObtenerConvocatoriasAbiertas(repo, new RelojFijo(MediodiaMadrid)).EjecutarAsync(null, default);

        Assert.Equal(new DateTime(2026, 11, 27, 12, 0, 0), repo.AhoraPedido);
    }

    [Fact]
    public async Task Normaliza_las_filas_y_descarta_las_que_no_son_de_ningun_grupo_o_no_tienen_tope()
    {
        var repo = new RepositorioFalso(
            new ConvocatoriaFormacion(" Curso Juez ", "Juez", new DateTime(2026, 12, 10), null, "ON LINE  ", "  ", new DateTime(2026, 12, 1)),
            new ConvocatoriaFormacion("Entrenador", "EntrenadorN2", null, null, null, null, new DateTime(2026, 12, 2)),
            new ConvocatoriaFormacion("Otra", "Seminario", null, null, null, null, new DateTime(2026, 12, 3)),
            new ConvocatoriaFormacion("Sin tope", "Foco", null, null, null, null, null));

        var resultado = await new ObtenerConvocatoriasAbiertas(repo, new RelojFijo(MediodiaMadrid)).EjecutarAsync(null, default);

        var lista = resultado.Valor!;
        Assert.Equal(2, lista.Count);
        Assert.Equal("juez", lista[0].Categoria);
        Assert.Equal("Curso Juez", lista[0].Titulo);
        Assert.Equal("ON LINE", lista[0].Lugar);
        Assert.Null(lista[0].Localidad);
        Assert.Equal(new DateOnly(2026, 12, 10), lista[0].FechaInicio);
        Assert.Equal("monitor", lista[1].Categoria);
        Assert.Equal("EntrenadorN2", lista[1].TipoCurso);
    }
}
