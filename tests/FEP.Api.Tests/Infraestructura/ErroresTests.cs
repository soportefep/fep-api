using System.Net;

namespace FEP.Api.Tests.Infraestructura;

/// <summary>Los errores responden siempre en formato ProblemDetails (application/problem+json).</summary>
public sealed class ErroresTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    [Fact]
    public async Task Una_ruta_inexistente_responde_404_ProblemDetails()
    {
        var respuesta = await fabrica.CreateClient().GetAsync(new Uri("/api/v1/no-existe", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
    }
}
