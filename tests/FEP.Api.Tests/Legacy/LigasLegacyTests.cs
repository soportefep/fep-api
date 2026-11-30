using System.Net;
using System.Text.Json.Nodes;
using FEP.Application.Competicion;
using FEP.Application.Integraciones;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Legacy;

/// <summary>Ligas por equipos (lectura): el MISMO JSON que la API antigua, sus estados y su orden de comprobación.</summary>
public sealed class LigasLegacyTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string C = "Org_id=ORG&Secret_Key=CLAVE";

    private const string ClasificacionGrupo702 = """
        {"resultado":"OK","Liga":"Liga Prueba","Clasificacion":[
        {"Posicion":1,"idEquipo":45000,"Equipo":"Equipo Uno","JornadasJugadas":2,"Puntos":7,"JornadasGanadas":2,"JornadasPerdidas":0,
         "PartidosGanados":7,"PartidosPerdidos":2,"SetsGanados":14,"SetsPerdidos":5,"JuegosGanados":80,"JuegosPerdidos":50},
        {"Posicion":2,"idEquipo":45001,"Equipo":"Equipo Dos","JornadasJugadas":null,"Puntos":3,"JornadasGanadas":1,"JornadasPerdidas":null,
         "PartidosGanados":4,"PartidosPerdidos":5,"SetsGanados":9,"SetsPerdidos":11,"JuegosGanados":60,"JuegosPerdidos":70}]}
        """;

    private sealed class Falsos : ILigasRepository, ICredencialesLegacy
    {
        public Task<int?> ValidarAsync(string? orgId, string? secretKey, CancellationToken ct) =>
            Task.FromResult<int?>(secretKey == "CLAVE" && orgId is "ORG" or "12345" ? 1 : null);

        public Task<(bool Existe, string? Torneo, int? Anio, string? InfoInscripcion)> LigaAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult(idPrueba == 7001
                ? (true, (string?)"Liga Prueba ", (int?)2027, (string?)"Hasta el 09/01.\r\nPago \"online\".")
                : (false, null, null, null));

        public Task<IReadOnlyList<GrupoLigaFila>> GruposAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<GrupoLigaFila>>(idPrueba != 7001 ? [] : [
                new(702, "1ª Femenina", "F", "S", 2), new(701, "1ª Masculina ", "M", "N", 1), new(704, "Sin Genero", "Z", null, 9)]);

        public Task<IReadOnlyList<GrupoLigaFila>> GruposConFaseAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<GrupoLigaFila>>([new(701, "1ª Masculina ", "M", "N", 1), new(702, "1ª Femenina", "F", "S", 2)]);

        public Task<IReadOnlyList<EquipoGrupoFila>> EquiposGrupoAsync(int idPrueba, int idGrupo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EquipoGrupoFila>>(idGrupo != 702 ? [] : [
                new(45000, "0280001", "Equipo Uno ", "S"), new(45001, "0280002", null, "N")]);

        public Task<IReadOnlyList<ClasificacionLigaFila>> ClasificacionAsync(int idPrueba, string grupo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClasificacionLigaFila>>(grupo != "702" ? [] : [
                new(1, 45000, "Equipo Uno ", 7, 2, 0, 7, 2, 14, 5, 80, 50), new(2, 45001, "Equipo Dos", 3, 1, null, 4, 5, 9, 11, 60, 70)]);

        public Task<(EquipoLigaFila? Equipo, IReadOnlyList<JugadorEquipoFila> Jugadores)> EquipoAsync(int idEquipo, CancellationToken ct) =>
            Task.FromResult<(EquipoLigaFila?, IReadOnlyList<JugadorEquipoFila>)>(idEquipo != 45000 ? (null, []) : (
                new("Equipo Uno ", "1ª Femenina", "Capitana Uno"),
                [new(900001, "Ana", "Ejemplo", "Prueba", "ALEVIN", 10.5m), new(null, "Marta", "Ñúñez", null, null, null)]));

        public Task<(EquipoPrivadoFila? Equipo, int? NumJugMin, int? NumJugMax, IReadOnlyList<JugadorEquipoFila> Jugadores)> DatosEquipoAsync(int idEquipo, CancellationToken ct) =>
            Task.FromResult<(EquipoPrivadoFila?, int?, int?, IReadOnlyList<JugadorEquipoFila>)>(idEquipo != 45000 ? (null, null, null, []) : (
                new("Equipo Uno ", "1ª Femenina", "Capitana Uno", "600000011 ", "uno@ejemplo.test", "CLAVE-PRUEBA-1 ", null),
                4, 8,
                [new(900001, "Ana", "Ejemplo", "Prueba", "ALEVIN", 10.5m), new(900004, "Baja", "Borrada", null, "ABSOLUTO ", 0m)]));

        public Task<IReadOnlyList<DocumentoLigaFila>> DocumentosAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DocumentoLigaFila>>([new("pdf.png", "Normativa liga.pdf", "Normativa")]);

        public Task<(IReadOnlyList<EquipoTorneoFila> Equipos, IReadOnlyList<JugadorEquipoContactoFila> Jugadores)> EquiposTorneoAsync(int idPrueba, CancellationToken ct) =>
            Task.FromResult<(IReadOnlyList<EquipoTorneoFila>, IReadOnlyList<JugadorEquipoContactoFila>)>((
                [new(45000, "F", "Equipo Uno ", "Club Uno", "Capitana Uno", "600000011 ", "uno@ejemplo.test", 12), new(45001, "F", "  ", "Club Dos ", null, null, null, null)],
                [new(45000, 900001, "Ana", "Ejemplo", "Prueba", "X0000001A", "600000001", "ana@ejemplo.test", 10.5m)]));
    }

    private WebApplicationFactory<Program> Api(string? orgIdConFase = null) => fabrica.WithWebHostBuilder(b =>
    {
        if (orgIdConFase is not null)
        {
            b.UseSetting("Legacy:OrgIdGruposConFase", orgIdConFase);
        }

        b.ConfigureTestServices(s =>
        {
            var falsos = new Falsos();
            s.AddSingleton<ILigasRepository>(falsos);
            s.AddSingleton<ICredencialesLegacy>(falsos);
        });
    });

    private async Task<string> Get(string ruta, string? orgIdConFase = null) =>
        await Api(orgIdConFase).CreateClient().GetStringAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    [Theory]
    [InlineData("Ligas_Listado?Liga=7001&" + C, """
        {"resultado":"OK","Equipos":[{"idequipo":45000,"idclub":"0280001","nombreequipo":"Equipo Uno","aceptado":"SI"},
        {"idequipo":45001,"idclub":"0280002","nombreequipo":"","aceptado":"NO"}]}
        """)]   // sin grupo: el primero (702)
    [InlineData("Ligas_Info?Liga=7001&" + C, """{"resultado":"OK","info":"Hasta el /01.Pago 22online22."}""")]
    [InlineData("Ligas_Categorias?liga=7001&" + C, """
        {"resultado":"OK","Grupos":[{"Genero":"Femenino","Idgrupo":702,"Grupo":"1ª Femenina"},{"Genero":"Masculino","Idgrupo":701,"Grupo":"1ª Masculina"},
        {"Genero":"Masculino","Idgrupo":704,"Grupo":"Sin Genero"}]}
        """)]   // el género desconocido repite el anterior
    [InlineData("Ligas_Clasificacion?Liga=7001&grupo=702&" + C, ClasificacionGrupo702)]
    [InlineData("Ligas_Clasificacion?Liga=7001&" + C, ClasificacionGrupo702)]   // sin grupo: el primero
    [InlineData("Ligas_DetalleEquipo?liga=7001&IdEquipo=45000&" + C, """
        {"resultado":"OK","Datos":{"NombreEquipo":"Equipo Uno","Grupo":"1ª Femenina","Capitan":"Capitana Uno"},"Equipo":[
        {"Num":1,"Licencia":900001,"Nombre":"Ana","Apellido1":"Ejemplo","Apellido2":"Prueba","Puntos":"10,5"},
        {"Num":2,"Licencia":null,"Nombre":"Marta","Apellido1":"Ñúñez","Apellido2":"","Puntos":""}]}
        """)]
    [InlineData("Ligas_Documentos?Liga=7001&" + C, """
        {"resultado":"OK","Documentos":[{"icono":"pdf.png","LinkArchivo":"https://padelfederacion.es/Paginas/Torneos/2027/Normativa liga.pdf","Descripcion":"Normativa"}]}
        """)]
    [InlineData("Equipos_Listado?IdTorneo=7001&" + C, """
        {"resultado":"OK","Equipos":[
        {"Genero":"F","Fechainscripcion":"15/03/2023 00:00","idequipo":45000,"NombreEquipo":"Equipo Uno","Capitan":"Capitana Uno","Telefono":"600000011",
         "Email":"uno@ejemplo.test","Puntos":12,"Jugadores":[{"Num":1,"Licencia":900001,"Nombre":"Ana","Apellido1":"Ejemplo","Apellido2":"Prueba",
         "DNI":"X0000001A","Telefono_Jug":"600000001","Email_Jug":"ana@ejemplo.test","Puntos_Jug":10.5}]},
        {"Genero":"F","Fechainscripcion":"16/03/2023 00:00","idequipo":45001,"NombreEquipo":"Club Dos","Capitan":"","Telefono":"","Email":"",
         "Puntos":null,"Jugadores":[]}]}
        """)]
    public async Task Responde_lo_mismo_que_el_ASP(string ruta, string esperado)
    {
        IgualQue(esperado, await Get(ruta));
    }

    [Fact]
    public async Task Ligas_Categorias_con_el_integrador_configurado_da_fase_y_tipo()
    {
        IgualQue("""
            {"resultado":"OK","Grupos":[{"Fase":"1","TipoLiga":"Liga","Genero":"Masculino","Idgrupo":701,"Grupo":"1ª Masculina"},
            {"Fase":"2","TipoLiga":"Cuadro","Genero":"Femenino","Idgrupo":702,"Grupo":"1ª Femenina"}]}
            """, await Get("Ligas_Categorias?liga=7001&Org_id=12345&Secret_Key=CLAVE", orgIdConFase: "12345"));
    }

    [Theory]
    [InlineData("Ligas_Listado?Liga=7001", """{"resultado":"Seleccionado la liga","Equipos":[]}""")]   // hoy, 500
    [InlineData("Ligas_Info?Liga=7001", """{"resultado":"Seleccionado la liga","info":""}""")]
    [InlineData("Ligas_Info?Liga=7002&" + C, """{"resultado":"OK","info":""}""")]                        // hoy, 500
    [InlineData("Ligas_Categorias", """{"resultado":"Selecciona la liga","Calendario":[]}""")]
    [InlineData("Ligas_Categorias?liga=7001", """{"resultado":"001","Calendario":[]}""")]
    [InlineData("Ligas_Clasificacion?Liga=7001", """{"resultado":"Seleccionado la liga","Liga":"","Clasificacion":[]}""")]
    [InlineData("Ligas_DetalleEquipo?IdEquipo=45000&" + C, """{"resultado":"Selecciona la liga","Equipo":[]}""")]
    [InlineData("Ligas_DetalleEquipo?liga=7001&" + C, """{"resultado":"Selecciona un equipo","Equipo":[]}""")]
    [InlineData("Ligas_DetalleEquipo?liga=7001&IdEquipo=45000", """{"resultado":"001","Equipo":[]}""")]
    [InlineData("Ligas_Documentos?Liga=7001", """{"resultado":"Seleccionado la liga","Documentos":[]}""")]
    [InlineData("Equipos_Listado", """{"resultado":"Selecciona un torneo","Equipo":[]}""")]
    [InlineData("Equipos_Listado?IdTorneo=7001", """{"resultado":"001","Equipo":[]}""")]
    public async Task Responde_los_estados_en_el_orden_del_ASP(string ruta, string esperado)
    {
        IgualQue(esperado, await Get(ruta));
    }

    [Theory]
    [InlineData("Ligas_Listado?Liga=abc&" + C)]
    [InlineData("Ligas_Listado?Liga=7001&grupo=abc&" + C)]
    [InlineData("Ligas_Categorias?liga=abc&" + C)]
    [InlineData("Ligas_DetalleEquipo?liga=7001&IdEquipo=abc&" + C)]
    [InlineData("Equipos_Listado?IdTorneo=abc&" + C)]
    public async Task Lo_que_hoy_es_un_error_500_es_un_400(string ruta)
    {
        var respuesta = await Api().CreateClient().GetAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Ligas_DatosEquipo_responde_lo_mismo_que_el_ASP_con_la_clave_del_equipo()
    {
        IgualQue("""
            {"resultado":"OK","Datos":{"NombreEquipo":"Equipo Uno","Grupo":"1ª Femenina","Capitan":"Capitana Uno","Telefono":"600000011",
             "Email":"uno@ejemplo.test","Clave":"CLAVE-PRUEBA-1","Obs":"","NumJugMin":4,"NumJugMax":8,"NumJugInscritos":2},
             "Equipo":[{"Num":1,"Licencia":900001,"Nombre":"Ana","Apellido1":"Ejemplo","Apellido2":"Prueba","Categoria":"ALEVIN","Puntos":"10,5"},
                       {"Num":2,"Licencia":900004,"Nombre":"Baja","Apellido1":"Borrada","Apellido2":"","Categoria":"ABSOLUTO","Puntos":"0"}]}
            """, await Get("Ligas_DatosEquipo?liga=7001&IdEquipo=45000&" + C));
        IgualQue("""{"resultado":"Selecciona un equipo","Equipo":[]}""", await Get("Ligas_DatosEquipo?liga=7001&" + C));
        IgualQue("""{"resultado":"001","Equipo":[]}""", await Get("Ligas_DatosEquipo?liga=7001&IdEquipo=45000"));
    }

    [Fact]
    public async Task Ligas_ControlAcceso_no_existe_en_la_fachada()
    {
        var cliente = Api().CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri("/API/Produccion/Ligas_ControlAcceso", UriKind.Relative))).StatusCode);
    }

    [Theory]
    [InlineData("Hasta el 09/01.\r\nPago \"online\".", "Hasta el /01.Pago 22online22.")]
    [InlineData("2009\t", "20")]
    public void Limpia2_de_Ligas_Info_borra_todos_los_09(string texto, string esperado)
    {
        Assert.Equal(esperado, LigasLegacy.Limpia2Info(DatosTorneoLegacy.Escape(texto)));
    }
}
