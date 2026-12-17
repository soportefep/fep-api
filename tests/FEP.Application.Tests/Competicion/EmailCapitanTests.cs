using FEP.Application.Competicion;
using FEP.Application.Licencias;

namespace FEP.Application.Tests.Competicion;

/// <summary>El email del capitán/a es el de la ficha de su licencia y el de ninguna otra persona.</summary>
public sealed class EmailCapitanTests
{
    /// <summary>El 500 es Ana como jugadora y Luis como técnico.</summary>
    private sealed class Falso : ISolicitudClaveRepository
    {
        public Dictionary<(char, int), FichaClaveFila> Fichas { get; } = new()
        {
            [('J', 500)] = new(1, "ANA MARÍA", null, null, "ana.capitana@ejemplo.test"),
            [('T', 500)] = new(2, "LUIS", null, null, "luis@ejemplo.test"),
        };

        public Task<FichaClaveFila?> FichaAsync(char tipo, int licencia, CancellationToken ct) => Task.FromResult(Fichas.GetValueOrDefault((tipo, licencia)));
        public Task<string> ClaveAsync(int idFicha, string nueva, CancellationToken ct) => throw new NotSupportedException();
    }

    private static async Task<string?> Email(Falso f, string? tipo, int? licencia = 500) =>
        (await new EmailCapitan(f).BuscarAsync(tipo, licencia, "ANA MARIA PRUEBA", default))?.Email;

    [Fact]
    public async Task Con_el_tipo_es_el_de_esa_licencia()
    {
        var f = new Falso();
        Assert.Equal("ana.capitana@ejemplo.test", await Email(f, "J"));
        Assert.Null(await Email(f, "J", 501));
        Assert.Null(await Email(f, "J", null));
        f.Fichas[('J', 500)] = new(1, "ANA MARÍA", null, null, " ");
        Assert.Null(await Email(f, "J"));
    }

    [Fact]
    public async Task Sin_tipo_de_licencia_solo_vale_la_ficha_con_el_nombre_del_capitan()
    {
        var f = new Falso();
        Assert.Equal("ana.capitana@ejemplo.test", await Email(f, ""));

        f.Fichas[('T', 500)] = new(2, "ANA MARIA", null, null, "otra-ana@ejemplo.test");
        Assert.Null(await Email(f, ""));
        f.Fichas.Remove(('J', 500));
        f.Fichas[('T', 500)] = new(2, "LUIS", null, null, "luis@ejemplo.test");
        Assert.Null(await Email(f, ""));
    }
}
