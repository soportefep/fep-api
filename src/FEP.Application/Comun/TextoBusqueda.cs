using System.Globalization;
using System.Text;

namespace FEP.Application.Comun;

/// <summary>Texto preparado para comparar en búsquedas: en minúsculas y sin tildes («Peña» y «PENA» coinciden).</summary>
public static class TextoBusqueda
{
    public static string Normalizar(string? texto)
    {
        var sb = new StringBuilder();
        foreach (var c in (texto ?? string.Empty).Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }
        return sb.ToString();
    }
}
