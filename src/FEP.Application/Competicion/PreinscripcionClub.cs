using System.Globalization;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Torneo para preinscribirse: fechas, clase de equipos y quién puede preinscribirse.</summary>
/// <param name="Participantes">
/// <c>Equipo</c> de <c>SFEP_Torneos_Equipos_Participantes</c>: «1111111» = cualquier club, «1111110» = clubes con la
/// licencia de club renovada; si no, la lista de clubes que pueden participar.
/// </param>
/// <param name="ConClubesConcretos">
/// Si algún <c>Equipo</c> de los participantes es un <c>IdClub</c> de <c>SFEP_Clubes</c>: torneo cerrado (solo esos clubes,
/// «Alta Club AC»). Si ninguno lo es («TODOS LOS EQUIPOS» en la gestión), el torneo es abierto («Alta Club AA»).
/// </param>
/// <param name="FinInscripcion">
/// Cierre de la inscripción (<c>FechaInscripcion</c>): es el plazo de los torneos sin preinscripción aparte
/// (<c>Preinscripcion</c> distinto de «S»), en los que el club paga sus equipos y recibe la clave igual que en los demás.
/// </param>
/// <param name="Empresas">«S» si es de empresas: se inscriben en su propia página, no como clubes.</param>
public sealed record TorneoPreinscripcionFila(
    int IdTorneo, string? Torneo, string? Visible, string? Preinscripcion, string? ClaseEquipos, DateTime? FinPreinscripcion,
    IReadOnlyList<string> Participantes, bool ConClubesConcretos = false, DateTime? FinInscripcion = null, string? Empresas = null);

/// <summary>Fila del desglose del torneo en la que se inscriben equipos.</summary>
public sealed record CategoriaPreinscripcionFila(string? Genero, string? Tipo, decimal? Cuota, int? NumEquiposMax);

/// <summary>Club de la lista (<c>SFEP_Clubes</c>).</summary>
public sealed record ClubFila(string IdClub, string? Club);

/// <summary>Lo que se guarda en <c>SFEP_TorneosEquipos_Acesso</c>, como Camp_Equipos_AltaSubir2.asp.</summary>
public sealed record NuevaPreinscripcion(
    int IdTorneo, string IdClub, string NombreClub, string Dni, string Responsable, string Email, string Telefono, string Codigo,
    int EquiposMasc, int EquiposFem, int EquiposMix, decimal Precio, DateTime Ahora);

/// <summary>Preinscripciones de clubes en torneos por equipos.</summary>
public interface IPreinscripcionesRepository
{
    /// <summary>El torneo no borrado; <c>null</c> si no existe.</summary>
    Task<TorneoPreinscripcionFila?> TorneoAsync(int idTorneo, CancellationToken ct);

    /// <summary>Filas del desglose no borradas y visibles del torneo.</summary>
    Task<IReadOnlyList<CategoriaPreinscripcionFila>> CategoriasAsync(int idTorneo, CancellationToken ct);

    /// <summary>
    /// Clubes que se pueden preinscribir: todos los activos (no independientes ni de baja), solo los de licencia de club
    /// renovada este año, o los de la lista del torneo.
    /// </summary>
    Task<IReadOnlyList<ClubFila>> ClubesAsync(int idTorneo, bool todos, bool soloRenovados, int anio, CancellationToken ct);

    /// <summary>Si ese club ya tiene una preinscripción (no borrada) en el torneo.</summary>
    Task<bool> YaPreinscritoAsync(int idTorneo, string idClub, CancellationToken ct);

    /// <summary>Si ese código de acceso ya existe en el torneo.</summary>
    Task<bool> CodigoUsadoAsync(int idTorneo, string codigo, CancellationToken ct);

    /// <summary>
    /// Guarda la preinscripción con su número de pedido de la pasarela (el contador de la FEP, sin carreras) y, dentro de la
    /// misma transacción, el PDF con <paramref name="guardarAutorizacion"/> (recibe el <c>IdAcceso</c> y devuelve el nombre
    /// del fichero). Si el PDF no se puede guardar, no queda nada. Devuelve el <c>IdAcceso</c>, o <c>null</c> (sin guardar
    /// nada) si el club ya está preinscrito: se vuelve a mirar dentro de la transacción, por si llegan dos envíos a la vez.
    /// </summary>
    Task<int?> GuardarAsync(NuevaPreinscripcion p, Func<int, Task<string>> guardarAutorizacion, CancellationToken ct);
}

