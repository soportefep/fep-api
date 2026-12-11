namespace FEP.Application.Rankings;

/// <summary>
/// Foto pública de un jugador: la de su ficha (<c>gESTION/Fotos/&lt;licencia&gt;.jpg</c> en la web actual) si la tiene
/// (<c>Foto</c> = S). Como en la web actual, también de los menores (decisión de la FEP, 10/12/2026).
/// </summary>
public static class FotosJugador
{
    /// <summary>Carpeta de las fotos de las fichas en la web actual.</summary>
    public const string Url = "https://www.padelfederacion.es/gESTION/Fotos/";

    /// <summary>Dirección de la foto, o <c>null</c> si no tiene.</summary>
    public static string? De(int licencia, string? foto) => foto?.Trim() == "S" ? $"{Url}{licencia}.jpg" : null;
}
