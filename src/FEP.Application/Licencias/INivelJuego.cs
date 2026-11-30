namespace FEP.Application.Licencias;

/// <summary>
/// Nivel de juego y renovación recreativa de una licencia. Ficha.asp los pedía en cada consulta a un servicio de
/// terceros (Sunpad) con credenciales escritas en el código; la fachada no lo llama (decisión del 30/11/2026: «igual que
/// hoy, sin escribir»; el nivel se leerá de la BD o se omite). Mientras no haya fuente, <see cref="SinNivelJuego"/>.
/// </summary>
public interface INivelJuego
{
    /// <summary>Nivel (0 si no se conoce) y «S»/«N» de la renovación recreativa («» si no se conoce).</summary>
    Task<(double Nivel, string RenovadoRecreativa)> ConsultarAsync(int licencia, CancellationToken ct);
}

/// <summary>Sin fuente de nivel: lo mismo que respondía Ficha.asp cuando Sunpad no encontraba al jugador (0 y «»).</summary>
public sealed class SinNivelJuego : INivelJuego
{
    public Task<(double Nivel, string RenovadoRecreativa)> ConsultarAsync(int licencia, CancellationToken ct) =>
        Task.FromResult((0d, string.Empty));
}
