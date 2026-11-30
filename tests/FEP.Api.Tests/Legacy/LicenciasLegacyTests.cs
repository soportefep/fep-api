using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using FEP.Application.Integraciones;
using FEP.Application.Licencias;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Legacy;

/// <summary>Licencias (lectura): el MISMO JSON que la API antigua, sus estados y su orden de comprobación.</summary>
public sealed class LicenciasLegacyTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string C = "Org_id=ORG&Secret_Key=CLAVE";

    private static readonly FichaCompletaFila Lucia = new(
        900101, "Lucía ", "Licencia", "Prueba", "X0000101A", new DateTime(2012, 2, 20), "F", "C/ Falsa & 1", "Madrid", "28001", 28, 1, null,
        "S", "S", "SIP-PRUEBA", "ES00", "0000", "0000", "00", "0000000000", "600000101", "lucia@ejemplo.test");

    private sealed class Falsos : ILicenciasRepository, ICredencialesLegacy
    {
        public FiltroJugadores? UltimoFiltro { get; private set; }

        public Task<int?> ValidarAsync(string? orgId, string? secretKey, CancellationToken ct) =>
            Task.FromResult<int?>(orgId == "ORG" && secretKey == "CLAVE" ? 1 : null);

        public Task<(FichaCompletaFila? Ficha, LicenciaAnioFila? Licencia, IReadOnlyList<RankingFichaFila> Rankings)> FichaAsync(int licencia, int anio, CancellationToken ct) =>
            Task.FromResult<(FichaCompletaFila?, LicenciaAnioFila?, IReadOnlyList<RankingFichaFila>)>(licencia switch
            {
                900101 => (Lucia,
                    new LicenciaAnioFila("S", "0280001", "CLUB UNO ", "0280002", "CLUB DOS", true, null, 14, 45.5m, null),
                    [new RankingFichaFila("Ranking Licencias Prueba ", 1234, 1230.5m)]),
                900103 => (Lucia with { LicenciaJugador = 900103, Foto = "N", Discapacitado = null, SegundaNacionalidad = 2 }, null, []),
                _ => (null, null, []),
            });

        public Task<(JugadorBasicoFila? Jugador, bool TieneFederacion, string? Federacion)> JugadorAsync(int licencia, CancellationToken ct) =>
            Task.FromResult<(JugadorBasicoFila?, bool, string?)>(licencia switch
            {
                900102 => (new JugadorBasicoFila(900102, "Topacio", "Ensayo", null, "X0000102B", new DateTime(1990, 6, 1), null, "M"), true, "AND "),
                900103 => (new JugadorBasicoFila(900103, "Sin", "Licencia", "Año", null, null, null, null), false, null),
                _ => (null, false, null),
            });

        public Task<(int Total, IReadOnlyList<JugadorListadoFila> Pagina)> JugadoresAsync(FiltroJugadores filtro, CancellationToken ct)
        {
            UltimoFiltro = filtro;
            return Task.FromResult<(int, IReadOnlyList<JugadorListadoFila>)>(filtro.IdFederacion == 99 ? (0, []) : (5, [
                new JugadorListadoFila(900101, "Lucía ", "Licencia", "Prueba", "lucia@ejemplo.test", "S", filtro.AnioActual, "0280001", 14,
                    "X0000101A", new DateTime(2012, 2, 20), "F", "C/ Falsa & 1", "Madrid", "28001", "Madrid"),
                new JugadorListadoFila(900102, "Topacio", "Ensayo", null, null, "N", filtro.AnioActual, "0280002", 1,
                    "X0000102B", null, "M", "Calle \"Top\"", null, null, "Madrid")]));
        }

        public Task<IReadOnlyList<TarifaLicenciaFila>> TarifasPorTipoAsync(int idFederacion, string anio, string tipo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<TarifaLicenciaFila>>(anio != "2030" ? [] : tipo switch
            {
                "J" => [new("Licencia adulto", "J", 1900, 2011, 45.5m), new("Licencia menor 1/2 ", "J", 2012, 2030, 20)],
                "T" => [new("Técnico", "T", 1900, 2012, 60)],
                _ => [],
            });

        public Task<IReadOnlyList<TarifaLicenciaFila>> TarifasAsync(int idFederacion, string anio, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<TarifaLicenciaFila>>(anio != "2030" ? [] : [
                new("Licencia menor 1/2", "J", 2012, 2030, 20), new("Técnico ", "T", 1900, 2012, 60), new("Otra", "x", 1900, 2030, 5)]);

        public Task<IReadOnlyList<NumeroTerritorialFila>> NumerosTerritorialesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<NumeroTerritorialFila>>([new("50101", 900101, "Lucía ", "Licencia", "Prueba"), new("A-1", 900103, "Sin", null, null)]);

        public Task<bool> ExisteFichaAsync(string dni, DateTime fechaNacimiento, CancellationToken ct) =>
            Task.FromResult(dni == "X0000101A" && fechaNacimiento == new DateTime(2012, 2, 20));
    }

    private readonly Falsos falsos = new();

    private WebApplicationFactory<Program> Api() => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<ILicenciasRepository>(falsos);
        s.AddSingleton<ICredencialesLegacy>(falsos);
    }));

    private async Task<string> Get(string ruta) =>
        await Api().CreateClient().GetStringAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

    private async Task<HttpResponseMessage> Post(string ruta, string cuerpo) =>
        await Api().CreateClient().PostAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative), new StringContent(cuerpo, Encoding.UTF8, "application/json"));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    [Fact]
    public async Task Datos_Ficha_responde_lo_mismo_que_el_ASP_con_los_datos_personales_y_bancarios()
    {
        IgualQue("""
            {"result":"100","data":{"licjugador":900101,"nombre":"Lucía","apellido1":"Licencia","apellido2":"Prueba","tipolicencia":"Anual",
             "renovadojug":"S","renovadorecreativa":"","idclublicencia":"0280001","clublicencia":"CLUB UNO","idclubnacional":"0280002",
             "clubnacional":"CLUB DOS","modificaclub":"S","federacion":14,"dni":"X0000101A","fechanac":"20/02/2012","genero":"F",
             "domicilio":"C/ Falsa & 1","localidad":"Madrid","CP":"28001","Provincia":28,"Importe":45.5,"NumSIP":"SIP-PRUEBA",
             "Ranking":[{"nombre":"Ranking Licencias Prueba","posicion":1234,"puntos":1231}],"NivelJuego":0,"Nacionalidad":1,
             "DobleNacionalidad":null,"LicenciaSilla":true,
             "DatosPago":{"Iban":"ES00","Banco":"0000","Oficina":"0000","DC":"00","NumeroCuenta":"0000000000"},
             "Movil":"600000101","Imagen":"https://www.padelfederacion.es/Gestion/Fotos/900101.jpg","Email":"lucia@ejemplo.test"}}
            """, await Get("Datos_Ficha?NumLicencia=900101&" + C));
    }

    [Fact]
    public async Task Datos_Ficha_sin_licencia_del_anio_usa_los_valores_por_defecto_del_ASP()
    {
        var datos = JsonNode.Parse(await Get("Datos_Ficha?NumLicencia=900103&" + C))!["data"]!;

        Assert.Equal(("Anual", "N", "", "N", 0, 0d), ((string)datos["tipolicencia"]!, (string)datos["renovadojug"]!, (string)datos["idclublicencia"]!,
            (string)datos["modificaclub"]!, (int)datos["federacion"]!, (double)datos["Importe"]!));
        Assert.Null(datos["NumSIP"]);   // solo con la federación 14
        Assert.Equal(("https://www.padelfederacion.es/Gestion/Fotos/0.jpg", false, 2),
            ((string)datos["Imagen"]!, (bool)datos["LicenciaSilla"]!, (int)datos["DobleNacionalidad"]!));
    }

    [Fact]
    public async Task Datos_Ficha_comprueba_la_licencia_antes_que_las_credenciales()
    {
        IgualQue("""{"result":"002","data":[]}""", await Get("Datos_Ficha"));
        IgualQue("""{"result":"001","data":[]}""", await Get("Datos_Ficha?NumLicencia=900101"));
        IgualQue("""{"result":"007","data":[]}""", await Get("Datos_Ficha?NumLicencia=1&" + C));
    }

    [Fact]
    public async Task Info_Jugador_responde_lo_mismo_que_el_ASP()
    {
        IgualQue("""
            {"result":"OK","jugador":{"numlicencia":900102,"nombre":"Topacio","apellido1":"Ensayo","apellido2":"","DNI":"X0000102B",
             "Fechanac":"01/06/1990","Email":"","Genero":"M","Federacion":"AND "}}
            """, await Get("Info_Jugador?numlicencia=900102&" + C));
        IgualQue("""
            {"result":"OK","jugador":{"numlicencia":900103,"nombre":"Sin","apellido1":"Licencia","apellido2":"Año","DNI":"",
             "Fechanac":"","Email":"","Genero":"","Federacion":"-"}}
            """, await Get("Info_Jugador?numlicencia=900103&" + C));
        IgualQue("""{"result":"Fallo de autentificación","jugador":{}}""", await Get("Info_Jugador?numlicencia=900102"));
        IgualQue("""{"result":"Introduce en número de licencia de jugador/a","jugador":{}}""", await Get("Info_Jugador?" + C));
        IgualQue("""{"result":"No existe este número de licencia","jugador":{}}""", await Get("Info_Jugador?numlicencia=5&" + C));
    }

    [Fact]
    public async Task Jugadores_responde_lo_mismo_que_el_ASP_con_los_textos_pasados_por_limpiar()
    {
        var respuesta = await Post("Jugadores?" + C, """
            {"genero":"f","provincias":"28, 8","idFederacion":14,"renovadojug":null,"anyoMin":2000,"anyoMax":null,"limit":2,"page":1,
             "orderBy":"licjugador","orderDirection":"desc","Busqueda":84954}
            """);
        var anio = DateTime.Now.Year;

        IgualQue("""
            {"result":"100","recordsTotal":5,"Jugadores":[
             {"licjugador":900101,"nombre":"LUCIA","apellido1":"LICENCIA","apellido2":"PRUEBA","email":"LUCIA@EJEMPLO.TEST","renovadojug":true,
              "clubid":"0280001","federacion":14,"dni":"X0000101A","fechanac":"20/02/2012","genero":"F","domicilio":"C: FALSA  AND  1",
              "localidad":"MADRID","cp":"28001","provincia":"Madrid"},
             {"licjugador":900102,"nombre":"ACIO","apellido1":"ENSAYO","apellido2":"","email":"","renovadojug":false,"clubid":"0280002",
              "federacion":1,"dni":"X0000102B","fechanac":"","genero":"M","domicilio":"CALLE ","localidad":"","cp":"","provincia":"Madrid"}]}
            """, await respuesta.Content.ReadAsStringAsync());
        var f = falsos.UltimoFiltro!;
        Assert.Equal(("F", 14, "84954", "LICJUGADOR", true, 2, 1), (f.Genero, f.IdFederacion, f.Busqueda, f.OrdenarPor, f.Descendente, f.Limite, f.Pagina));
        Assert.Equal([28, 8], f.Provincias!);
        Assert.Equal((2000, (int?)null, true), (f.AnioMin, f.AnioMax, f.FiltrarAnios));
        Assert.Equal(anio, f.AnioActual);
    }

    [Fact]
    public async Task Jugadores_con_valores_nulos_usa_los_mismos_valores_por_defecto_que_el_ASP()
    {
        await Post("Jugadores?" + C, """{"genero":null,"provincias":null,"idFederacion":null,"limit":null,"page":null}""");

        var f = falsos.UltimoFiltro!;
        Assert.Equal((100000, 1, (string?)null, false, (IReadOnlyList<int>?)null), (f.Limite, f.Pagina, f.OrdenarPor, f.FiltrarAnios, f.Provincias));
    }

    [Fact]
    public async Task Jugadores_estados_001_002_003_y_400_sin_inyeccion()
    {
        IgualQue("""{"result":"001","Jugadores":{}}""", await (await Post("Jugadores", "{}")).Content.ReadAsStringAsync());
        IgualQue("""{"result":"002","Jugadores":{}}""", await (await Post("Jugadores?" + C, """{"anyoMin":2010,"anyoMax":2010}""")).Content.ReadAsStringAsync());
        IgualQue("""{"result":"003","Jugadores":{}}""", await (await Post("Jugadores?" + C, """{"idFederacion":99}""")).Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await Post("Jugadores?" + C, "")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post("Jugadores?" + C, """{"idFederacion":"1 OR 1=1"}""")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post("Jugadores?" + C, """{"provincias":"28) OR (1=1"}""")).StatusCode);
    }

    [Fact]
    public async Task Precios_Licencias_por_tipo_con_la_descripcion_pasada_por_limpiar_B()
    {
        IgualQue("""
            {"result":"100","Tarifas":[
             {"Descripcion":"LICENCIA ADULTO","Tipo":"Jugador","AnoIni":1900,"AnoFin":2011,"Precio":45.5},
             {"Descripcion":"LICENCIA MENOR 1:2 ","Tipo":"Jugador","AnoIni":2012,"AnoFin":2030,"Precio":20},
             {"Descripcion":"TECNICO","Tipo":"Técnico","AnoIni":1900,"AnoFin":2012,"Precio":60}]}
            """, await Get("Precios_Licencias?Fed=1&ano=2030&" + C));
        IgualQue("""{"result":"001","Tarifas":[]}""", await Get("Precios_Licencias?Fed=1&ano=2031&" + C));   // sin tarifas de jugador
        IgualQue("""{"result":"001","Tarifas":[]}""", await Get("Precios_Licencias?Fed=1&ano=2030"));
        IgualQue("""{"result":"002","Tarifas":[]}""", await Get("Precios_Licencias?ano=2030&" + C));
    }

    [Fact]
    public async Task Tarifas_en_orden_de_alta_con_el_tipo_que_arrastra()
    {
        IgualQue("""
            {"result":"100","Tarifas":[
             {"Descripcion":"Licencia menor 1/2","Tipo":"Jugador","AnoIni":2012,"AnoFin":2030,"Importe":20},
             {"Descripcion":"Técnico ","Tipo":"Técnico","AnoIni":1900,"AnoFin":2012,"Importe":60},
             {"Descripcion":"Otra","Tipo":"Técnico","AnoIni":1900,"AnoFin":2030,"Importe":5}]}
            """, await Get("Tarifas?ano=2030&federacion=1&" + C));
        IgualQue("""{"result":"100","Tarifas":[]}""", await Get("Tarifas?ano=2031&federacion=1&" + C));
        IgualQue("""{"result":"001","Tarifas":[]}""", await Get("Tarifas?ano=2030&federacion=1"));
        IgualQue("""{"result":"002","Tarifas":[]}""", await Get("Tarifas?federacion=1&" + C));
        IgualQue("""{"result":"002","Tarifas":[]}""", await Get("Tarifas?ano=2030&" + C));
    }

    [Fact]
    public async Task API_NumFEP_Cat_es_un_array_sin_estado_y_su_error_usa_resultado()
    {
        IgualQue("""
            [{"numCat":50101,"numFEP":900101,"nombre":"Lucía","apellido1":"Licencia","apellido2":"Prueba"},
             {"numCat":null,"numFEP":900103,"nombre":"Sin","apellido1":"","apellido2":""}]
            """, await Get("API_NumFEP_Cat?" + C));
        IgualQue("""{"resultado":"Error de autentificación","data":[]}""", await Get("API_NumFEP_Cat"));
    }

    [Theory]
    [InlineData("dni=x0000101a&fechaNacimiento=20/02/2012&" + C, """{"result":"100","exists":"true"}""")]
    [InlineData("dni=X0000101A&fechaNacimiento=21/02/2012&" + C, """{"result":"100","exists":"false"}""")]
    [InlineData("dni=X0000101A&fechaNacimiento=20/02/2012", """{"result":"001","exists":"false"}""")]
    [InlineData("fechaNacimiento=20/02/2012&" + C, """{"result":"002","exists":"false"}""")]
    [InlineData("dni=X0000101A&fechaNacimiento=2012-02-20&" + C, """{"result":"002","exists":"false"}""")]
    [InlineData("dni=X0000101A&fechaNacimiento=31/02/2012&" + C, """{"result":"002","exists":"false"}""")]
    public async Task UsuarioRegistrado_como_el_ASP(string consulta, string esperado)
    {
        IgualQue(esperado, await Get("usuarioRegistrado?" + consulta));
    }

    [Theory]
    [InlineData("Datos_Ficha?NumLicencia=ABC&" + C)]
    [InlineData("Info_Jugador?numlicencia=1 OR 1&" + C)]
    [InlineData("Precios_Licencias?Fed=X&ano=2030&" + C)]
    [InlineData("Tarifas?ano=2030&federacion=X&" + C)]
    public async Task Un_numero_en_texto_es_400(string ruta)
    {
        var respuesta = await Api().CreateClient().GetAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("Topacio", "ACIO")]
    [InlineData("christian", "ISTIAN")]
    [InlineData("C/ Mayor\\2", "C: MAYOR:2")]
    [InlineData("x%y", "X AND #37,Y")]
    [InlineData("  \"Ana\"  ", "ANA")]
    public void Variante_I_de_limpiar(string valor, string esperado)
    {
        Assert.Equal(esperado, LimpiarAsp.Texto(valor, VarianteLimpiar.I));
    }
}
