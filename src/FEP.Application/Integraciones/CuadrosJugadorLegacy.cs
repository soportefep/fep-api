using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Legacy;

namespace FEP.Application.Integraciones;

/// <summary>
/// Fachada Legacy de Cat_Visibles y CampeonatosJugador (TorneosJugador.asp): mismas reglas y misma respuesta que la API
/// antigua (ver docs/api-antigua/competicion.md). Los parámetros ya llegan limpios y no vacíos.
/// </summary>
public sealed class CuadrosJugadorLegacy(ICuadrosJugadorRepository repositorio, IReloj reloj)
{
    public const string Correcto = "100";

    // ── Cat_Visibles ──────────────────────────────────────────────────────────────────────────────────

    public static CatVisiblesErrorLegacy CatVisiblesError(string estado) => new(estado, []);

    /// <summary>
    /// Cuadros visibles de la categoría ABSOLUTO de un torneo, por género. Torneo inexistente → 003; cuadros ocultos
    /// (<c>VerCuadros = 'N'</c>) → 004. Un género sale vacío si la primera fila de su desglose no tiene <c>VerCuadros = 'S'</c>.
    /// </summary>
    public async Task<Resultado<object>> CatVisiblesAsync(string id, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(id, out var idPrueba))
        {
            return Resultado<object>.Invalido("id", "id debe ser un número.");
        }

        var (existe, verCuadros) = await repositorio.VerCuadrosTorneoAsync(idPrueba, ct).ConfigureAwait(false);
        if (!existe)
        {
            return Resultado<object>.Ok(CatVisiblesError("003"));
        }

        if (verCuadros == "N")
        {
            return Resultado<object>.Ok(CatVisiblesError("004"));
        }

        var verPorGenero = await repositorio.VerCuadrosPorGeneroAsync(idPrueba, ct).ConfigureAwait(false);
        var cuadros = await repositorio.CuadrosAbsolutoAsync(idPrueba, ct).ConfigureAwait(false);

        // La descripción es una variable del ASP que no se reinicia: si un cuadro no tiene texto propio, hereda la del
        // anterior, también entre un género y el siguiente.
        string? descripcion = string.Empty;
        IReadOnlyList<CuadroVisibleLegacy> Genero(string genero)
        {
            var lista = new List<CuadroVisibleLegacy>();
            if (!verPorGenero.TryGetValue(genero, out var ver) || ver != "S")
            {
                return lista;
            }

            foreach (var c in cuadros.Where(c => c.Genero == genero))
            {
                var (texto, visible) = ReglasCuadros.Descripcion(c.Cuadro, c.Nivel, c.Cat2, c.ConsolaNivel);
                if (texto is not null)
                {
                    descripcion = texto;
                }

                if (c.TieneNombre)
                {
                    descripcion = c.Nombre;
                }

                // El ASP se saltaba la línea pero contaba igual, y si era la primera escribía «[,{…}]» (JSON roto).
                if (visible)
                {
                    lista.Add(new CuadroVisibleLegacy(
                        c.Nivel, genero, LimpiarAsp.Rtrim(c.Categoria), LimpiarAsp.Rtrim(c.Cuadro), LimpiarAsp.Rtrim(descripcion)));
                }
            }

            return lista;
        }

        var masculinos = Genero("M");
        var femeninos = Genero("F");
        var mixtos = Genero("X");
        return Resultado<object>.Ok(new CatVisiblesLegacy(Correcto, masculinos, femeninos, mixtos));
    }

    // ── CampeonatosJugador ────────────────────────────────────────────────────────────────────────────

    public static CampeonatosJugadorLegacy CampeonatosError(string estado) => new(estado, []);

    /// <summary>
    /// Torneos de un jugador: inscrito, compitiendo, abiertos a los que puede apuntarse y en juego (estos últimos, de
    /// toda su federación y la FEP, como hoy). Sin ficha → 007. Sin licencia de jugador con club (hoy, error 500) → 007.
    /// </summary>
    public async Task<Resultado<CampeonatosJugadorLegacy>> CampeonatosAsync(string licjugador, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(licjugador, out var licencia))
        {
            return Resultado<CampeonatosJugadorLegacy>.Invalido("licjugador", "licjugador debe ser un número.");
        }

        if (!await repositorio.FichaExisteAsync(licencia, ct).ConfigureAwait(false)
            || await repositorio.JugadorAsync(licencia, ct).ConfigureAwait(false) is not { } jugador)
        {
            return Resultado<CampeonatosJugadorLegacy>.Ok(CampeonatosError("007"));
        }

        var filas = await repositorio.CampeonatosAsync(licencia, jugador, reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false);
        return Resultado<CampeonatosJugadorLegacy>.Ok(new CampeonatosJugadorLegacy(Correcto, [.. filas.Select(f => new CampeonatoJugadorLegacy(
            f.IdPrueba, LimpiarAsp.Rtrim(f.Torneo), LimpiarAsp.Rtrim(f.Club), FormatoVb.FechaCorta(f.FechaInicio), FormatoVb.FechaCorta(f.FechaFin),
            FormatoVb.FechaHoraCorta(f.FechaInscripcion),
            f.Estado is EstadoCampeonato.Inscrito or EstadoCampeonato.Compitiendo ? (f.Aleatorio ?? string.Empty).Replace(" ", "", StringComparison.Ordinal) : null,
            f.Estado switch
            {
                EstadoCampeonato.Inscrito => "inscrito",
                EstadoCampeonato.Compitiendo => "compitiendo",
                EstadoCampeonato.Abierto => "abierto",
                _ => "en_juego",
            }))]));
    }
}