/// <summary>Dónde se guardan los documentos de las preinscripciones (antes la carpeta Gestion\Torneos de la web).</summary>
public interface IDocumentosPreinscripcion
{
    /// <summary>Guarda el PDF con ese nombre (sustituye si ya hay uno).</summary>
    Task GuardarAsync(string nombre, byte[] contenido, CancellationToken ct);
}

/// <summary>Configuración de las preinscripciones (sección <c>Preinscripciones</c>).</summary>
public sealed class OpcionesPreinscripcion
{
    public const string Seccion = "Preinscripciones";

    /// <summary>Carpeta de los PDF (relativa a la API o absoluta). Antes, Gestion\Torneos de la web antigua.</summary>
    public string CarpetaDocumentos { get; set; } = "Documentos/Torneos";

    /// <summary>Buzón de competición de la FEP, que recibe en copia cada preinscripción. Vacío: no se manda copia.</summary>
    public string? EmailCompeticion { get; set; }

    /// <summary>
    /// Dirección del pago con el <c>IdAcceso</c> al final. Vacía: la página <c>pago-equipos</c> de la web nueva si la pasarela
    /// está configurada (<c>PagoInscripciones:UrlWeb</c>) y, si no, la de la web antigua (Camp_Equipos_TPV.asp).
    /// </summary>
    public string? UrlPago { get; set; }
}

/// <summary>Qué ha pasado al preinscribirse.</summary>
public enum EstadoPreinscripcion
{
    /// <summary>Hecha (201).</summary>
    Hecha,

    /// <summary>No existe el torneo o no es visible (404).</summary>
    NoExiste,

    /// <summary>Plazo cerrado o torneo sin preinscripción (409).</summary>
    Cerrada,

    /// <summary>Faltan datos o no valen (400).</summary>
    DatosIncorrectos,

    /// <summary>El club ya está preinscrito (409, <c>motivo</c> <c>ya-preinscrito</c>).</summary>
    YaPreinscrito,
}

/// <summary>Resultado de preinscribirse.</summary>
public sealed record RespuestaPreinscripcion(
    EstadoPreinscripcion Estado, PreinscripcionHechaDto? Valor = null, string? Mensaje = null, string? Motivo = null);

