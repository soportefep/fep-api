using FEP.Infrastructure.Datos.Repositorios.Competicion;
using static FEP.Infrastructure.Datos.Repositorios.Competicion.DatosTorneoRepository;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>A qué partido de los horarios corresponde cada fila del arbitraje activo (sin BD).</summary>
public sealed class ArbitrajePartidoTests
{
    private static FilaHorarioArbitraje H(string id, string avance, string posicion, string p1, string p2, string visible = "S") =>
        new() { IdPartido = id, Genero = "F", Categoria = "ALEVIN", Nivel = "1", Avance = avance, Posicion = posicion, Pareja1 = p1, Pareja2 = p2, Visible = visible };

    [Fact]
    public void Se_busca_por_las_dos_parejas_aunque_la_posicion_coincida_con_otro_partido()
    {
        // Caso del 28644: género, categoría, nivel, avance y posición llevaban a otro horario (253); las parejas, al bueno (260).
        IReadOnlyList<FilaHorarioArbitraje> horarios = [H("253", "1", "1", "501", "502"), H("260", "1", "2", "507", "503")];
        var arbitraje = new FilaClaveArbitraje { Genero = "F", Categoria = "ALEVIN", Nivel = "1", Avance = "1", Posicion = "1", Pareja1 = "503", Pareja2 = "507" };

        Assert.Equal("260", HorarioDe(arbitraje, horarios)?.IdPartido);
    }

    [Fact]
    public void Si_dos_parejas_se_cruzan_dos_veces_vale_el_de_su_ronda_y_sin_parejas_la_posicion()
    {
        IReadOnlyList<FilaHorarioArbitraje> horarios = [H("10", "5", "1", "1", "2"), H("20", "1", "1", "1", "2"), H("30", "2", "3", "0", "0", "N"), H("31", "2", "3", "0", "0")];

        Assert.Equal("20", HorarioDe(new FilaClaveArbitraje { Avance = "1", Pareja1 = "2", Pareja2 = "1" }, horarios)?.IdPartido);
        Assert.Equal("31", HorarioDe(new FilaClaveArbitraje { Genero = "F", Categoria = "ALEVIN", Nivel = "1", Avance = "2", Posicion = "3", Pareja1 = "0" }, horarios)?.IdPartido);
        Assert.Null(HorarioDe(new FilaClaveArbitraje { Avance = "9", Pareja1 = "8", Pareja2 = "9" }, horarios));
    }
}
