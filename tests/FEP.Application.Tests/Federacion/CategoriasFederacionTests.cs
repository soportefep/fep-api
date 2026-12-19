using FEP.Application.Federacion;
using FEP.Application.Rankings;

namespace FEP.Application.Tests.Federacion;

/// <summary>Las categorías de las estadísticas de una federación usan la misma regla que las de un jugador.</summary>
public sealed class CategoriasFederacionTests
{
    [Fact]
    public void Cada_edad_cae_en_la_categoria_cuyo_tramo_la_contiene()
    {
        for (var edad = 1; edad <= 110; edad++)
        {
            var tramo = Assert.Single(ConsultarDatosFederacion.Categorias, c => edad >= c.Desde && (c.Hasta is null || edad <= c.Hasta));
            Assert.Equal(ConsultarEstadisticasJugador.CategoriaPorEdad(edad), tramo.Categoria);
        }
    }
}
