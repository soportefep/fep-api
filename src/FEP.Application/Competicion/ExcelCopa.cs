using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>La Copa y las preinscripciones de sus federaciones; <c>null</c> si el torneo no existe o está borrado.</summary>
/// <param name="Copa">Si es de la Copa: por su número (las tres de siempre) o por el circuito COPA o COPA1.</param>
public sealed record ExcelCopaTorneoFila(string? Torneo, string? Visible, DateTime? FinInscripcion, bool Copa, IReadOnlyList<ExcelCopaAccesoFila> Accesos);

/// <summary>Preinscripción de una federación en la Copa (<c>SFEP_TorneosEquipos_Acesso</c>) con su clave y su email.</summary>
public sealed record ExcelCopaAccesoFila(int IdAcceso, int IdFederacion, string? Federacion, string? Clave, string? Email);

/// <summary>Lo que hace falta para mandar el Excel de posibles clasificados de la Copa.</summary>
public interface IExcelCopaRepository
{
    /// <summary>El torneo y las preinscripciones (no borradas) de sus federaciones.</summary>
    Task<ExcelCopaTorneoFila?> TorneoAsync(int idTorneo, CancellationToken ct);
}

/// <summary>Resultado de mandar el Excel (<c>Hecha</c>: enviado a competición).</summary>
public sealed record RespuestaExcelCopa(EstadoPreinscripcion Estado, ExcelCopaEnviadoDto? Valor = null, string? Mensaje = null, string? Motivo = null);

