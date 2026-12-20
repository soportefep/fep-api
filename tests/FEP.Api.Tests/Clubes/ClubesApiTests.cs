using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Clubes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Clubes;

/// <summary>Cara nueva de clubes: datos sin alterar, coordenadas numéricas, paginación y errores.</summary>
public sealed class ClubesApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private sealed class Falso : IClubesRepository
    {
        public FiltroClubes? UltimoFiltro { get; private set; }

        private static readonly ClubFila Club1 = new(
            "0280001", " Club de Pádel Ejemplo ", 28, "Madrid", "Madrid", "Calle Inventada 1", "28001", "900000001",
            "info@topclub.test", "https://club1.example", "40.4168", "-3.7038");

        public Task<(int Total, IReadOnlyList<ClubFila> Filas)> BuscarAsync(FiltroClubes filtro, int saltar, int limite, CancellationToken ct)
        {
            UltimoFiltro = filtro;
            return Task.FromResult<(int, IReadOnlyList<ClubFila>)>((1, [Club1]));
        }

        public Task<IReadOnlyDictionary<string, string?>> RenovacionesAsync(IReadOnlyCollection<string> idsClub, int anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, string?>>(new Dictionary<string, string?> { ["0280001"] = "S" });

        public Task<(ClubDetalleFila? Club, IReadOnlyList<string> Fotos)> DetalleAsync(string idClub, CancellationToken ct) =>
            Task.FromResult<(ClubDetalleFila?, IReadOnlyList<string>)>(idClub != "0280001" ? (null, []) : (new ClubDetalleFila(
                "0280001", "Club de Pádel Ejemplo", 28, "Madrid", "Madrid", "Calle Inventada 1", "28001", "900000001", null,
                "info@topclub.test", "info@topclub.test", "https://club1.example", "40.4168", "-3.7038",
                "S", "N", "S", "N", "N", "N", 2, 0, 4, 0, 0, "0"), ["foto1.jpg"]));

        public Task<IReadOnlyList<ClubFila>> PorFederacionLegacyAsync(int idFederacion, string? busqueda, OrdenClubesLegacy orden, bool descendente, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<ClubFila>> ListadoLegacyAsync(int? idProvincia, string? localidad, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<ClubCercanoFila>> CercanosAsync(double latitud, double longitud, double radioKm, bool soloActivos, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubCercanoFila>>([]);
        public Task<IReadOnlyList<string>> LocalidadesAsync(int idProvincia, bool soloActivos, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>(["Madrid ", "madrid", "Alcobendas"]);
    }

    private readonly Falso falso = new();

    private WebApplicationFactory<Program> Api() =>
        fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IClubesRepository>(falso)));

    [Fact]
    public async Task Con_renovados_filtra_por_el_anio_en_curso_y_sin_el_no()
    {
        await Api().CreateClient().GetStringAsync(new Uri("/api/v1/clubes?provincia=28&renovados=true", UriKind.Relative));
        Assert.Equal(DateTime.Now.Year, falso.UltimoFiltro?.RenovadosEnAnio);

        await Api().CreateClient().GetStringAsync(new Uri("/api/v1/clubes?provincia=28", UriKind.Relative));
        Assert.Null(falso.UltimoFiltro?.RenovadosEnAnio);
    }

    [Fact]
    public async Task La_busqueda_devuelve_una_pagina_con_datos_sin_alterar()
    {
        var pagina = await Api().CreateClient().GetFromJsonAsync<JsonElement>(new Uri("/api/v1/clubes?federacion=13", UriKind.Relative));
        var club = pagina.GetProperty("items")[0];

        Assert.Equal(1, pagina.GetProperty("total").GetInt32());
        Assert.Equal("Club de Pádel Ejemplo", club.GetProperty("nombre").GetString());
        Assert.Equal("info@topclub.test", club.GetProperty("email").GetString());
        Assert.Equal(40.4168m, club.GetProperty("latitud").GetDecimal());
        Assert.True(club.GetProperty("renovado").GetBoolean());
    }

    [Fact]
    public async Task La_ficha_agrupa_contactos_instalaciones_y_servicios()
    {
        var club = await Api().CreateClient().GetFromJsonAsync<JsonElement>(new Uri("/api/v1/clubes/0280001", UriKind.Relative));

        Assert.Single(club.GetProperty("emails").EnumerateArray());                 // el fiscal es el mismo: no se repite
        Assert.Equal(2, club.GetProperty("instalaciones").GetArrayLength());       // solo tipos con pistas
        Assert.True(club.GetProperty("servicios").GetProperty("escuela").GetBoolean());
        Assert.Equal(JsonValueKind.Null, club.GetProperty("logoUrl").ValueKind);   // logo «0» = sin logo
    }

    [Fact]
    public async Task Las_localidades_salen_sin_repetir()
    {
        var localidades = await Api().CreateClient().GetFromJsonAsync<string[]>(new Uri("/api/v1/clubes/localidades?provincia=28", UriKind.Relative));

        Assert.NotNull(localidades);
        Assert.Equal(["Madrid", "Alcobendas"], localidades);
    }

    [Theory]
    [InlineData("/api/v1/clubes/9999999", HttpStatusCode.NotFound)]
    [InlineData("/api/v1/clubes/028-0001", HttpStatusCode.BadRequest)]
    [InlineData("/api/v1/clubes?limite=500", HttpStatusCode.BadRequest)]
    [InlineData("/api/v1/clubes/cercanos?latitud=40&longitud=-3&radioKm=0", HttpStatusCode.BadRequest)]
    public async Task Los_errores_responden_en_ProblemDetails(string ruta, HttpStatusCode estado)
    {
        var respuesta = await Api().CreateClient().GetAsync(new Uri(ruta, UriKind.Relative));

        Assert.Equal(estado, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
    }
}
