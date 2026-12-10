using FEP.Application.Contenidos;
using FEP.Application.Federacion;
using FEP.Application.Integraciones;
using FEP.Application.Territorios;

namespace FEP.Application.Tests.Territorios;

/// <summary>Reglas de territorios: validación de la comunidad, limpieza de textos y forma de la fachada Legacy.</summary>
public sealed class TerritoriosTests
{
    private sealed class RepositorioFalso : ITerritoriosRepository, IFederacionesRepository
    {
        public int? ComunidadPedida { get; private set; } = -1;

        public Task<IReadOnlyList<Pais>> ObtenerPaisesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Pais>>([new(1, "España  ")]);

        public Task<IReadOnlyList<Comunidad>> ObtenerComunidadesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Comunidad>>([new(13, "Madrid")]);

        public Task<IReadOnlyList<Provincia>> ObtenerProvinciasAsync(int? idComunidad, CancellationToken ct)
        {
            ComunidadPedida = idComunidad;
            return Task.FromResult<IReadOnlyList<Provincia>>([new(28, " Madrid ", 13)]);
        }

        public Task<IReadOnlyList<FederacionFila>> ObtenerFederacionesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<FederacionFila>>([new(0, "FEP ", " FEP", 0)]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public async Task Una_comunidad_fuera_de_1_a_99_es_un_error_y_no_consulta(int comunidad)
    {
        var repo = new RepositorioFalso();

        var resultado = await new ConsultarTerritorios(repo).ProvinciasAsync(comunidad, default);

        Assert.False(resultado.EsValido);
        Assert.Equal(-1, repo.ComunidadPedida);
    }

    [Fact]
    public async Task Las_superficies_nuevas_recortan_los_textos()
    {
        var repo = new RepositorioFalso();
        var casoDeUso = new ConsultarTerritorios(repo);

        Assert.Equal("España", (await casoDeUso.PaisesAsync(default))[0].Nombre);
        Assert.Equal("Madrid", (await casoDeUso.ProvinciasAsync(null, default)).Valor![0].Nombre);
        Assert.Equal("FEP", (await new ConsultarFederaciones(repo, new OpcionesContenidos()).FederacionesAsync(default))[0].Abreviatura);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("0", null)]
    [InlineData(" 13 ", 13)]
    public async Task Legacy_interpreta_comunidad_como_la_API_antigua(string? comunidad, int? esperada)
    {
        var repo = new RepositorioFalso();

        var resultado = await new TerritoriosLegacy(repo, repo).ProvinciasAsync(comunidad, default);

        Assert.True(resultado.EsValido);
        Assert.Equal(esperada, repo.ComunidadPedida);
    }

    [Fact]
    public async Task Legacy_rechaza_una_comunidad_no_numerica_en_lugar_de_fallar()
    {
        var resultado = await new TerritoriosLegacy(new RepositorioFalso(), new RepositorioFalso()).ProvinciasAsync("abc", default);

        Assert.False(resultado.EsValido);
    }

    [Fact]
    public async Task Legacy_devuelve_los_textos_tal_cual_como_el_ASP()
    {
        var repo = new RepositorioFalso();

        var paises = await new TerritoriosLegacy(repo, repo).PaisesAsync(default);

        Assert.Equal("100", paises.Resultado);
        Assert.Equal("España  ", paises.Paises[0].Paises);
    }
}
