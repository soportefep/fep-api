using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Api.Tests.Competicion;

/// <summary>Excel de posibles clasificados de la Copa (<c>/api/v1/competicion/equipos/copa/{id}/excel</c>).</summary>
public sealed class ExcelCopaApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Ruta = "/api/v1/competicion/equipos/copa/7600/excel";

    /// <summary>Un .xlsx mínimo (basta con que empiece como un ZIP).</summary>
    private static readonly byte[] Xlsx = [0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x06, 0x00, 0x08, 0x00];

    /// <summary>Un .xls mínimo (documento compuesto de Office).</summary>
    private static readonly byte[] Xls = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0x00, 0x00];

    private sealed class Falso : IExcelCopaRepository, IEnvioCorreo, IReloj
    {
        public ExcelCopaTorneoFila? Torneo { get; set; } = new("Copa de prueba", "S", new DateTime(2026, 7, 1, 23, 59, 0), true,
        [
            new(1, 1, "Federación Madrileña", "CLAVE-MADRID", "madrid@ejemplo.test"),
            new(2, 4, "Federación Balear", "CLAVE-BALEAR", null),
        ]);

        public List<CorreoSaliente> Correos { get; } = [];

        public bool Envia { get; set; } = true;

        public Task<ExcelCopaTorneoFila?> TorneoAsync(int idTorneo, CancellationToken ct) => Task.FromResult(idTorneo == 7600 ? Torneo : null);

        public bool Configurado => true;

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Add(correo);
            return Task.FromResult(Envia);
        }

        public DateTimeOffset AhoraMadrid => new(2026, 6, 15, 10, 30, 0, TimeSpan.FromHours(2));

        public DateTimeOffset AhoraUtc => AhoraMadrid.ToUniversalTime();

        public DateOnly HoyMadrid => DateOnly.FromDateTime(AhoraMadrid.DateTime);
    }

    private HttpClient Cliente(Falso falso) => fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        s.AddSingleton<IExcelCopaRepository>(falso);
        s.AddSingleton<IEnvioCorreo>(falso);
        s.AddSingleton<IReloj>(falso);
        s.AddSingleton(new OpcionesPreinscripcion { EmailCompeticion = "competicion@ejemplo.test" });
        s.AddSingleton(new IntentosClaveClub(falso));
    })).CreateClient();

    private static async Task<(HttpStatusCode Estado, JsonElement Json)> Mandar(HttpClient c, string? clave, byte[]? excel, string nombre = "posibles.xlsx")
    {
        using var form = new MultipartFormDataContent();
        if (clave is not null)
        {
            form.Add(new StringContent(clave), "clave");
        }

        if (excel is not null)
        {
            form.Add(new ByteArrayContent(excel), "excel", nombre);
        }

        var r = await c.PostAsync(new Uri(Ruta, UriKind.Relative), form);
        var texto = await r.Content.ReadAsStringAsync();
        return (r.StatusCode, texto.Length == 0 ? default : JsonDocument.Parse(texto).RootElement);
    }

    [Fact]
    public async Task Con_la_clave_de_una_federacion_el_Excel_llega_a_competicion_con_copia_a_ella()
    {
        var falso = new Falso();

        var (estado, json) = await Mandar(Cliente(falso), " clave-madrid ", Xlsx);

        Assert.Equal(HttpStatusCode.Created, estado);
        Assert.Equal("Federación Madrileña", json.GetProperty("federacion").GetString());
        Assert.True(json.GetProperty("copiaFederacion").GetBoolean());
        var correo = Assert.Single(falso.Correos);
        Assert.Equal(("competicion@ejemplo.test", "madrid@ejemplo.test"), (correo.Para, correo.Copia));
        Assert.Equal("Excel de posibles clasificados: Copa de prueba · Federación Madrileña", correo.Asunto);
        Assert.Equal("7600-fed1-posibles-clasificados.xlsx", correo.Adjunto!.Nombre);
        Assert.Equal(Xlsx, correo.Adjunto.Contenido);
        Assert.Null(correo.OtroAdjunto);
    }

    [Fact]
    public async Task Una_federacion_sin_email_tambien_lo_manda_y_un_xls_vale()
    {
        var falso = new Falso();

        var (estado, json) = await Mandar(Cliente(falso), "CLAVE-BALEAR", Xls, "posibles.XLS");

        Assert.Equal(HttpStatusCode.Created, estado);
        Assert.False(json.GetProperty("copiaFederacion").GetBoolean());
        var correo = Assert.Single(falso.Correos);
        Assert.Null(correo.Copia);
        Assert.Equal(("7600-fed4-posibles-clasificados.xls", "application/vnd.ms-excel"), (correo.Adjunto!.Nombre, correo.Adjunto.Tipo));
    }

    [Fact]
    public async Task Con_una_clave_que_no_es_de_ninguna_federacion_se_dice_y_no_se_manda_nada()
    {
        // En el ASP, una federación sin acceso en el torneo hacía que la página se parara.
        var falso = new Falso();

        var (estado, json) = await Mandar(Cliente(falso), "CLAVE-QUE-NO-EXISTE", Xlsx);

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Equal("clave", json.GetProperty("motivo").GetString());
        Assert.StartsWith("La clave no es la de ninguna federación", json.GetProperty("detail").GetString(), StringComparison.Ordinal);
        Assert.Empty(falso.Correos);
    }

    [Theory]
    [InlineData("posibles.pdf")]   // otra extensión
    [InlineData("posibles.xls")]   // dice .xls pero es un .xlsx
    public async Task Solo_se_admite_un_Excel_de_verdad(string nombre)
    {
        var falso = new Falso();

        var (estado, json) = await Mandar(Cliente(falso), "CLAVE-MADRID", Xlsx, nombre);

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Equal("El archivo tiene que ser un Excel (.xlsx o .xls).", json.GetProperty("detail").GetString());
        Assert.Empty(falso.Correos);
    }

    [Fact]
    public async Task Sin_Excel_o_demasiado_grande_no_se_manda()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);

        var (sin, json) = await Mandar(cliente, "CLAVE-MADRID", null);
        Assert.Equal(HttpStatusCode.BadRequest, sin);
        Assert.Equal("Adjunta el Excel con los posibles clasificados.", json.GetProperty("detail").GetString());

        var grande = new byte[ExcelCopa.MaximoExcel + 1];
        Xlsx.CopyTo(grande, 0);
        (var estado, json) = await Mandar(cliente, "CLAVE-MADRID", grande);
        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.StartsWith("El Excel no puede pasar de", json.GetProperty("detail").GetString(), StringComparison.Ordinal);
        Assert.Empty(falso.Correos);
    }

    [Fact]
    public async Task Con_el_plazo_cerrado_o_fuera_de_la_Copa_no_se_puede()
    {
        var falso = new Falso();
        var cliente = Cliente(falso);
        falso.Torneo = falso.Torneo! with { FinInscripcion = new DateTime(2026, 6, 1) };

        var (cerrada, json) = await Mandar(cliente, "CLAVE-MADRID", Xlsx);
        Assert.Equal(HttpStatusCode.Conflict, cerrada);
        Assert.Equal("inscripcion-cerrada", json.GetProperty("motivo").GetString());

        var formulario = await cliente.GetFromJsonAsync<JsonElement>(new Uri(Ruta, UriKind.Relative));
        Assert.False(formulario.GetProperty("abierta").GetBoolean());

        falso.Torneo = falso.Torneo with { FinInscripcion = new DateTime(2026, 7, 1), Copa = false };
        Assert.Equal(HttpStatusCode.NotFound, (await Mandar(cliente, "CLAVE-MADRID", Xlsx)).Estado);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri(Ruta, UriKind.Relative))).StatusCode);
        Assert.Empty(falso.Correos);
    }

    [Fact]
    public async Task Si_el_email_no_sale_se_dice_que_no_se_ha_mandado()
    {
        var falso = new Falso { Envia = false };

        var (estado, json) = await Mandar(Cliente(falso), "CLAVE-MADRID", Xlsx);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, estado);
        Assert.StartsWith("No se ha podido mandar el Excel", json.GetProperty("detail").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_formulario_dice_si_esta_abierta()
    {
        var formulario = await Cliente(new Falso()).GetFromJsonAsync<JsonElement>(new Uri(Ruta, UriKind.Relative));

        Assert.Equal(("Copa de prueba", true), (formulario.GetProperty("torneo").GetString(), formulario.GetProperty("abierta").GetBoolean()));
    }
}