/// <summary>
/// Excel con los posibles clasificados de la Copa (antes Camp_Equipos_Copa_Excell.asp y Camp_Equipos_Copa_Mandar.asp, con
/// Camp_Equipos_Copa_EnvioOK.asp y _EnvioKO.asp): antes de tener a los clasificados, la federación manda con su clave un
/// Excel que recibe competición. A diferencia del ASP: la clave sola dice de qué federación es (no se elige en una lista);
/// si no vale se dice, también cuando la federación no tiene acceso en el torneo (el ASP se paraba); hay límite de claves
/// equivocadas; solo se admiten .xls y .xlsx de verdad y de 5 MB como mucho; el Excel no se guarda en una carpeta
/// pública ni pisa el justificante de la preinscripción (<c>Resguardo1</c>); y va a competición con copia a la federación,
/// sin copias ocultas a cuentas personales.
/// </summary>
public sealed class ExcelCopa(
    IExcelCopaRepository repositorio, IntentosClaveClub intentos, IEnvioCorreo correo, OpcionesPreinscripcion opciones, IReloj reloj)
{
    /// <summary>Tamaño máximo del Excel.</summary>
    public const int MaximoExcel = PreinscripcionClub.MaximoPdf;

    /// <summary>La Copa para el formulario; <c>null</c> si no existe, no es visible o no es de la Copa.</summary>
    public async Task<ExcelCopaDto?> FormularioAsync(int idTorneo, CancellationToken ct)
    {
        var t = idTorneo > 0 ? await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) : null;
        return t is null || !Visible(t) || !t.Copa ? null : new ExcelCopaDto(idTorneo, Nombre(t), t.FinInscripcion, Abierta(t));
    }

    /// <summary>Comprueba la clave de la federación y manda el Excel a competición.</summary>
    /// <param name="nombreArchivo">Nombre del archivo en el equipo de quien lo manda (solo para saber si es .xls o .xlsx).</param>
    public async Task<RespuestaExcelCopa> MandarAsync(int idTorneo, string? clave, string? nombreArchivo, byte[]? excel, CancellationToken ct)
    {
        var t = idTorneo > 0 ? await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) : null;
        if (t is null || !Visible(t) || !t.Copa)
        {
            return new(EstadoPreinscripcion.NoExiste, Mensaje: "No hay ninguna Copa con ese número.");
        }

        if (!Abierta(t))
        {
            return new(EstadoPreinscripcion.Cerrada, Mensaje: "El plazo de inscripción de la Copa ya está cerrado: no se puede mandar el Excel.",
                Motivo: "inscripcion-cerrada");
        }

        var escrita = clave?.Trim();
        if (string.IsNullOrEmpty(escrita) || escrita.Length > AccesoClub.MaximoClave)
        {
            return Mal("Escribe la clave de tu federación para la Copa.");
        }

        if (intentos.Intentos.Bloqueada(idTorneo))
        {
            return Mal($"Demasiados intentos con una clave equivocada. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos.");
        }

        // Se comparan todas (en tiempo constante cada una) para no dar pistas por el tiempo de respuesta.
        ExcelCopaAccesoFila? acceso = null;
        foreach (var a in t.Accesos)
        {
            if (Igual(escrita, a.Clave) && acceso is null)
            {
                acceso = a;
            }
        }

        if (acceso is null)
        {
            intentos.Intentos.Fallo(idTorneo);
            return new(EstadoPreinscripcion.DatosIncorrectos, Motivo: "clave",
                Mensaje: "La clave no es la de ninguna federación preinscrita en esta Copa. Revisa la que te mandó la FEP.");
        }

        var tipo = TipoExcel(nombreArchivo, excel);
        if (excel is not { Length: > 0 })
        {
            return Mal("Adjunta el Excel con los posibles clasificados.");
        }

        if (excel.Length > MaximoExcel)
        {
            return Mal($"El Excel no puede pasar de {MaximoExcel / 1024 / 1024} MB.");
        }

        if (tipo is null)
        {
            return Mal("El archivo tiene que ser un Excel (.xlsx o .xls).");
        }

        var competicion = Texto.Limpio(opciones.EmailCompeticion);
        if (competicion is null || !correo.Configurado)
        {
            return new(EstadoPreinscripcion.Fallo, Mensaje: "Ahora mismo no se puede mandar el Excel. Inténtalo más tarde o mándalo por email a la FEP.");
        }

        var federacion = Texto.Limpio(acceso.Federacion) ?? $"Federación {acceso.IdFederacion.ToString(CultureInfo.InvariantCulture)}";
        var torneo = Nombre(t);
        var ahora = reloj.AhoraMadrid.DateTime;
        var archivo = $"{idTorneo.ToString(CultureInfo.InvariantCulture)}-fed{acceso.IdFederacion.ToString(CultureInfo.InvariantCulture)}-posibles-clasificados.{tipo}";
        var email = Texto.Limpio(acceso.Email);
        var copia = email is not null && System.Net.Mail.MailAddress.TryCreate(email, out var m) && m.Address == email
            && !string.Equals(email, competicion, StringComparison.OrdinalIgnoreCase) ? email : null;
        var enviado = await correo.EnviarAsync(new CorreoSaliente(
            competicion, copia, $"Excel de posibles clasificados: {torneo} · {federacion}", Cuerpo(torneo, federacion, ahora), copia,
            new AdjuntoCorreo(archivo, excel, tipo == "xlsx"
                ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "application/vnd.ms-excel")), CancellationToken.None).ConfigureAwait(false);
        return enviado
            ? new(EstadoPreinscripcion.Hecha, new ExcelCopaEnviadoDto(idTorneo, torneo, federacion, ahora, copia is not null))
            : new(EstadoPreinscripcion.Fallo, Mensaje: "No se ha podido mandar el Excel. Inténtalo otra vez dentro de un rato o mándalo por email a la FEP.");
    }

    /// <summary><c>xlsx</c> o <c>xls</c> si el archivo lo es de verdad (por su extensión y su contenido); si no, <c>null</c>.</summary>
    internal static string? TipoExcel(string? nombre, byte[]? contenido)
    {
        var extension = Path.GetExtension(nombre ?? string.Empty).TrimStart('.').ToLowerInvariant();
        if (contenido is not { Length: >= 8 })
        {
            return null;
        }

        // .xlsx: un ZIP (PK\x03\x04). .xls: un documento compuesto de Office (D0 CF 11 E0 A1 B1 1A E1).
        ReadOnlySpan<byte> zip = [0x50, 0x4B, 0x03, 0x04];
        ReadOnlySpan<byte> ole = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
        return extension switch
        {
            "xlsx" when contenido.AsSpan(0, 4).SequenceEqual(zip) => "xlsx",
            "xls" when contenido.AsSpan(0, 8).SequenceEqual(ole) => "xls",
            _ => null,
        };
    }

    private static string Cuerpo(string torneo, string federacion, DateTime ahora)
    {
        var inv = CultureInfo.InvariantCulture;
        return new StringBuilder()
            .AppendLine("Excel con los posibles equipos clasificados para la Copa")
            .AppendLine(inv, $"Torneo: {torneo}")
            .AppendLine(inv, $"Federación: {federacion}")
            .AppendLine(inv, $"Enviado el {ahora.ToString("dd/MM/yyyy 'a las' HH:mm", inv)}.")
            .AppendLine()
            .AppendLine("El Excel va adjunto.")
            .AppendLine()
            .AppendLine("Federación Española de Pádel")
            .ToString();
    }

    private bool Abierta(ExcelCopaTorneoFila t) => t.FinInscripcion is { } fin && reloj.AhoraMadrid.DateTime < fin;

    private static bool Visible(ExcelCopaTorneoFila t) => Texto.Limpio(t.Visible)?.ToUpperInvariant() == "S";

    private static string Nombre(ExcelCopaTorneoFila t) => Texto.Limpio(t.Torneo) ?? "Copa";

    private static RespuestaExcelCopa Mal(string mensaje) => new(EstadoPreinscripcion.DatosIncorrectos, Mensaje: mensaje);

    /// <summary>Misma clave, sin distinguir mayúsculas ni espacios a los lados, en tiempo constante.</summary>
    private static bool Igual(string escrita, string? guardada) =>
        !string.IsNullOrWhiteSpace(guardada) && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(escrita.ToUpperInvariant()), Encoding.UTF8.GetBytes(guardada.Trim().ToUpperInvariant()));
}
