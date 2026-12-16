using System.Globalization;
using System.Text;

namespace FEP.Application.MiPortal;

/// <summary>Lo que lleva impreso el carné virtual de una licencia.</summary>
public sealed record CarnetDatos(
    string Nombre, string Apellidos, string? Dni, string TipoLicencia, int Licencia, int Temporada, string? Club,
    string? Federacion, DateTime? ValidaHasta, DateTime? FechaNacimiento, byte[]? FotoJpeg);

/// <summary>
/// Carné virtual en PDF del tamaño de una tarjeta (ISO ID-1, 85,6 × 54 mm), sin dependencias: texto en Helvetica
/// (WinAnsi, con tildes y eñes) y la foto de la ficha si es JPEG. El PDF se escribe a mano porque solo hacen falta
/// rectángulos, texto y una imagen.
/// </summary>
public static class CarnetPdf
{
    private const double Ancho = 242.65;
    private const double Alto = 153.07;
    private static readonly Encoding Latin1 = Encoding.Latin1;

    public static byte[] Generar(CarnetDatos d)
    {
        var foto = d.FotoJpeg is { Length: > 0 } && Jpeg.Leer(d.FotoJpeg) is { } j ? j : (Jpeg?)null;
        var c = new StringBuilder();

        // Fondo y franja superior azul FEP con una línea amarilla.
        Rect(c, 0, 0, Ancho, Alto, "0.965 0.973 0.988");
        Rect(c, 0, Alto - 34, Ancho, 34, "0.043 0.161 0.341");
        Rect(c, 0, Alto - 36.5, Ancho, 2.5, "0.984 0.745 0.141");
        Texto(c, "F2", 8.2, 10, Alto - 15, "1 1 1", "FEDERACIÓN ESPAÑOLA DE PÁDEL");
        Texto(c, "F1", 6.2, 10, Alto - 25.5, "0.80 0.86 0.95", $"LICENCIA DE {d.TipoLicencia.ToUpperInvariant()} · TEMPORADA {d.Temporada}");

        // Foto (o hueco con las iniciales).
        const double fx = 10, fy = 22, fw = 58, fh = 74;
        if (foto is { } f)
        {
            c.Append(Inv($"q {fw:0.##} 0 0 {fh:0.##} {fx:0.##} {fy:0.##} cm /Im1 Do Q\n"));
        }
        else
        {
            Rect(c, fx, fy, fw, fh, "0.85 0.88 0.93");
            var iniciales = string.Concat(new[] { d.Nombre, d.Apellidos }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => char.ToUpperInvariant(s.Trim()[0])));
            Texto(c, "F2", 20, fx + fw / 2 - iniciales.Length * 6.2, fy + fh / 2 - 7, "0.45 0.52 0.62", iniciales);
        }

        // Datos.
        const double x = 78;
        var y = Alto - 52;
        Texto(c, "F2", 10.5, x, y, "0.043 0.161 0.341", Cortar(d.Nombre.ToUpperInvariant(), 26));
        y -= 11.5;
        Texto(c, "F2", 8.5, x, y, "0.043 0.161 0.341", Cortar(d.Apellidos.ToUpperInvariant(), 32));
        y -= 14;
        // Licencia y DNI en la misma fila.
        if (!string.IsNullOrWhiteSpace(d.Dni))
        {
            var yDni = y;
            Texto(c, "F1", 5.2, x + 78, yDni, "0.40 0.45 0.55", "DNI");
            Texto(c, "F2", 9.5, x + 78, yDni - 10, "0.10 0.12 0.16", d.Dni.Trim());
        }
        Campo(c, x, ref y, "Nº LICENCIA", d.Licencia.ToString(CultureInfo.InvariantCulture), grande: true);
        if (!string.IsNullOrWhiteSpace(d.Club))
        {
            Campo(c, x, ref y, "CLUB", Cortar(d.Club.Trim(), 34));
        }
        if (!string.IsNullOrWhiteSpace(d.Federacion))
        {
            Campo(c, x, ref y, "FEDERACIÓN", Cortar(d.Federacion.Trim(), 34));
        }

        // Pie: validez.
        Rect(c, 0, 0, Ancho, 15, "0.043 0.161 0.341");
        var validez = d.ValidaHasta is { } v ? $"VÁLIDA HASTA {v:dd/MM/yyyy}" : $"TEMPORADA {d.Temporada}";
        Texto(c, "F2", 6.5, 10, 5, "1 1 1", validez);
        Texto(c, "F1", 5.5, Ancho - 72, 5, "0.80 0.86 0.95", "padelfederacion.es");

