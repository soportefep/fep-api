using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Comun;
using FEP.Application.Licencias;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Licencias;

/// <summary>Buscador público de licencias («Busca tu licencia»): reglas de Licencias_Buscar, solo número y nombre.</summary>
public sealed class LicenciasApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Base = "/api/v1/licencias";

    private sealed class Falso : IBuscadorLicenciasRepository, IReloj
    {
        public FiltroBusquedaLicencias? UltimoFiltro { get; private set; }

        public int Filas { get; init; } = 2;

        public Task<IReadOnlyList<LicenciaEncontradaFila>> BuscarAsync(FiltroBusquedaLicencias filtro, CancellationToken ct)
        {
            UltimoFiltro = filtro;
            return Task.FromResult<IReadOnlyList<LicenciaEncontradaFila>>([.. Enumerable.Range(0, Filas).Select(i => i == 0
                ? new LicenciaEncontradaFila(900001, " Ana ", "Peña", null)
                : new LicenciaEncontradaFila(900100 + i, "Luis", "Ejemplo", "Ensayo"))]);
        }

        public DateTimeOffset AhoraUtc => new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
        public DateTimeOffset AhoraMadrid => AhoraUtc.ToOffset(TimeSpan.FromHours(1));
        public DateOnly HoyMadrid => new(2026, 12, 2);
    }

    private WebApplicationFactory<Program> Api(Falso falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IBuscadorLicenciasRepository>(falso);
        s.AddSingleton<IReloj>(falso);
    }));

    [Fact]
    public async Task Devuelve_solo_numero_y_nombre_y_pasa_las_palabras_y_la_federacion()
    {
        var falso = new Falso();
        var respuesta = await Api(falso).CreateClient().GetAsync(new Uri(Base + "?tipo=jugador&federacion=13&texto=pe%C3%B1a%20%20ana", UriKind.Relative));
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        var primera = json.GetProperty("licencias")[0];

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var filtro = falso.UltimoFiltro!;
        Assert.Equal((TipoLicenciaBuscada.Jugador, (int?)13, (DateOnly?)null, BuscarLicencias.MaximoResultados),
            (filtro.Tipo, filtro.IdFederacion, filtro.Nacimiento, filtro.Limite));
        Assert.Equal(["peña", "ana"], filtro.Palabras);
        Assert.Equal("900001", primera.GetProperty("numero").GetString());
        Assert.Equal("Ana", primera.GetProperty("nombre").GetString());
        Assert.Equal(JsonValueKind.Null, primera.GetProperty("apellido2").ValueKind);
        Assert.False(json.GetProperty("hayMas").GetBoolean());
        // Ni fecha de nacimiento ni DNI, y sin caché: es una búsqueda de personas.
        Assert.False(primera.TryGetProperty("fechaNac", out _));
        Assert.False(primera.TryGetProperty("dni", out _));
        Assert.True(respuesta.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Silla_lleva_PS_delante_y_tecnico_no_usa_la_federacion()
    {
        var falso = new Falso();
        var silla = await Api(falso).CreateClient().GetFromJsonAsync<JsonElement>(new Uri(Base + "?tipo=silla&federacion=1&nacimiento=1990-05-04", UriKind.Relative));
        Assert.Equal("PS900001", silla.GetProperty("licencias")[0].GetProperty("numero").GetString());
        Assert.Equal(new DateOnly(1990, 5, 4), falso.UltimoFiltro!.Nacimiento);

        await Api(falso).CreateClient().GetAsync(new Uri(Base + "?tipo=TECNICO&federacion=5&texto=ana", UriKind.Relative));
        Assert.Equal((TipoLicenciaBuscada.Tecnico, (int?)null), (falso.UltimoFiltro!.Tipo, falso.UltimoFiltro.IdFederacion));
    }

    [Fact]
    public async Task Con_mas_de_50_resultados_devuelve_50_y_avisa()
    {
        var json = await Api(new Falso { Filas = 51 }).CreateClient()
            .GetFromJsonAsync<JsonElement>(new Uri(Base + "?tipo=arbitro&texto=luis", UriKind.Relative));

        Assert.Equal(50, json.GetProperty("licencias").GetArrayLength());
        Assert.True(json.GetProperty("hayMas").GetBoolean());
    }

    [Theory]
    [InlineData("?texto=ana")]                                   // sin tipo
    [InlineData("?tipo=otro&texto=ana")]
    [InlineData("?tipo=jugador&texto=ana")]                      // jugador sin federación
    [InlineData("?tipo=silla&federacion=0&texto=ana")]
    [InlineData("?tipo=tecnico&texto=a%20b")]                    // menos de 3 letras y sin fecha
    [InlineData("?tipo=tecnico")]
    [InlineData("?tipo=tecnico&texto=a%20b%20c%20d%20e%20f")]   // más de 5 palabras
    [InlineData("?tipo=tecnico&nacimiento=2027-01-01")]          // fecha futura
    [InlineData("?tipo=tecnico&nacimiento=1850-01-01")]
    public async Task Los_errores_responden_en_ProblemDetails_sin_consultar_la_BD(string consulta)
    {
        var falso = new Falso();
        var respuesta = await Api(falso).CreateClient().GetAsync(new Uri(Base + consulta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.Null(falso.UltimoFiltro);
    }
}
