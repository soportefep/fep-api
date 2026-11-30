using System.Net;
using System.Text.Json.Nodes;
using FEP.Application.Competicion;
using FEP.Application.Integraciones;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Legacy;

/// <summary>Fachada Legacy de Cat_Visibles y CampeonatosJugador: el MISMO JSON que la API antigua para los mismos datos.</summary>
public sealed class CuadrosJugadorLegacyTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string C = "Org_id=ORG&Secret_Key=CLAVE";

    private sealed class Falsos : ICuadrosJugadorRepository, ICredencialesLegacy
    {
        public Task<int?> ValidarAsync(string? orgId, string? secretKey, CancellationToken ct) =>
            Task.FromResult<int?>(orgId == "ORG" && secretKey == "CLAVE" ? 13 : null);

        public Task<(bool Existe, string? VerCuadros)> VerCuadrosTorneoAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult(idPrueba switch { 3001 => (true, (string?)null), 3002 => (true, "N"), _ => (false, (string?)null) });

        public Task<IReadOnlyDictionary<string, string?>> VerCuadrosPorGeneroAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, string?>>(new Dictionary<string, string?> { ["M"] = "S", ["F"] = "S", ["X"] = "N" });

        // La primera línea masculina es una consolación espejo (oculta): el ASP escribía «[,{…}]».
        public Task<IReadOnlyList<CuadroVisibleFila>> CuadrosAbsolutoAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CuadroVisibleFila>>([
                new("M", "ABSOLUTO  ", "Consola   ", 1, 0, 1, false, null),
                new("M", "ABSOLUTO", "Final", 1, 0, 1, false, null),
                new("M", "ABSOLUTO", "Liguilla", 9, 0, null, false, null),     // sin texto: hereda «Cuadro Final»
                new("M", "ABSOLUTO", "GrupoA", 1, 0, null, false, null),
                new("M", "ABSOLUTO", "Final", 2, 0, null, true, "Segunda  "),
                new("F", "ABSOLUTO", "Xtra", 1, 5, null, false, null),          // hereda la del último masculino
                new("X", "ABSOLUTO", "Final", 1, 0, null, false, null)]);       // mixto sin VerCuadros = 'S'

        public Task<bool> FichaExisteAsync(int licencia, CancellationToken ct) => Task.FromResult(licencia is 900002 or 900003);

        public Task<JugadorLicenciaFila?> JugadorAsync(int licencia, CancellationToken ct) =>
            Task.FromResult(licencia == 900002 ? new JugadorLicenciaFila(13, 28, 1990, "M") : null);

        public Task<IReadOnlyList<CampeonatoJugadorFila>> CampeonatosAsync(int licencia, JugadorLicenciaFila jugador, DateTime ahora, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CampeonatoJugadorFila>>([
                new(EstadoCampeonato.Inscrito, 2001, "Open Prueba  ", "Club Uno ", new DateTime(2026, 12, 12), new DateTime(2026, 12, 14), new DateTime(2026, 12, 9, 23, 59, 0), "AB 12"),
                new(EstadoCampeonato.Compitiendo, 3003, "En Juego", null, new DateTime(2026, 11, 28), new DateTime(2026, 12, 1), new DateTime(2026, 11, 20, 20, 0, 0), null),
                new(EstadoCampeonato.Abierto, 3006, "Nacional", null, new DateTime(2027, 3, 10), new DateTime(2027, 3, 12), new DateTime(2027, 2, 28, 20, 0, 0), null),
                new(EstadoCampeonato.EnJuego, 3003, "En Juego", null, new DateTime(2026, 11, 28), new DateTime(2026, 12, 1), new DateTime(2026, 11, 20, 20, 0, 0), null)]);
    }

    private WebApplicationFactory<Program> Api() => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        var falsos = new Falsos();
        s.AddSingleton<ICuadrosJugadorRepository>(falsos);
        s.AddSingleton<ICredencialesLegacy>(falsos);
    }));

    private async Task<string> Get(string ruta) =>
        await Api().CreateClient().GetStringAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    [Theory]
    [InlineData("Cat_Visibles?id=3001&" + C, """
        {"resultado":"100",
         "Cuadros_Masculinos":[
           {"Nivel":1,"Genero":"M","Categoria":"ABSOLUTO","Fase":"Final","Descripcion":"Cuadro Final"},
           {"Nivel":9,"Genero":"M","Categoria":"ABSOLUTO","Fase":"Liguilla","Descripcion":"Cuadro Final"},
           {"Nivel":1,"Genero":"M","Categoria":"ABSOLUTO","Fase":"GrupoA","Descripcion":"GrupoA"},
           {"Nivel":2,"Genero":"M","Categoria":"ABSOLUTO","Fase":"Final","Descripcion":"Segunda"}],
         "Cuadros_Femeninos":[{"Nivel":1,"Genero":"F","Categoria":"ABSOLUTO","Fase":"Xtra","Descripcion":"Segunda"}],
         "Cuadros_Mixtos":[]}
        """)]
    [InlineData("CampeonatosJugador?licjugador=900002&" + C, """
        {"result":"100","Torneos":[
          {"id":2001,"Nombre":"Open Prueba","Club":"Club Uno","FechaIni":"12/12/2026","FechaFin":"14/12/2026","FechaFinInscripcion":"09/12/2026 23:59","codigoInscripcion":"AB12","Estado":"inscrito"},
          {"id":3003,"Nombre":"En Juego","Club":"","FechaIni":"28/11/2026","FechaFin":"01/12/2026","FechaFinInscripcion":"20/11/2026 20:00","codigoInscripcion":"","Estado":"compitiendo"},
          {"id":3006,"Nombre":"Nacional","Club":"","FechaIni":"10/03/2027","FechaFin":"12/03/2027","FechaFinInscripcion":"28/02/2027 20:00","codigoInscripcion":null,"Estado":"abierto"},
          {"id":3003,"Nombre":"En Juego","Club":"","FechaIni":"28/11/2026","FechaFin":"01/12/2026","FechaFinInscripcion":"20/11/2026 20:00","codigoInscripcion":null,"Estado":"en_juego"}]}
        """)]
    public async Task Responde_lo_mismo_que_el_ASP(string ruta, string esperado)
    {
        IgualQue(esperado, await Get(ruta));
    }

    [Theory]
    [InlineData("Cat_Visibles?id=3001", """{"resultado":"001","data":[]}""")]
    [InlineData("Cat_Visibles?" + C, """{"resultado":"002","data":[]}""")]              // hoy, 500
    [InlineData("Cat_Visibles?id=9999&" + C, """{"resultado":"003","data":[]}""")]
    [InlineData("Cat_Visibles?id=3002&" + C, """{"resultado":"004","data":[]}""")]
    [InlineData("CampeonatosJugador", """{"result":"002","Torneos":[]}""")]            // licencia antes que credenciales
    [InlineData("CampeonatosJugador?licjugador=900002", """{"result":"001","Torneos":[]}""")]
    [InlineData("CampeonatosJugador?licjugador=999999&" + C, """{"result":"007","Torneos":[]}""")]
    [InlineData("CampeonatosJugador?licjugador=900003&" + C, """{"result":"007","Torneos":[]}""")]   // sin licencia J con club (hoy, 500)
    public async Task Responde_los_estados_en_el_orden_del_ASP(string ruta, string esperado)
    {
        IgualQue(esperado, await Get(ruta));
    }

    [Theory]
    [InlineData("Cat_Visibles?id=tres&" + C)]
    [InlineData("CampeonatosJugador?licjugador=ana&" + C)]
    public async Task Lo_que_hoy_es_un_error_500_es_un_400(string ruta)
    {
        var respuesta = await Api().CreateClient().GetAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }
}
