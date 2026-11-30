using System.Net;
using System.Text.Json.Nodes;
using FEP.Application.Clubes;
using FEP.Application.Integraciones;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Legacy;

/// <summary>
/// Fachada Legacy de clubes: para los mismos datos, la MISMA respuesta que la API antigua (docs/api-antigua/clubes.md),
/// incluidos los textos alterados por limpiar(), los códigos de estado y el orden de comprobación.
/// </summary>
public sealed class ClubesLegacyTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Credenciales = "Org_id=ORG&Secret_Key=CLAVE";

    private static readonly ClubFila Club1 = new(
        "0280001", "Club de Pádel Ejemplo", 28, "Madrid", "Madrid", "Calle Inventada 1", "28001", "900000001",
        "info@topclub.test", "https://club1.example", "40.4168", "-3.7038");

    private sealed class Falsos : IClubesRepository, ICredencialesLegacy
    {
        public Task<int?> ValidarAsync(string? orgId, string? secretKey, CancellationToken ct) =>
            Task.FromResult<int?>(orgId == "ORG" && secretKey == "CLAVE" ? 1 : null);

        public Task<IReadOnlyList<ClubFila>> PorFederacionLegacyAsync(int idFederacion, string? busqueda, OrdenClubesLegacy orden, bool descendente, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubFila>>([Club1]);

        public Task<IReadOnlyList<ClubFila>> ListadoLegacyAsync(int? idProvincia, string? localidad, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubFila>>([Club1]);

        public Task<IReadOnlyList<ClubCercanoFila>> CercanosAsync(double latitud, double longitud, double radioKm, bool soloActivos, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubCercanoFila>>(
                [new(Club1.IdClub, Club1.Club, Club1.IdProvincia, Club1.Provincia, Club1.Localidad, Club1.Direccion, Club1.CP, Club1.Telefono, Club1.Email, Club1.Web, Club1.Latitud, Club1.Longitud, 12.34)]);

        public Task<IReadOnlyList<string>> LocalidadesAsync(int idProvincia, bool soloActivos, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>(["Alcobendas", "Madrid  "]);

        public Task<(ClubDetalleFila? Club, IReadOnlyList<string> Fotos)> DetalleAsync(string idClub, CancellationToken ct) =>
            Task.FromResult<(ClubDetalleFila?, IReadOnlyList<string>)>(idClub != "0280001" ? (null, []) : (new ClubDetalleFila(
                "0280001", "Club de Pádel Ejemplo", 28, "Madrid", "Madrid", "Calle Inventada 1", "28001", "900000001", null,
                "info@topclub.test", "facturas@ejemplo.test", "https://club1.example", "40.4168", "-3.7038",
                "S", "S", "S", "N", "S", "N", 2, 0, 4, 1, 0, "logo1.png"), ["foto1.jpg"]));

        public Task<IReadOnlyDictionary<string, string?>> RenovacionesAsync(IReadOnlyCollection<string> idsClub, int anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, string?>>(new Dictionary<string, string?> { ["0280001"] = "S" });

        public Task<(int Total, IReadOnlyList<ClubFila> Filas)> BuscarAsync(FiltroClubes filtro, int saltar, int limite, CancellationToken ct) =>
            Task.FromResult<(int, IReadOnlyList<ClubFila>)>((1, [Club1]));
    }

    private WebApplicationFactory<Program> Api() => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        var falsos = new Falsos();
        s.AddSingleton<IClubesRepository>(falsos);
        s.AddSingleton<ICredencialesLegacy>(falsos);
    }));

    private async Task<string> Get(string ruta) => await Api().CreateClient().GetStringAsync(new Uri(ruta, UriKind.Relative));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    // Lo que escribe hoy cada .asp para estos datos.
    [Theory]
    [InlineData("Clubes_Fed?Fed=13", """
        {"result":"100","recordsTotal":"1","Clubes":[{"Idclub":"0280001","Nombre":"CLUB DE PADEL EJEMPLO","Provincia":"MADRID",
        "Localidad":"MADRID","Direccion":"CALLE INVENTADA 1","Email":"INFO@CLUB.TEST","CP":"28001","Latitud":"40.4168",
        "Longitud":"-3.7038","Telefono":"900000001","Web":"HTTPS:::CLUB1.EXAMPLE","Renovado":"S"}]}
        """)]
    [InlineData("Clubes_Listado?provincia=28", """
        {"resultado":"","Clubes":[{"Idclub":"0280001","Nombre":"CLUB DE PADEL EJEMPLO","Provincia":"28","Localidad":"MADRID",
        "Direccion":"CALLE INVENTADA 1","Email":"INFO@CLUB.TEST","CP":"28001","Telefono":"900000001",
        "Web":"HTTPS:::CLUB1.EXAMPLE","Renovado":"S"}]}
        """)]
    [InlineData("Clubes_Cercanos?Latitud=40.4&Longitud=-3.7&Radio=20", """
        {"result":"100","data":[{"Idclub":"0280001","Nombre":"CLUB DE PADEL EJEMPLO","Provincia":"Madrid","Localidad":"MADRID",
        "CP":"28001","Latitud":"40.4168","Longitud":"-3.7038","Distancia":12.3,"Direccion":"CALLE INVENTADA 1",
        "Telefono":"900000001","Web":"HTTPS:::CLUB1.EXAMPLE"}]}
        """)]
    [InlineData("Clubes_Localidades?provincia=28", """
        {"result":"100","Localidades":[{"localidad":"Alcobendas"},{"localidad":"Madrid"}]}
        """)]
    [InlineData("Datos_Club?idclub=0280001", """
        {"result":"100","Club":{"Idclub":"0280001","Nombre":"Club de Pádel Ejemplo","Direccion":"Calle Inventada 1",
        "Provincia":"Madrid","Localidad":"Madrid","CP":"28001","Longitud":-3.7038,"Latitud":40.4168,"Telefono1":"900000001",
        "Telefono2":"","Web":"https://club1.example","Email1":"info@topclub.test","Email2":"facturas@ejemplo.test",
        "Instalaciones":[{"titulo":"Pistas Cubiertas Muro","cantidad":2},{"titulo":"Pistas Descubiertas Muro","cantidad":0},
        {"titulo":"Pistas Cubiertas Cristal","cantidad":4},{"titulo":"Pistas Descubiertas Cristal","cantidad":1},
        {"titulo":"Pistas Individuales","cantidad":0}],"Escuela":true,"TPV":true,"ReservaWeb":true,"ReservaSMS":false,
        "ReservaTelefono":true,"OrganizanPartidos":false,
        "Imagenes":["https://www.padelfederacion.es/refs/images/Clubes/foto1.jpg"],
        "Logo":"https://padelfederacion.es/Paginas/images/logo1.png"}}
        """)]
    public async Task Responde_igual_que_la_API_antigua(string operacion, string esperado)
    {
        IgualQue(esperado, await Get($"/API/Produccion/{operacion}&{Credenciales}"));
    }

    [Theory]
    [InlineData("Clubes_Fed?Fed=13", """{"result":"001","Clubes":[]}""")]
    [InlineData("Clubes_Listado?provincia=28", """{"resultado":"001","Clubes":[]}""")]
    [InlineData("Clubes_Cercanos?Latitud=40&Longitud=-3&Radio=5", """{"result":"001","data":[]}""")]
    [InlineData("Clubes_Localidades?provincia=28", """{"result":"001","Localidades":[]}""")]
    [InlineData("Datos_Club?idclub=0280001", """{"result":"001","Club":[]}""")]
    public async Task Con_credenciales_incorrectas_responde_001(string operacion, string esperado)
    {
        IgualQue(esperado, await Get($"/API/Produccion/{operacion}&Org_id=ORG&Secret_Key=MAL"));
    }

    [Fact]
    public async Task Datos_Club_comprueba_el_idclub_antes_que_las_credenciales()
    {
        IgualQue("""{"result":"002","Club":[]}""", await Get("/API/Produccion/Datos_Club?Org_id=ORG&Secret_Key=MAL"));
    }

    [Fact]
    public async Task Datos_Club_de_un_club_inexistente_responde_008()
    {
        IgualQue("""{"result":"008","Club":[]}""", await Get($"/API/Produccion/Datos_Club?idclub=9999999&{Credenciales}"));
    }

    [Theory]
    [InlineData("Latitud=40&Longitud=-3", "004")]
    [InlineData("Latitud=40&Radio=5", "003")]
    [InlineData("Longitud=-3&Radio=5", "002")]
    public async Task Clubes_Cercanos_sin_un_parametro_responde_su_codigo(string parametros, string estado)
    {
        IgualQue($$"""{"result":"{{estado}}","data":[]}""", await Get($"/API/Produccion/Clubes_Cercanos?{parametros}&{Credenciales}"));
    }

    [Theory]
    [InlineData("Clubes_Fed?Fed=abc")]
    [InlineData("Clubes_Localidades?provincia=abc")]
    [InlineData("Clubes_Cercanos?Latitud=40,4&Longitud=-3&Radio=5")]
    public async Task Un_valor_no_numerico_responde_400_en_vez_de_error_500(string operacion)
    {
        var respuesta = await Api().CreateClient().GetAsync(new Uri($"/API/Produccion/{operacion}&{Credenciales}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }
}
