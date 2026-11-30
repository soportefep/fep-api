using System.Net;
using System.Text.Json.Nodes;
using FEP.Application.Competicion;
using FEP.Application.Integraciones;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Legacy;

/// <summary>Calendario, eliminatorias y actas de las ligas: el MISMO JSON que la API antigua, sus estados y su orden de comprobación.</summary>
public sealed class LigasEliminatoriasLegacyTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string C = "Org_id=ORG&Secret_Key=CLAVE";

    private static readonly EmparejamientoLigaFila Uno = new(1, 1, 45000, "Equipo Uno ");
    private static readonly EmparejamientoLigaFila Dos = new(1, 2, 45001, "Equipo Dos");
    private static readonly ResultadoEliminatoriaFila Resultado1 = new(1, 2, 1, "S", null, "A", new DateTime(2027, 3, 8, 10, 5, 0), 48);

    private static readonly PartidoEliminatoriaFila Partido1 = new(
        1, 900001, 900003, 900002, 900004, 6, 4, 6, 3, 0, 0, null, null, 1, "Ana Ejemplo", "Marta Ñúñez", "Luis Ejemplo", "Pablo Prueba");

    private static readonly PartidoEliminatoriaFila Partido2 = new(2, 900001, 900003, 900002, 800199, 4, 6, 6, 3, 7, 5, "Lesión ", null, 0);

    private sealed class Falsos : IEliminatoriasLigaRepository, ICredencialesLegacy
    {
        public Task<int?> ValidarAsync(string? orgId, string? secretKey, CancellationToken ct) =>
            Task.FromResult<int?>(orgId == "ORG" && secretKey == "CLAVE" ? 1 : null);

        public Task<int?> GrupoPorDefectoAsync(int idPrueba, CancellationToken ct) => Task.FromResult<int?>(idPrueba == 7001 ? 702 : null);

        public Task<int?> JornadaProximaAsync(int idPrueba, int idGrupo, DateTime ahora, CancellationToken ct) =>
            Task.FromResult<int?>(idGrupo == 702 ? 2 : null);

        public Task<CalendarioLigaFilas> CalendarioAsync(int idPrueba, int idGrupo, int jornada, CancellationToken ct)
        {
            IReadOnlyList<GrupoLigaFila> grupos = idPrueba != 7001 ? [] : [
                new(702, "1ª Femenina", "F", "S", 2), new(701, "1ª Masculina ", "M", "N", 1), new(704, "Sin Genero", "Z", null, 9)];
            return Task.FromResult(jornada == 1
                ? new CalendarioLigaFilas(
                    "Liga Prueba ", grupos, [1, 2], [1], [Uno, Dos], [Resultado1],
                    [new(1, new DateTime(2027, 3, 7, 18, 30, 0), null, null)], new DateTime(2027, 3, 5), new DateTime(2027, 3, 7),
                    [new(45000, "Equipo Uno ", true), new(45001, "Equipo Dos", true), new(45005, "Equipo Cinco", false)])
                : new CalendarioLigaFilas(
                    idPrueba == 7001 ? "Liga Prueba " : null, grupos, idGrupo == 702 ? [1, 2] : [], idGrupo == 702 ? [2, 3] : [],
                    [new(2, 1, 45005, "Equipo Cinco"), new(2, 2, 45000, "Equipo Uno "), new(3, 1, 45001, "Equipo Dos")], [],
                    [new(2, null, new DateTime(2027, 3, 31, 19, 0, 0), new DateTime(2027, 4, 1, 10, 0, 0))],
                    new DateTime(2027, 3, 30), new DateTime(2027, 4, 2),
                    [new(45000, "Equipo Uno ", true), new(45001, "Equipo Dos", true), new(45005, "Equipo Cinco", true)]));
        }

        public Task<IReadOnlyList<EmparejamientoLigaFila>> EquiposEliminatoriaAsync(int idPrueba, int jornada, int avance, string grupo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EmparejamientoLigaFila>>(avance == 1 && grupo == "702" ? [Uno, Dos] : []);

        public Task<DetalleEliminatoriaFilas> DetalleEliminatoriaAsync(int idPrueba, int jornada, int avance, int idGrupo, CancellationToken ct) =>
            Task.FromResult(idGrupo == 702
                ? new DetalleEliminatoriaFilas(true, "1ª Femenina", 3, [Uno, Dos], Resultado1, [Partido1], new DateTime(2027, 3, 7, 18, 30, 0))
                : new DetalleEliminatoriaFilas(false, null, null, [], null, [], null));

        public Task<ActaEliminatoriaFilas> ActaAsync(int idPrueba, int avance, int idGrupo, CancellationToken ct) =>
            Task.FromResult(new ActaEliminatoriaFilas(
                "Liga Prueba ", "1ª Femenina", 3, 45000, "Equipo Uno ", 45001, "Equipo Dos", Resultado1, [Partido1, Partido2]));
    }

    private WebApplicationFactory<Program> Api() => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        var falsos = new Falsos();
        s.AddSingleton<IEliminatoriasLigaRepository>(falsos);
        s.AddSingleton<ICredencialesLegacy>(falsos);
    }));

    private async Task<string> Get(string ruta) =>
        await Api().CreateClient().GetStringAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

    private static void IgualQue(string esperado, string recibido) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recibido)), $"Esperado:\n{esperado}\nRecibido:\n{recibido}");

    private const string GruposLiga = """
        "Grupos":[{"Genero":"Femenino","Idgrupo":702,"Grupo":"1ª Femenina"},{"Genero":"Masculino","Idgrupo":701,"Grupo":"1ª Masculina"},
                  {"Genero":"Masculino","Idgrupo":704,"Grupo":"Sin Genero"}]
        """;

    [Fact]
    public async Task Ligas_Calendario_de_una_jornada_con_resultado_horario_y_el_equipo_que_descansa()
    {
        IgualQue($$"""
            {"resultado":"100","Liga":"Liga Prueba","Grupo_Seleccionado":702,"Jornada_Seleccionada":1,{{GruposLiga}},
             "Jornadas":[{"Jornada":1},{"Jornada":2}],
             "Calendario":[{"idPartido":1,"idEquipoLocal":45000,"EquipoLocal":"Equipo Uno ","Resultado":"2/1","idEquipoVisitante":45001,
                            "EquipoVisitante":"Equipo Dos","Fecha":"07/03/2027 - 18:30"}],
             "Descansa":"Equipo Cinco"}
            """, await Get("Ligas_Calendario?liga=7001&grupo=702&jornada=1&" + C));
    }

    [Fact]
    public async Task Ligas_Calendario_sin_grupo_ni_jornada_toma_el_primer_grupo_y_la_proxima_jornada()
    {
        IgualQue($$"""
            {"resultado":"100","Liga":"Liga Prueba","Grupo_Seleccionado":702,"Jornada_Seleccionada":2,{{GruposLiga}},
             "Jornadas":[{"Jornada":1},{"Jornada":2}],
             "Calendario":[{"idPartido":2,"idEquipoLocal":45005,"EquipoLocal":"Equipo Cinco","Resultado":"--/--","idEquipoVisitante":45000,
                            "EquipoVisitante":"Equipo Uno ","Fecha":"31 Mar 19:00 ó 1 Abr 10:00"},
                           {"idPartido":3,"idEquipoLocal":45001,"EquipoLocal":"Equipo Dos","Resultado":"--/--","idEquipoVisitante":0,
                            "EquipoVisitante":"-","Fecha":"30 Mar - 2 Abr"}],
             "Descansa":""}
            """, await Get("Ligas_Calendario?liga=7001&jornada=--&" + C));
    }

    [Fact]
    public async Task Ligas_Calendario_responde_los_errores_que_el_ASP_pretendia()
    {
        IgualQue("""{"resultado":"Selecciona la liga","Liga":"","Grupo_Seleccionado":702,"Jornada_Seleccionada":null,"Calendario":[]}""",
            await Get("Ligas_Calendario?grupo=702&" + C));
        IgualQue("""{"resultado":"001","Liga":"","Grupo_Seleccionado":null,"Jornada_Seleccionada":3,"Calendario":[]}""",
            await Get("Ligas_Calendario?liga=7001&jornada=3"));
    }

    [Theory]
    [InlineData("Ligas_Calendario?liga=7001&jornada=X&" + C)]
    [InlineData("Ligas_Calendario?liga=7001&grupo=X&" + C)]
    [InlineData("Ligas_DetalleEliminatoria?liga=7001&jornada=1&partido=X&Grupo=702&" + C)]
    [InlineData("Ligas_EquiposEliminatoria?liga=X&jornada=1&partido=1&Grupo=702&" + C)]
    [InlineData("Ligas_ActaEliminatoria?liga=7001&IdEquipo=45000&Grupo=702&Jornada=X&Partido=1&" + C)]
    [InlineData("Ligas_AccesoActa?Liga=7001&Jornada=1&Partido=X&Grupo=702&" + C)]
    public async Task Un_numero_en_texto_es_400(string ruta)
    {
        var respuesta = await Api().CreateClient().GetAsync(new Uri("/API/Produccion/" + ruta, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Ligas_DetalleEliminatoria_responde_lo_mismo_que_el_ASP()
    {
        var json = await Get("Ligas_DetalleEliminatoria?liga=7001&jornada=1&partido=1&Grupo=702&" + C);

        IgualQue("""
            {"resultado":"OK","Datos":{"Grupo":"1ª Femenina","Fecha":"domingo, 7 de marzo de 2027 - 18:30"},
             "ResultadoEliminatoria":{"EquipoLocal":"Equipo Uno","EquipoVisitante":"Equipo Dos","Resultado":"2 / 1"},
             "Partidos":[
              {"Num":1,"Pareja1_jug1":"900001","Pareja1_jug2":"900003","Pareja1":"Ana Ejemplo - Marta Ñúñez","Pareja2_jug1":"900002",
               "Pareja2_jug2":"900004","Pareja2":"Luis Ejemplo - Pablo Prueba","Resultado":"6-4/6-3"},
              {"Num":2,"Pareja1_jug1":"","Pareja1_jug2":"","Pareja2_jug1":"","Pareja2_jug2":"","Pareja1":" - ","Pareja2":" - ","Resultado":"-/-"},
              {"Num":3,"Pareja1_jug1":"","Pareja1_jug2":"","Pareja1":" - ","Pareja2_jug1":"","Pareja2_jug2":"","Pareja2":" - ","Resultado":"-/-"}]}
            """, json);
        // El partido 2 lleva los campos en otro orden, como hoy.
        Assert.Contains("""{"Num":2,"Pareja1_jug1":"","Pareja1_jug2":"","Pareja2_jug1":"","Pareja2_jug2":"","Pareja1":" - ","Pareja2":" - ","Resultado":"-/-"}""", json, StringComparison.Ordinal);
        Assert.Contains("""{"Num":3,"Pareja1_jug1":"","Pareja1_jug2":"","Pareja1":" - ","Pareja2_jug1":"",""", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ligas_DetalleEliminatoria_comprueba_en_el_orden_del_ASP_y_con_un_grupo_inexistente_responde_vacio()
    {
        IgualQue("""{"resultado":"Selecciona la liga","Equipo":[]}""", await Get("Ligas_DetalleEliminatoria?" + C));
        IgualQue("""{"resultado":"Selecciona una Jornada","Equipo":[]}""", await Get("Ligas_DetalleEliminatoria?liga=7001&partido=1&" + C));
        IgualQue("""{"resultado":"Selecciona una Eliminatoria","Equipo":[]}""", await Get("Ligas_DetalleEliminatoria?liga=7001&jornada=1&Grupo=702&" + C));
        IgualQue("""{"resultado":"Selecciona un grupo","Equipo":[]}""", await Get("Ligas_DetalleEliminatoria?liga=7001&jornada=1&partido=1&" + C));
        IgualQue("""{"resultado":"Error de autentificación","Equipo":[]}""", await Get("Ligas_DetalleEliminatoria?liga=7001&jornada=1&partido=1&Grupo=702"));
        IgualQue("""
            {"resultado":"OK","Datos":{"Grupo":"","Fecha":"Pendiente de Asignar"},
             "ResultadoEliminatoria":{"EquipoLocal":"","EquipoVisitante":"","Resultado":"-- / --"},
             "Partidos":[{"Num":1,"Pareja1_jug1":"","Pareja1_jug2":"","Pareja1":" - ","Pareja2_jug1":"","Pareja2_jug2":"","Pareja2":" - ","Resultado":"-/-"}]}
            """, await Get("Ligas_DetalleEliminatoria?liga=7001&jornada=1&partido=1&Grupo=1&" + C));
    }

    [Fact]
    public async Task Ligas_EquiposEliminatoria_da_los_dos_equipos_sin_recortar_y_null_si_no_hay()
    {
        IgualQue("""
            {"resultado":"OK","Local":{"NumLocal":45000,"EquipoLocal":"Equipo Uno "},"Visitante":{"NumVisitante":45001,"EquipoVisitante":"Equipo Dos"}}
            """, await Get("Ligas_EquiposEliminatoria?liga=7001&jornada=1&partido=1&Grupo=702&" + C));
        IgualQue("""
            {"resultado":"OK","Local":{"NumLocal":null,"EquipoLocal":""},"Visitante":{"NumVisitante":null,"EquipoVisitante":""}}
            """, await Get("Ligas_EquiposEliminatoria?liga=7001&jornada=1&partido=9&Grupo=702&" + C));
        IgualQue("""{"resultado":"Error de autentificación","Equipo":[]}""", await Get("Ligas_EquiposEliminatoria?liga=7001&jornada=1&partido=1&Grupo=702"));
    }

    [Fact]
    public async Task Ligas_ActaEliminatoria_responde_lo_mismo_que_el_ASP()
    {
        var json = await Get("Ligas_ActaEliminatoria?liga=7001&IdEquipo=45001&Grupo=702&Jornada=1&Partido=1&" + C);

        IgualQue("""
            {"resultado":"OK","Liga":"Liga Prueba","Grupo":"1ª Femenina","Jornada":1,"Enfrentamiento":"Equipo Uno  vs Equipo Dos",
             "NumPartidosEliminatoria":3,
             "Plantilla":"https://www.padelfederacion.es/gESTION/Liga_Acta_Pdf.asp?Liga=7001&Grupo=702&NumLocal=45000&NumVisitante=45001&Partido=1&Jornada=1",
             "EstadoActa":"El acta ha sido confirmada por el sistema el lunes, 8 de marzo de 2027 a las 10:05",
             "Eliminatoria":{"EquipoLocal":"Equipo Uno","VictoriasLocal":"2","WOLocal":"N","GanaLocal":"S","EquipoVisitante":"Equipo Dos",
                             "VictoriasVisitante":"1","WOVisitante":"N","GanaVisitante":"N"},
             "Partidos":[
              {"NumPartido":1,"Jug1Local":"900001","Jug2Local":"900003","Set1Local":6,"Set2Local":6,"Set3Local":0,"ObsLocal":"","GanaLocal":"S",
               "Jug1Visitante":"900002","Jug2Visitante":"900004","Set1Visitante":4,"Set2Visitante":3,"Set3Visitante":0,"ObsVisitante":"","GanaVisitante":"-"},
              {"NumPartido":2,"Jug1Local":"900001","Jug2Local":"900003","Set1Local":4,"Set2Local":6,"Set3Local":7,"ObsLocal":"Lesión","GanaLocal":"-",
               "JugVisitante":"900002","Jug2Visitante":"800199","Set1Visitante":6,"Set2Visitante":3,"Set3Visitante":5,"ObsVisitante":"","GanaVisitante":"S"},
              {"NumPartido":3,"Jug1Local":"-","Jug2Local":"-","Set1Local":0,"Set2Local":0,"Set3Local":0,"ObsLocal":"","GanaLocal":"-",
               "JugVisitante":"-","Jug2Visitante":"-","Set1Visitante":0,"Set2Visitante":0,"Set3Visitante":0,"ObsVisitante":"","GanaVisitante":"-"}]}
            """, json);
        Assert.Contains("\"GanaLocal\":\"S\",\"Jug1Visitante\":\"900002\",\"Jug2Visitante\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ligas_ActaEliminatoria_comprueba_en_el_orden_del_ASP()
    {
        IgualQue("""{"resultado":"Selecciona un equipo"}""", await Get("Ligas_ActaEliminatoria?liga=7001&" + C));
        IgualQue("""{"resultado":"Selecciona una categoría"}""", await Get("Ligas_ActaEliminatoria?liga=7001&IdEquipo=45000&" + C));
        IgualQue("""{"resultado":"Selecciona una Jornada"}""", await Get("Ligas_ActaEliminatoria?liga=7001&IdEquipo=45000&Grupo=702&" + C));
        IgualQue("""{"resultado":"Selecciona un Partido"}""", await Get("Ligas_ActaEliminatoria?liga=7001&IdEquipo=45000&Grupo=702&Jornada=1&" + C));
        IgualQue("""{"resultado":"001"}""", await Get("Ligas_ActaEliminatoria?liga=7001&IdEquipo=45000&Grupo=702&Jornada=1&Partido=1"));
    }

    [Fact]
    public async Task Ligas_AccesoActa_usa_la_clave_result_y_comprueba_primero_las_credenciales()
    {
        IgualQue("""
            {"result":"OK","enfrentamiento":"Equipo Uno  vsEquipo Dos","idLocal":45000,"EquipoLocal":"Equipo Uno ","idVisitante":45001,"EquipoVisitante":"Equipo Dos"}
            """, await Get("Ligas_AccesoActa?Liga=7001&Jornada=1&Partido=1&Grupo=702&" + C));
        IgualQue("""
            {"result":"Error de Autentificación","enfrentamiento":"","idLocal":null,"EquipoLocal":"","idVisitante":null,"EquipoVisitante":""}
            """, await Get("Ligas_AccesoActa"));
        IgualQue("""
            {"result":"Selecciona un número de Partido","enfrentamiento":"","idLocal":null,"EquipoLocal":"","idVisitante":null,"EquipoVisitante":""}
            """, await Get("Ligas_AccesoActa?Liga=7001&Jornada=1&" + C));
    }

    [Theory]
    [InlineData("P", null, "El equipo Equipo Dos a&uacute;n no ha confirmado el acta")]
    [InlineData("A", 7, "El acta ha sido confirmada el lunes, 8 de marzo de 2027 a las 10:05")]
    [InlineData("D", 7, "El acta ha sido  denegada el lunes, 8 de marzo de 2027 a las 10:05. La Federaci&oacute;n se pondr&aacute; en contacto con vosotros para aclarar el acta.")]
    [InlineData("X", null, "")]
    public void EstadoActa_como_el_ASP(string estado, int? quien, string esperado)
    {
        var resultado = Resultado1 with { VerificadoEstado = estado, VerificadoQuien = quien };

        Assert.Equal(esperado, EliminatoriasLigaLegacy.EstadoActa(resultado, "Equipo Dos"));
    }

    [Fact]
    public void Descansa_solo_mira_el_ultimo_equipo_y_solo_con_un_numero_impar_hasta_19()
    {
        EquipoJornadaFila Equipo(int n, bool juega) => new(n, "E" + n, juega);

        Assert.Equal("E3", EliminatoriasLigaLegacy.Descansa([Equipo(1, true), Equipo(2, true), Equipo(3, false)]));
        Assert.Equal("", EliminatoriasLigaLegacy.Descansa([Equipo(1, false), Equipo(2, true), Equipo(3, true)]));   // descansa el 1: no lo ve
        Assert.Equal("", EliminatoriasLigaLegacy.Descansa([Equipo(1, true), Equipo(2, false)]));
        Assert.Equal("", EliminatoriasLigaLegacy.Descansa([.. Enumerable.Range(1, 21).Select(n => Equipo(n, n != 21))]));
    }

    [Fact]
    public void Las_fechas_de_la_jornada_juntan_el_mes_si_es_el_mismo()
    {
        Assert.Equal("7 - 9 Nov", EliminatoriasLigaLegacy.FechasJornada(new DateTime(2026, 11, 7), new DateTime(2026, 11, 9)));
        Assert.Equal("30 Nov - 2 Dic", EliminatoriasLigaLegacy.FechasJornada(new DateTime(2026, 11, 30), new DateTime(2026, 12, 2)));
        Assert.Equal("", EliminatoriasLigaLegacy.FechasJornada(null, new DateTime(2026, 12, 2)));
    }
}
