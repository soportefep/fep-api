using System.Globalization;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

public sealed partial class ModificacionEquipo
{
    /// <summary>
    /// Selecciones (<see cref="SeleccionEquipo"/>): la opción de cada jugador/a, la categoría en la que juega (menores) y, con
    /// «Licencia», los tres años de licencia por la federación. Marca el error en el jugador/a y avisa del documento que hay que
    /// mandar con «Nacido» o «Residente». Solo a los que entran ahora o cambian de opción: los demás ya los aceptó la inscripción.
    /// Fuera de las selecciones no hace nada y devuelve <c>null</c>.
    /// </summary>
    private async Task<IReadOnlyList<JugadorSeleccionFila>?> ComprobarSeleccionAsync(
        EquipoEdicionFila e, ModificarEquipoDto p, IReadOnlyDictionary<int, JugadorEquipoActualFila> actuales,
        List<ComprobacionJugadorDto> jugadores, List<string> avisos, int anio, CancellationToken ct)
    {
        var seleccion = SeleccionEquipo.De(e.Modalidad, anio);
        if (seleccion is null)
        {
            return null;
        }

        var elegidas = SeleccionEquipo.Elegidas(p);
        string? Elegida(int licencia) => SeleccionEquipo.Opcion(elegidas.GetValueOrDefault(licencia).Opcion);
        string? Antes(int licencia) => SeleccionEquipo.Opcion(actuales.GetValueOrDefault(licencia)?.Opcion);
        bool Cambia(ComprobacionJugadorDto j) => j.Nuevo || Antes(j.Licencia) != Elegida(j.Licencia);

        var mirar = jugadores.Where(j => j.Error is null && Elegida(j.Licencia) == SeleccionEquipo.Licencia && Cambia(j)).Select(j => j.Licencia).ToList();
        var federacion = int.TryParse(Texto.Limpio(e.Equipo), NumberStyles.None, CultureInfo.InvariantCulture, out var f) ? f : 0;
        var anios = mirar.Count == 0 ? new Dictionary<int, int>()
            : await repositorio.AniosLicenciaAsync(mirar, federacion, SeleccionEquipo.AniosLicencia(anio), ct).ConfigureAwait(false);

        List<JugadorSeleccionFila> filas = [];
        for (var k = 0; k < jugadores.Count; k++)
        {
            var j = jugadores[k];
            var opcion = Elegida(j.Licencia);
            var categoria = seleccion.ConCategoriaJuego ? SeleccionEquipo.CategoriaJuego(elegidas.GetValueOrDefault(j.Licencia).Categoria) : null;
            var error = j.Error
                ?? (opcion is null ? "Elige la opción del jugador/a." : null)
                ?? (seleccion.ConCategoriaJuego && categoria is null ? "Elige la categoría en la que juega." : null)
                ?? (mirar.Contains(j.Licencia) && anios.GetValueOrDefault(j.Licencia) < SeleccionEquipo.AniosLicencia(anio).Count
                    ? $"Sin licencia en {seleccion.Anios}" : null);
            if (error is not null)
            {
                jugadores[k] = j with { Error = error };
                continue;
            }

            // La categoría que se enseña sigue siendo la de edad, como la Cat.Edad del ASP; la de juego se guarda en Categoria.
            filas.Add(new(j.Licencia, opcion!, categoria));
            if (Cambia(j) && SeleccionEquipo.Documento(opcion!, j.Nombre) is { } aviso)
            {
                avisos.Add(aviso);
            }
        }
        return filas;
    }
}