/// <summary>
/// Preinscripción de un club en un torneo por equipos: sustituye a Camp_Equipos_InscPrevia.asp, Camp_Equipos_AltaClubAA.asp,
/// Camp_Equipos_AltaClubAC.asp y Camp_Equipos_AltaSubir2.asp. Guarda la preinscripción, la autorización del club en PDF y
/// avisa por email al responsable (con copia a competición). El pago se hace con tarjeta en la página pago-equipos de la web nueva (o en la antigua si no hay pasarela) con el número
/// de pedido que se guarda aquí, y la FEP manda la clave del club a mano tras revisar la autorización y el pago, como
/// hasta ahora. A diferencia del ASP: se mira el plazo, que el club pueda participar, que no esté ya preinscrito, el máximo
/// de equipos por categoría, el tipo y tamaño del PDF, y el importe es la suma de la cuota de cada categoría. Como en el
/// ASP, la autorización va adjunta en el email, que es como la recibe competición para revisarla.
/// </summary>
public sealed class PreinscripcionClub(
    IPreinscripcionesRepository repositorio, IDocumentosPreinscripcion documentos, IEnvioCorreo correo,
    OpcionesPreinscripcion opciones, IReloj reloj, OpcionesPagoInscripcion? pago = null)
{
    /// <summary>Pago de la web antigua, si no hay pasarela en la nueva.</summary>
    public const string UrlPagoAntigua = "https://www.padelfederacion.es/Camp_Equipos_TPV.asp?Id=";

    /// <summary>Club que no está en la lista (el «NO LO ENCUENTRO» del ASP).</summary>
    public const string ClubNoEsta = "0099999";

    /// <summary>Tamaño máximo del PDF de la autorización.</summary>
    public const int MaximoPdf = 5 * 1024 * 1024;

    /// <summary>Torneo abierto y club que no está en la lista de la FEP.</summary>
    public const string ClubSinAlta =
        "Elige tu club de la lista. Si tu club no está dado de alta en la FEP, ponte en contacto con la federación autonómica correspondiente.";

    private const string CualquierClub = "1111111";
    private const string ClubesRenovados = "1111110";
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    /// <summary>Datos del formulario; <c>null</c> si el torneo no existe, no es visible o no es por clubes.</summary>
    public async Task<PreinscripcionTorneoDto?> FormularioAsync(int idTorneo, CancellationToken ct)
    {
        if (idTorneo < 1 || await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t || !Visible(t))
        {
            return null;
        }

        var motivo = Motivo(t);
        var (todos, renovados) = Acceso(t);
        var clubes = motivo is null ? await ClubesAsync(idTorneo, todos, renovados, ct).ConfigureAwait(false) : [];
        var categorias = await CategoriasAsync(idTorneo, ct).ConfigureAwait(false);
        return new(idTorneo, Texto.Limpio(t.Torneo) ?? "Torneo", Plazo(t.Preinscripcion, t.FinPreinscripcion, t.FinInscripcion),
            motivo is null, motivo, todos || renovados,
            [.. clubes.Select(c => new ClubPreinscribibleDto(c.IdClub.Trim(), Texto.Requerido(c.Club)))
                .OrderBy(c => c.Nombre, StringComparer.Create(Es, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace))],
            categorias);
    }

    /// <summary>Preinscribe el club con la autorización firmada en PDF.</summary>
    public async Task<RespuestaPreinscripcion> PreinscribirAsync(int idTorneo, PreinscribirClubDto? p, byte[]? autorizacion, CancellationToken ct)
    {
        if (idTorneo < 1 || await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t || !Visible(t))
        {
            return new(EstadoPreinscripcion.NoExiste, Mensaje: "No hay ningún torneo por equipos con ese número.");
        }

        if (Motivo(t) is { } motivo)
        {
            return new(EstadoPreinscripcion.Cerrada, Mensaje: motivo == "cerrada"
                ? "El plazo de preinscripción de este torneo ya ha terminado."
                : "Este torneo no tiene preinscripción de clubes.", Motivo: motivo);
        }

        if (p is null)
        {
            return Mal("Faltan los datos de la preinscripción.");
        }

        // Responsable.
        var nombre = Campo(p.Nombre, 100);
        var apellidos = Campo(p.Apellidos, 150);
        var dni = new string((p.Dni ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        var telefono = Campo(p.Telefono, 30);
        var email = Campo(p.Email, 150);
        if (nombre is null || apellidos is null)
        {
            return Mal("Escribe el nombre y los apellidos del responsable.");
        }

        if (dni.Length is < 6 or > 12)
        {
            return Mal("Escribe el DNI o NIE del responsable.");
        }

        if (telefono is null || telefono.Count(char.IsDigit) < 9)
        {
            return Mal("Escribe un teléfono de contacto del responsable.");
        }

        if (email is null || !EmailValido(email))
        {
            return Mal("Escribe un email válido del responsable: ahí te llegarán los avisos y la clave del club.");
        }

        if (!p.AceptaPrivacidad)
        {
            return Mal("Tienes que aceptar la política de privacidad.");
        }

        // Club.
        var (todos, renovados) = Acceso(t);
        var idClub = Texto.Limpio(p.IdClub);
        string nombreClub;
        // Solo clubes dados de alta en la FEP: uno que no está tiene que hablar antes con su federación autonómica.
        if (idClub is null || idClub == ClubNoEsta)
        {
            return Mal(todos || renovados ? ClubSinAlta : "Elige tu club de la lista.");
        }

        {
            var clubes = await ClubesAsync(idTorneo, todos, renovados, ct).ConfigureAwait(false);
            if (clubes.FirstOrDefault(c => c.IdClub.Trim() == idClub) is not { } club || Texto.Limpio(club.Club) is not { } n)
            {
                return Mal("Ese club no puede preinscribirse en este torneo.");
            }

            if (await repositorio.YaPreinscritoAsync(idTorneo, idClub, ct).ConfigureAwait(false))
            {
                return YaPreinscrito;
            }

            nombreClub = n;
        }

        // Equipos por categoría.
        var categorias = await CategoriasAsync(idTorneo, ct).ConfigureAwait(false);
        var pedidos = p.Equipos ?? new Dictionary<string, int>();
        if (pedidos.Keys.Any(k => categorias.All(c => !string.Equals(c.Clave, k, StringComparison.OrdinalIgnoreCase))))
        {
            return Mal("Alguna de las categorías no es de este torneo.");
        }

        var lineas = categorias
            .Select(c => (Categoria: c, N: pedidos.FirstOrDefault(kv => string.Equals(kv.Key, c.Clave, StringComparison.OrdinalIgnoreCase)).Value))
            .ToList();
        if (lineas.FirstOrDefault(l => l.N < 0 || l.N > l.Categoria.MaxEquipos) is { Categoria: { } fuera })
        {
            return Mal($"En {fuera.Nombre} se pueden preinscribir como mucho {fuera.MaxEquipos} equipos.");
        }

        var total = lineas.Sum(l => l.N);
        if (total == 0)
        {
            return Mal("Indica cuántos equipos preinscribe el club en alguna categoría.");
        }

        // La autorización del club firmada y sellada.
        if (autorizacion is null || autorizacion.Length == 0)
        {
            return Mal("Adjunta la autorización del club firmada y sellada, en PDF.");
        }

        if (autorizacion.Length > MaximoPdf)
        {
            return Mal($"La autorización no puede pasar de {MaximoPdf / 1024 / 1024} MB.");
        }

        if (!EsPdf(autorizacion))
        {
            return Mal("La autorización tiene que ser un PDF.");
        }

        // Euros enteros, que es como se guarda y se cobra (la gestión y la pasarela de la web actual trabajan así): lo que se
        // enseña y se manda por email es lo mismo que se paga.
        var precio = Math.Round(lineas.Sum(l => l.N * l.Categoria.Cuota), MidpointRounding.AwayFromZero);
        var codigo = await CodigoNuevoAsync(idTorneo, ct).ConfigureAwait(false);
        var ahora = reloj.AhoraMadrid.DateTime;
        int SumaDe(string g) => lineas.Where(l => l.Categoria.Genero == g).Sum(l => l.N);
        var nueva = new NuevaPreinscripcion(
            idTorneo, idClub, nombreClub, dni, $"{nombre} {apellidos}", email, telefono, codigo,
            SumaDe("M"), SumaDe("F"), SumaDe("X"), precio, ahora);
        var guardada = await repositorio.GuardarAsync(nueva, async idAcceso =>
        {
            var archivo = string.Create(CultureInfo.InvariantCulture, $"{idAcceso}-autorizacion.pdf");
            await documentos.GuardarAsync(archivo, autorizacion, ct).ConfigureAwait(false);
            return archivo;
        }, ct).ConfigureAwait(false);
        if (guardada is not { } id)
        {
            return YaPreinscrito;
        }

        // Ya está guardada: el email sale aunque el navegador haya cortado.
        var urlPago = BaseUrlPago() + id.ToString(CultureInfo.InvariantCulture);
        var enviado = correo.Configurado && await correo.EnviarAsync(
            Aviso(Texto.Limpio(t.Torneo) ?? "el torneo", nueva, lineas.Where(l => l.N > 0).Select(l => (l.Categoria, l.N)), urlPago,
                new AdjuntoCorreo(string.Create(CultureInfo.InvariantCulture, $"{id}-autorizacion.pdf"), autorizacion, "application/pdf")),
            CancellationToken.None).ConfigureAwait(false);
        return new(EstadoPreinscripcion.Hecha, new PreinscripcionHechaDto(id, nombreClub, total, precio, urlPago, enviado));
    }

    private string BaseUrlPago() =>
        !string.IsNullOrWhiteSpace(opciones.UrlPago) ? opciones.UrlPago
        : pago is { Configurado: true } p ? (p.UrlWeb!.EndsWith('/') ? p.UrlWeb : p.UrlWeb + "/") + "pago-equipos?preinscripcion="
        : UrlPagoAntigua;

    private static readonly RespuestaPreinscripcion YaPreinscrito = new(EstadoPreinscripcion.YaPreinscrito,
        Mensaje: "Tu club ya está preinscrito en este torneo. Si falta el pago, sigue con él desde la lista de clubes preinscritos o desde el email que mandamos al responsable. "
            + "Si quieres cambiar el número de equipos, ponte en contacto con la federación.",
        Motivo: "ya-preinscrito");

    private static RespuestaPreinscripcion Mal(string mensaje) => new(EstadoPreinscripcion.DatosIncorrectos, Mensaje: mensaje);

    private static bool Visible(TorneoPreinscripcionFila t) =>
        Texto.Limpio(t.Visible)?.ToUpperInvariant() == "S" && Texto.Limpio(t.ClaseEquipos)?.ToUpperInvariant() == "CLUBES";

    /// <summary>
    /// Hasta cuándo se da de alta un club, como Camp_Equipos.asp: con preinscripción (<c>S</c>), su plazo; sin ella, mientras
    /// está abierta la inscripción («Realizar el pago de los equipos del club para obtener el código»).
    /// </summary>
    internal static DateTime? Plazo(string? preinscripcion, DateTime? finPreinscripcion, DateTime? finInscripcion) =>
        Texto.Limpio(preinscripcion)?.ToUpperInvariant() == "S" ? finPreinscripcion : finInscripcion;

    /// <summary>Por qué no se puede preinscribir ahora (<c>null</c> si se puede).</summary>
    private string? Motivo(TorneoPreinscripcionFila t) =>
        Texto.Limpio(t.Empresas)?.ToUpperInvariant() == "S" ? "sin-preinscripcion"
        : Plazo(t.Preinscripcion, t.FinPreinscripcion, t.FinInscripcion) is not { } fin || reloj.AhoraMadrid.DateTime >= fin ? "cerrada"
        : null;

    /// <summary>Los clubes que pueden preinscribirse, con nombre y sin los que no son clubes («todos», «renovados», «no está»).</summary>
    private async Task<IReadOnlyList<ClubFila>> ClubesAsync(int idTorneo, bool todos, bool renovados, CancellationToken ct) =>
        [.. (await repositorio.ClubesAsync(idTorneo, todos, renovados, reloj.AhoraMadrid.Year, ct).ConfigureAwait(false))
            .Where(c => Texto.Limpio(c.Club) is not null && c.IdClub.Trim() is not (CualquierClub or ClubesRenovados or ClubNoEsta))];

    /// <summary>
    /// Cerrado («Alta Club AC») si algún participante es un club de <c>SFEP_Clubes</c>: solo esos clubes. Si no, abierto
    /// («Alta Club AA»): todos los clubes de la FEP o, con «1111110» (y sin «1111111»), solo los de licencia de club renovada.
    /// </summary>
    private static (bool Todos, bool SoloRenovados) Acceso(TorneoPreinscripcionFila t)
    {
        if (t.ConClubesConcretos)
        {
            return (false, false);
        }

        var p = t.Participantes.Select(x => x.Trim()).ToHashSet(StringComparer.Ordinal);
        return p.Contains(ClubesRenovados) && !p.Contains(CualquierClub) ? (false, true) : (true, false);
    }

    private async Task<IReadOnlyList<CategoriaPreinscripcionDto>> CategoriasAsync(int idTorneo, CancellationToken ct) =>
        [.. (await repositorio.CategoriasAsync(idTorneo, ct).ConfigureAwait(false))
            .Where(c => Texto.Limpio(c.Genero) is not null && Texto.Limpio(c.Tipo) is not null && c.NumEquiposMax is > 0)
            .Select(c => (Genero: Texto.Requerido(c.Genero).ToUpperInvariant(), Tipo: Texto.Requerido(c.Tipo), c.Cuota, Max: c.NumEquiposMax!.Value))
            .DistinctBy(c => (c.Genero, c.Tipo.ToUpperInvariant()))
            .OrderBy(c => c.Genero switch { "M" => 0, "F" => 1, _ => 2 }).ThenBy(c => c.Tipo, StringComparer.OrdinalIgnoreCase)
            .Select(c => new CategoriaPreinscripcionDto($"{c.Genero}-{c.Tipo.ToUpperInvariant()}", c.Genero,
                ConsultarCompeticionTorneo.NombreCategoria(c.Tipo, c.Genero), Math.Max(c.Cuota ?? 0, 0), c.Max))];

    /// <summary>Como el ASP: CLUB-díamesaño-número, pero con un número aleatorio seguro y sin repetir en el torneo.</summary>
    private async Task<string> CodigoNuevoAsync(int idTorneo, CancellationToken ct)
    {
        var hoy = reloj.AhoraMadrid;
        for (var i = 0; ; i++)
        {
            var codigo = string.Create(CultureInfo.InvariantCulture,
                $"CLUB-{hoy.Day}{hoy.Month}{hoy.Year}-{RandomNumberGenerator.GetInt32(100_000, 1_000_000)}");
            if (i >= 9 || !await repositorio.CodigoUsadoAsync(idTorneo, codigo, ct).ConfigureAwait(false))
            {
                return codigo;
            }
        }
    }

    private static string? Campo(string? valor, int maximo) =>
        Texto.Limpio(valor) is { } v ? (v.Length > maximo ? v[..maximo] : v).Replace('\r', ' ').Replace('\n', ' ') : null;

    private static bool EmailValido(string email) =>
        email.Length <= 150 && MailAddress.TryCreate(email, out var m) && m.Address == email && email.Contains('.', StringComparison.Ordinal);

    /// <summary>Empieza por «%PDF-» (se ignora lo que haya antes en los primeros bytes, como hacen los lectores).</summary>
    internal static bool EsPdf(byte[] contenido)
    {
        var inicio = Encoding.ASCII.GetString(contenido, 0, Math.Min(contenido.Length, 1024));
        return inicio.Contains("%PDF-", StringComparison.Ordinal);
    }

    private CorreoSaliente Aviso(string torneo, NuevaPreinscripcion p, IEnumerable<(CategoriaPreinscripcionDto Categoria, int N)> lineas,
        string urlPago, AdjuntoCorreo autorizacion)
    {
        var inv = CultureInfo.InvariantCulture;
        var t = new StringBuilder()
            .AppendLine(inv, $"Preinscripción del club {p.NombreClub}")
            .AppendLine(inv, $"Torneo: {torneo}")
            .AppendLine()
            .AppendLine("Equipos:");
        foreach (var (c, n) in lineas)
        {
            t.AppendLine(inv, $"  - {c.Nombre}: {n} × {c.Cuota.ToString("0.##", Es)} €");
        }

        t.AppendLine(inv, $"Importe total: {p.Precio.ToString("0.##", Es)} €")
            .AppendLine()
            .AppendLine(inv, $"Responsable: {p.Responsable} · {p.Telefono} · {p.Email}")
            .AppendLine("La autorización del club va adjunta.")
            .AppendLine();
        if (p.Precio > 0)
        {
            t.AppendLine("Si aún no lo has hecho, paga la preinscripción con tarjeta aquí:")
                .AppendLine(urlPago)
                .AppendLine();
        }

        t.AppendLine(p.Precio > 0
                ? "La federación revisará la autorización del club y el pago y te mandará a este email la clave del club, con la que"
                : "La federación revisará la autorización del club y te mandará a este email la clave del club, con la que")
            .AppendLine("podrás crear los equipos y ver los equipos de tu club.");
        var copia = Texto.Limpio(opciones.EmailCompeticion);
        return new CorreoSaliente(p.Email, copia, $"Preinscripción Equipo {torneo}", t.ToString(),
            copia is not null && !string.Equals(copia, p.Email, StringComparison.OrdinalIgnoreCase) ? copia : null, autorizacion);
    }
}