        return Documento(Latin1.GetBytes(c.ToString()), foto, d);
    }

    private static void Campo(StringBuilder c, double x, ref double y, string etiqueta, string valor, bool grande = false)
    {
        Texto(c, "F1", 5.2, x, y, "0.40 0.45 0.55", etiqueta);
        y -= grande ? 10 : 8.2;
        Texto(c, "F2", grande ? 9.5 : 7, x, y, "0.10 0.12 0.16", valor);
        y -= grande ? 10 : 9;
    }

    private static string Cortar(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    private static void Rect(StringBuilder c, double x, double y, double w, double h, string rgb) =>
        c.Append(Inv($"{rgb} rg {x:0.##} {y:0.##} {w:0.##} {h:0.##} re f\n"));

    private static void Texto(StringBuilder c, string fuente, double tam, double x, double y, string rgb, string texto) =>
        c.Append(Inv($"BT {rgb} rg /{fuente} {tam:0.##} Tf {x:0.##} {y:0.##} Td ({Escapar(texto)}) Tj ET\n"));

    /// <summary>Texto para una cadena PDF en WinAnsi: lo que no sea Latin-1 (salvo «…» y «·») pasa a «?».</summary>
    internal static string Escapar(string s)
    {
        var b = new StringBuilder(s.Length);
        foreach (var ch in s)
        {
            switch (ch)
            {
                case '(' or ')' or '\\':
                    b.Append('\\').Append(ch);
                    break;
                case '…':
                    b.Append("\\205");
                    break;
                case < ' ':
                    b.Append(' ');
                    break;
                case > 'ÿ':
                    b.Append('?');
                    break;
                default:
                    b.Append(ch);
                    break;
            }
        }
        return b.ToString();
    }

    private static string Inv(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static byte[] Documento(byte[] contenido, Jpeg? foto, CarnetDatos d)
    {
        using var salida = new MemoryStream();
        var offsets = new List<long>();
        void Escribir(string s) { var b = Latin1.GetBytes(s); salida.Write(b, 0, b.Length); }
        void Objeto(string cuerpo) { offsets.Add(salida.Position); Escribir($"{offsets.Count} 0 obj\n{cuerpo}\nendobj\n"); }
        void Flujo(string dic, byte[] datos)
        {
            offsets.Add(salida.Position);
            Escribir($"{offsets.Count} 0 obj\n<< {dic} /Length {datos.Length} >>\nstream\n");
            salida.Write(datos, 0, datos.Length);
            Escribir("\nendstream\nendobj\n");
        }

        Escribir("%PDF-1.4\n%âãÏÓ\n");
        var recursos = "/Font << /F1 5 0 R /F2 6 0 R >>" + (foto is null ? "" : " /XObject << /Im1 7 0 R >>");
        Objeto("<< /Type /Catalog /Pages 2 0 R >>");
        Objeto("<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
        Objeto(Inv($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {Ancho:0.##} {Alto:0.##}] /Resources << {recursos} >> /Contents 4 0 R >>"));
        Flujo("", contenido);
        Objeto("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        Objeto("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        if (foto is { } f)
        {
            var espacio = f.Componentes switch { 1 => "/DeviceGray", 4 => "/DeviceCMYK /Decode [1 0 1 0 1 0 1 0]", _ => "/DeviceRGB" };
            Flujo($"/Type /XObject /Subtype /Image /Width {f.Ancho} /Height {f.Alto} /ColorSpace {espacio} /BitsPerComponent 8 /Filter /DCTDecode", f.Datos);
        }
        var titulo = Escapar($"Carné FEP {d.Licencia} {d.Temporada}");
        Objeto($"<< /Title ({titulo}) /Producer (FEP.Api) >>");

        var xref = salida.Position;
        var x = new StringBuilder();
        x.Append(CultureInfo.InvariantCulture, $"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets)
        {
            x.Append(o.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
        }
        x.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R /Info {offsets.Count} 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        Escribir(x.ToString());
        return salida.ToArray();
    }

    /// <summary>Tamaño y componentes de un JPEG (del marcador SOF), o <c>null</c> si no lo es.</summary>
    internal readonly record struct Jpeg(int Ancho, int Alto, int Componentes, byte[] Datos)
    {
        public static Jpeg? Leer(byte[] b)
        {
            if (b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8)
            {
                return null;
            }
            var i = 2;
            while (i + 9 < b.Length)
            {
                if (b[i] != 0xFF)
                {
                    return null;
                }
                var marca = b[i + 1];
                if (marca == 0xFF)
                {
                    i++;
                    continue;
                }
                var largo = (b[i + 2] << 8) | b[i + 3];
                // SOF0..SOF15 salvo DHT (C4), JPG (C8) y DAC (CC).
                if (marca is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
                {
                    var alto = (b[i + 5] << 8) | b[i + 6];
                    var ancho = (b[i + 7] << 8) | b[i + 8];
                    var comp = b[i + 9];
                    return ancho > 0 && alto > 0 && comp is 1 or 3 or 4 ? new Jpeg(ancho, alto, comp, b) : null;
                }
                if (largo < 2)
                {
                    return null;
                }
                i += 2 + largo;
            }
            return null;
        }
    }
}
