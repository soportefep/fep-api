using FEP.Infrastructure.Datos.Repositorios.Competicion;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>Sede de un torneo con segunda sede (<c>Club2</c>), como Campeonatos.asp.</summary>
public sealed class SedeTests
{
    [Theory]
    [InlineData("Club A", null, "Club A")]
    [InlineData("Club A", " ", "Club A")]
    [InlineData("Club A ", " Pistas B", "Club A y Pistas B")]
    [InlineData(null, " Pistas B ", "Pistas B")]
    [InlineData("", "Pistas B", "Pistas B")]
    [InlineData(null, null, null)]
    public void Es_el_club_y_la_segunda_sede_o_la_que_haya(string? club, string? club2, string? sede) =>
        Assert.Equal(sede, Sede.Nombre(club, club2));
}
