namespace FEP.Application.Contenidos;

/// <summary>
/// Saneado del HTML que escribe la FEP desde la gestión (decisión del 30/11/2026: se sanea en el servidor con una lista
/// blanca de etiquetas y atributos; nada de scripts, eventos <c>on*</c> ni enlaces <c>javascript:</c>).
/// </summary>
public interface IHtmlSeguro
{
    /// <summary>HTML saneado; <c>null</c> o vacío → <c>null</c>.</summary>
    string? Sanear(string? html);

    /// <summary>Solo el texto (sin etiquetas ni entidades HTML), recortado; <c>null</c> o vacío → <c>null</c>.</summary>
    string? Texto(string? html);
}
