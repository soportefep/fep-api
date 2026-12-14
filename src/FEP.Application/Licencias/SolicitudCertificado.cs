using System.Globalization;
using System.Net.Mail;
using System.Text;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using FEP.Contracts.Licencias;

namespace FEP.Application.Licencias;

/// <summary>Persona o club que pide el certificado, como está en la BD.</summary>
/// <param name="Nombre">Nombre completo de la persona o nombre del club.</param>
/// <param name="FechaNacimiento">Solo personas: para saber si es menor.</param>
/// <param name="Federado">Licencia tramitada (o club renovado) del año en curso.</param>
public sealed record SolicitanteCertificadoFila(string Nombre, DateTime? FechaNacimiento, bool Federado);

/// <summary>Solicitud que se guarda en SFEP_Certificados, pendiente de pago.</summary>
public sealed record NuevoCertificado(
    DateTime Ahora, string TipoCertificado, string Anios, string FechaRanking, string Detalles, string TipoSolicitante, int Licencia,
    string Solicitante, string Dni, string Tutor, string Movil, string Email, decimal Importe, string IdClub, string Club);

/// <summary>Solicitud guardada: su id y el número de pedido de la pasarela.</summary>
public sealed record CertificadoGuardado(int Id, int Pedido);

/// <summary>Solicitud de un pedido de la pasarela, para confirmar su pago.</summary>
public sealed record CertificadoPagoFila(
    int Id, string? TipoCertificado, string? Anios, string? FechaRanking, string? Detalles, string? TipoSolicitante, int? Licencia,
    string? Solicitante, string? Club, string? Movil, string? Email, decimal? Importe, bool Pagado);

/// <summary>Datos de las solicitudes de certificados (SFEP_Certificados, SFEP_Fichas, SFEP_Licencia y clubes).</summary>
public interface ICertificadosLicenciaRepository
{
    /// <summary>La persona con esa licencia (<c>J</c> jugador/a, <c>S</c> silla, <c>T</c> técnico/a) y si está federada este año.</summary>
    Task<SolicitanteCertificadoFila?> PersonaAsync(string tipoLicencia, int licencia, int anio, CancellationToken ct);

    /// <summary>El club y si ha renovado este año.</summary>
    Task<SolicitanteCertificadoFila?> ClubAsync(string idClub, int anio, CancellationToken ct);

    /// <summary>Guarda la solicitud con un número de pedido nuevo (contador de la pasarela de la FEP).</summary>
    Task<CertificadoGuardado> GuardarAsync(NuevoCertificado c, CancellationToken ct);

    Task<CertificadoPagoFila?> PorPedidoAsync(int pedido, CancellationToken ct);

    /// <summary>Anota el pago autorizado; <c>false</c> si ya constaba (para no repetir el aviso).</summary>
    Task<bool> MarcarPagadoAsync(int id, DateTime ahora, CancellationToken ct);

    /// <summary>Anota un pago no autorizado (o por otro importe), si aún no constaba uno bueno.</summary>
    Task AnotarRechazoAsync(int id, string respuesta, DateTime ahora, CancellationToken ct);
}

/// <summary>
/// Certificados: la parte propia de su pasarela (sección <c>PagoCertificados</c>). El comercio, la clave y la web son los
/// de las inscripciones (<see cref="OpcionesPagoInscripcion"/>), como en la web antigua.
/// </summary>
public sealed class OpcionesPagoCertificados
{
    public const string Seccion = "PagoCertificados";

    /// <summary>URL pública de la API a la que Redsys manda la notificación del pago de un certificado.</summary>
    public string UrlNotificacion { get; set; } = "https://api.padelfederacion.es/api/v1/licencias/certificados/pago/notificacion";

    /// <summary>Quién recibe el aviso de cada certificado pagado (como Certificado_OK.asp).</summary>
    public string EmailAviso { get; set; } = "info@padelfederacion.es";

    public decimal ImporteFederado { get; set; } = 5;

    public decimal ImporteNoFederado { get; set; } = 15;
}

/// <summary>Qué ha pasado al pedir el certificado.</summary>
public enum EstadoSolicitudCertificado
{
    /// <summary>Guardada, pendiente de pago (201).</summary>
    Creada,

    /// <summary>Faltan datos o no son válidos (400).</summary>
    DatosIncorrectos,

    /// <summary>Sin pasarela configurada (409).</summary>
    NoDisponible,
}

public sealed record RespuestaSolicitudCertificado(EstadoSolicitudCertificado Estado, CertificadoSolicitadoDto? Valor = null, string? Mensaje = null);

public sealed record RespuestaPagoCertificado(EstadoPagoInscripcion Estado, PagoCertificadoDto? Valor = null);

/// <summary>
/// Solicitud de certificados con pago por Redsys: sustituye a Certificados.asp (formulario), Certificado_Intro.asp (alta),
/// Certificado_TPV.asp (pago), Certificado_Pago.asp (notificación) y Certificado_OK.asp (vuelta y aviso por email).
/// Diferencias con el ASP: todo con parámetros; la solicitud solo cuenta como pagada con una respuesta de Redsys firmada por
/// el comercio y por su importe (Certificado_OK.asp la daba por pagada con solo visitar la dirección); el nombre de la
/// persona no se da a quien teclea un número de licencia (los <c>dato*.asp</c> lo devolvían a cualquiera), solo se enseña
/// tras pedir el certificado; y se piden email y móvil también a los clubes.
/// </summary>
public sealed class SolicitudCertificado(
    ICertificadosLicenciaRepository repositorio, IEnvioCorreo correo, OpcionesPagoInscripcion pago, OpcionesPagoCertificados opciones, IReloj reloj)
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    /// <summary>Años sueltos que se pueden marcar (el ASP: el actual y los cuatro anteriores).</summary>
    public const int AniosAtras = 4;

    internal static readonly IReadOnlyList<OpcionCertificadoDto> Tipos =
    [
        new("Licencia", "Estar en posesión de licencia federativa en vigor"),
        new("Resultados", "Participación (resultados) en competiciones deportivas"),
        new("Ranking", "Posición actual (o en una fecha) en el ranking"),
        new("Sancion", "No estar cumpliendo sanción por infracción grave o muy grave"),
        new("Otros", "Otros"),
    ];

    internal static readonly IReadOnlyList<OpcionCertificadoDto> Solicitantes =
    [
        new("Federado", "Jugador/a"),
        new("Silla", "Jugador/a de pádel en silla de ruedas"),
        new("Tecnico", "Técnico/a"),
        new("Club", "Club"),
    ];

    public FormularioCertificadosDto Formulario()
    {
        var anio = reloj.AhoraMadrid.Year;
        return new(Tipos, Solicitantes, [.. Enumerable.Range(0, AniosAtras + 1).Select(i => anio - i)],
            opciones.ImporteFederado, opciones.ImporteNoFederado, Disponible);
    }

    private bool Disponible => pago.Configurado && Uri.TryCreate(opciones.UrlNotificacion, UriKind.Absolute, out _);

    /// <summary>Comprueba la solicitud, calcula el precio y la guarda pendiente de pago, con lo que hay que mandar a Redsys.</summary>
    public async Task<RespuestaSolicitudCertificado> SolicitarAsync(SolicitarCertificadoDto? s, CancellationToken ct)
    {
        if (!Disponible)
        {
            return new(EstadoSolicitudCertificado.NoDisponible, Mensaje: "Ahora mismo no se pueden pedir certificados aquí.");
        }

        if (s is null || Tipos.FirstOrDefault(t => string.Equals(t.Clave, Texto.Limpio(s.TipoCertificado), StringComparison.OrdinalIgnoreCase)) is not { } tipo)
        {
            return Mal("Elige el tipo de certificado.");
        }

        if (Solicitantes.FirstOrDefault(t => string.Equals(t.Clave, Texto.Limpio(s.TipoSolicitante), StringComparison.OrdinalIgnoreCase)) is not { } quien)
        {
            return Mal("Elige quién pide el certificado.");
        }

        var ahora = reloj.AhoraMadrid.DateTime;
        var anio = ahora.Year;

        // Años y fecha del ranking, como Certificado_Intro.asp: «2026, 2025» o «Historial completo».
        var anios = "";
        if (tipo.Clave == "Resultados")
        {
            var validos = (s.Anios ?? []).Where(a => a <= anio && a >= anio - AniosAtras).Distinct().OrderDescending().ToList();
            if (!s.HistorialCompleto && validos.Count == 0)
            {
                return Mal("Marca de qué años quieres el certificado de resultados, o todo el historial.");
            }

            anios = s.HistorialCompleto ? "Historial completo" : string.Join(", ", validos.Select(a => a.ToString(CultureInfo.InvariantCulture)));
        }

        var fechaRanking = "";
        if (tipo.Clave == "Ranking")
        {
            var f = s.FechaRanking ?? DateOnly.FromDateTime(ahora);
            if (f > DateOnly.FromDateTime(ahora))
            {
                return Mal("La fecha del ranking no puede ser posterior a hoy.");
            }

            fechaRanking = f.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        }

        var detalles = Campo(s.Detalles, 1000) ?? "";
        if (tipo.Clave == "Otros" && detalles.Length == 0)
        {
            return Mal("Describe qué certificado necesitas.");
        }

        var email = Campo(s.Email, 150);
        if (email is null || !EmailValido(email))
        {
            return Mal("Escribe un email válido: allí te llegará el justificante.");
        }

        var movil = Campo(s.Movil, 30);
        if (movil is null || movil.Count(char.IsDigit) < 9)
        {
            return Mal("Escribe un móvil de contacto.");
        }

        // Quién lo pide: la persona por su licencia o el club por su código.
        SolicitanteCertificadoFila? solicitante;
        var licencia = 0;
        string idClub = "", club = "", dni = "", tutor = "";
        if (quien.Clave == "Club")
        {
            idClub = Campo(s.IdClub, 20) ?? "";
            solicitante = idClub.Length == 0 ? null : await repositorio.ClubAsync(idClub, anio, ct).ConfigureAwait(false);
            if (solicitante is null)
            {
                return Mal("Elige el club.");
            }

            club = solicitante.Nombre;
        }
        else
        {
            if (s.Licencia is not { } lic || lic is <= 0 or >= 100_000_000)
            {
                return Mal("Escribe el número de licencia.");
            }

            licencia = lic;
            var tipoLicencia = quien.Clave switch { "Silla" => "S", "Tecnico" => "T", _ => "J" };
            solicitante = await repositorio.PersonaAsync(tipoLicencia, lic, anio, ct).ConfigureAwait(false);
            if (solicitante is null)
            {
                return Mal(quien.Clave switch
                {
                    "Tecnico" => "No hay ningún técnico/a con ese número de licencia.",
                    "Silla" => "No hay ningún jugador/a de pádel en silla con ese número de licencia.",
                    _ => "No hay ningún jugador/a con ese número de licencia.",
                });
            }

            if (EsMenor(solicitante.FechaNacimiento, ahora))
            {
                dni = Dni(s.DniTutor) ?? "";
                tutor = Campo(s.Tutor, 150) ?? "";
                if (dni.Length < 8 || tutor.Length < 3)
                {
                    return Mal("La licencia es de un menor de edad: escribe el nombre y el DNI de su padre, madre o tutor/a.");
                }
            }
        }

        var importe = solicitante.Federado ? opciones.ImporteFederado : opciones.ImporteNoFederado;
        var nombre = quien.Clave == "Club" ? "" : solicitante.Nombre;
        var g = await repositorio.GuardarAsync(new NuevoCertificado(
            ahora, tipo.Clave, anios, fechaRanking, detalles, quien.Clave, licencia, nombre, dni, tutor, movil, email, importe, idClub, club), ct).ConfigureAwait(false);

        return new(EstadoSolicitudCertificado.Creada, new CertificadoSolicitadoDto(
            g.Id, solicitante.Nombre, importe, solicitante.Federado,
            Pago(g, importe, string.Create(CultureInfo.InvariantCulture, $"Certificado {g.Id}"))));
    }

    /// <summary>
    /// Respuesta de Redsys (la notificación o la vuelta a la web): si la firma es la del comercio y el pago está autorizado
    /// por su importe, la solicitud queda pagada y, la primera vez, se avisa por email a la FEP y a quien lo pide.
    /// </summary>
    public async Task<RespuestaPagoCertificado> ConfirmarPagoAsync(ConfirmarPagoInscripcionDto? r, CancellationToken ct)
    {
        if (!pago.Configurado || r is null
            || FirmaRedsys.Verificar(pago.Clave, r.VersionFirma, r.Parametros, r.Firma) is not { } valores
            || !string.Equals(FirmaRedsys.Valor(valores, "Ds_MerchantCode")?.TrimStart('0'), pago.CodigoComercio!.Trim().TrimStart('0'), StringComparison.Ordinal))
        {
            return new(EstadoPagoInscripcion.FirmaIncorrecta);
        }

        if (!int.TryParse(FirmaRedsys.Valor(valores, "Ds_Order"), NumberStyles.None, CultureInfo.InvariantCulture, out var pedido)
            || await repositorio.PorPedidoAsync(pedido, ct).ConfigureAwait(false) is not { } c)
        {
            return new(EstadoPagoInscripcion.NoExiste);
        }

        var ahora = reloj.AhoraMadrid.DateTime;
        var pagado = c.Pagado;
        if (!pagado)
        {
            var respuesta = FirmaRedsys.Valor(valores, "Ds_Response") ?? "";
            var importeOk = c.Importe is > 0 and var imp
                && long.TryParse(FirmaRedsys.Valor(valores, "Ds_Amount"), NumberStyles.None, CultureInfo.InvariantCulture, out var cent)
                && cent == Centimos(imp);
            if (FirmaRedsys.Autorizado(respuesta) && importeOk)
            {
                if (await repositorio.MarcarPagadoAsync(c.Id, ahora, ct).ConfigureAwait(false))
                {
                    await AvisarAsync(c, ct).ConfigureAwait(false);
                }

                pagado = true;
            }
            else
            {
                var anotar = FirmaRedsys.Autorizado(respuesta) ? "IMPORTE" : respuesta.Length is > 0 and <= 10 ? respuesta : "KO";
                await repositorio.AnotarRechazoAsync(c.Id, anotar, ahora, ct).ConfigureAwait(false);
            }
        }

        return new(EstadoPagoInscripcion.Valida, new PagoCertificadoDto(
            c.Id, pagado, TextoTipo(c.TipoCertificado), NombreSolicitante(c), c.Importe ?? 0));
    }

    private static string TextoTipo(string? clave) =>
        Tipos.FirstOrDefault(t => string.Equals(t.Clave, Texto.Limpio(clave), StringComparison.OrdinalIgnoreCase))?.Texto ?? Texto.Limpio(clave) ?? "Certificado";

    private static string NombreSolicitante(CertificadoPagoFila c) =>
        string.Equals(Texto.Limpio(c.TipoSolicitante), "Club", StringComparison.OrdinalIgnoreCase)
            ? Texto.Limpio(c.Club) ?? "Club"
            : Texto.Limpio(c.Solicitante) ?? "";

    /// <summary>Aviso del certificado pagado (como Certificado_OK.asp): a quien lo pide, con copia a la FEP.</summary>
    private async Task AvisarAsync(CertificadoPagoFila c, CancellationToken ct)
    {
        if (!correo.Configurado)
        {
            return;
        }

        var inv = CultureInfo.InvariantCulture;
        var t = new StringBuilder()
            .AppendLine("Solicitud de certificado de la Federación Española de Pádel")
            .AppendLine()
            .AppendLine(inv, $"Número de solicitud: {c.Id.ToString(inv)}")
            .AppendLine(inv, $"Certificado: {TextoTipo(c.TipoCertificado)}");
        if (Texto.Limpio(c.Anios) is { } anios)
        {
            t.AppendLine(inv, $"Años: {anios}");
        }

        if (Texto.Limpio(c.FechaRanking) is { } fr)
        {
            t.AppendLine(inv, $"Fecha del ranking: {fr}");
        }

        if (Texto.Limpio(c.Detalles) is { } det)
        {
            t.AppendLine(inv, $"Detalles: {det}");
        }

        var quien = Solicitantes.FirstOrDefault(x => string.Equals(x.Clave, Texto.Limpio(c.TipoSolicitante), StringComparison.OrdinalIgnoreCase))?.Texto;
        t.AppendLine(inv, $"Solicitante: {NombreSolicitante(c)}{(quien is null ? "" : $" ({quien})")}");
        if (c.Licencia is > 0 and var lic)
        {
            t.AppendLine(inv, $"Licencia: {lic.ToString(inv)}");
        }

        t.AppendLine(inv, $"Móvil: {Texto.Limpio(c.Movil)}")
            .AppendLine(inv, $"Email: {Texto.Limpio(c.Email)}")
            .AppendLine(inv, $"Importe pagado: {(c.Importe ?? 0).ToString("0.00", Es)} €")
            .AppendLine()
            .AppendLine("La federación preparará el certificado y lo enviará por email.");

        var email = Texto.Limpio(c.Email) is { } e && EmailValido(e) ? e : null;
        var aviso = Texto.Limpio(opciones.EmailAviso) is { } a && EmailValido(a) ? a : null;
        if ((email ?? aviso) is not { } para)
        {
            return;
        }

        await correo.EnviarAsync(new CorreoSaliente(para, email is null ? null : aviso, $"Solicitud de certificado FEP n.º {c.Id.ToString(inv)}",
            t.ToString(), email is null ? null : aviso), ct).ConfigureAwait(false);
    }

    /// <summary>Formulario de Redsys del pedido, como Certificado_TPV.asp (tarjeta, euros, vuelta a la web nueva).</summary>
    private PagoRedsysDto Pago(CertificadoGuardado g, decimal importe, string concepto)
    {
        var pedido = g.Pedido.ToString("D4", CultureInfo.InvariantCulture);
        var web = pago.UrlWeb!.EndsWith('/') ? pago.UrlWeb : pago.UrlWeb + "/";
        var vuelta = web + "certificado-pago";
        var parametros = FirmaRedsys.Parametros(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["DS_MERCHANT_AMOUNT"] = Centimos(importe).ToString(CultureInfo.InvariantCulture),
            ["DS_MERCHANT_ORDER"] = pedido,
            ["DS_MERCHANT_MERCHANTCODE"] = pago.CodigoComercio!.Trim(),
            ["DS_MERCHANT_CURRENCY"] = "978",
            ["DS_MERCHANT_TRANSACTIONTYPE"] = "0",
            ["DS_MERCHANT_TERMINAL"] = pago.Terminal.Trim(),
            ["DS_MERCHANT_MERCHANTURL"] = opciones.UrlNotificacion,
            ["DS_MERCHANT_URLOK"] = vuelta,
            ["DS_MERCHANT_URLKO"] = vuelta,
            ["DS_MERCHANT_PRODUCTDESCRIPTION"] = concepto,
            ["DS_MERCHANT_PAYMETHODS"] = "C",
        });
        return new(pago.UrlRedsys, FirmaRedsys.Version, parametros, FirmaRedsys.Firmar(pago.Clave!, pedido, parametros));
    }

    internal static bool EsMenor(DateTime? nacimiento, DateTime ahora) =>
        nacimiento is { } n && n.Date.AddYears(18) > ahora.Date;

    private static long Centimos(decimal euros) => (long)Math.Round(euros * 100, MidpointRounding.AwayFromZero);

    private static RespuestaSolicitudCertificado Mal(string mensaje) => new(EstadoSolicitudCertificado.DatosIncorrectos, Mensaje: mensaje);

    private static string? Dni(string? valor) =>
        Texto.Limpio(valor) is { } v ? new string([.. v.Where(char.IsLetterOrDigit)]).ToUpperInvariant() is { Length: > 0 and <= 20 } d ? d : null : null;

    private static string? Campo(string? valor, int maximo) =>
        Texto.Limpio(valor) is { } v ? (v.Length > maximo ? v[..maximo] : v).Replace('\r', ' ').Replace('\n', ' ') : null;

    private static bool EmailValido(string email) =>
        email.Length <= 150 && MailAddress.TryCreate(email, out var m) && m.Address == email && email.Contains('.', StringComparison.Ordinal);
}
