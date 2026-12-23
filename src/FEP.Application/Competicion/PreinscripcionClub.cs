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
/// <param name="Empresas">«S» si es de empresas: no admite preinscripción de clubes.</param>
/// <param name="IdFederacion">Federación organizadora (0 = FEP, la única que cobra con su pasarela).</param>
public sealed record TorneoPreinscripcionFila(
    int IdTorneo, string? Torneo, string? Visible, string? Preinscripcion, string? ClaseEquipos, DateTime? FinPreinscripcion,
    IReadOnlyList<string> Participantes, bool ConClubesConcretos = false, DateTime? FinInscripcion = null, string? Empresas = null,
    int? IdFederacion = 0);

/// <summary>Lo que un club ya tiene preinscrito en un torneo (solo las finalizadas, sin los clubes escritos a mano).</summary>
public sealed record YaPreinscritoFila(string IdClub, int Solicitudes, int Masculinos, int Femeninos, int Mixtos);

/// <summary>Fila del desglose del torneo en la que se inscriben equipos.</summary>
public sealed record CategoriaPreinscripcionFila(string? Genero, string? Tipo, decimal? Cuota, int? NumEquiposMax);

/// <summary>Club de la lista (<c>SFEP_Clubes</c>).</summary>
public sealed record ClubFila(string IdClub, string? Club, string? Localidad = null, string? Provincia = null);

/// <summary>Lo que se guarda en <c>SFEP_TorneosEquipos_Acesso</c>, como Camp_Equipos_AltaSubir2.asp.</summary>
/// <param name="SinFinalizar">Falta pagarla con tarjeta: se guarda con <c>Borrado = 'S'</c> hasta que Redsys confirme el pago.</param>
public sealed record NuevaPreinscripcion(
    int IdTorneo, string IdClub, string NombreClub, string Dni, string Responsable, string Email, string Telefono, string Codigo,
    int EquiposMasc, int EquiposFem, int EquiposMix, decimal Precio, DateTime Ahora, bool PorTransferencia = false,
    bool SinFinalizar = false);

/// <summary>Los ficheros de una preinscripción: la autorización y, si paga por transferencia, el justificante.</summary>
public sealed record ArchivosPreinscripcion(string Autorizacion, string? Justificante = null);

/// <summary>Una preinscripción guardada, para terminarla por transferencia.</summary>
/// <param name="Cierre">Hora de cierre del torneo, solo si está sin finalizar (<c>Borrado = 'S'</c>).</param>
public sealed record PreinscripcionPendienteFila(
    int IdAcceso, int IdTorneo, string? Torneo, string? Club, string? Dni, string? Email, decimal? Precio,
    string? CodigoPasarela, string? Fp, int? IdFederacion, string? Empresas = null, DateTime? Cierre = null);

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

    /// <summary>
    /// Preinscripciones finalizadas (<c>Borrado = 'N'</c>) de cada club en el torneo, sin los escritos a mano (<c>0099999</c>):
    /// las que esperan el pago con tarjeta no cuentan.
    /// </summary>
    Task<IReadOnlyList<YaPreinscritoFila>> YaPreinscritosAsync(int idTorneo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<YaPreinscritoFila>>([]);


    /// <summary>Si ese código de acceso ya existe en el torneo.</summary>
    Task<bool> CodigoUsadoAsync(int idTorneo, string codigo, CancellationToken ct);

    /// <summary>
    /// Guarda la preinscripción y, dentro de la misma transacción, sus ficheros con <paramref name="guardarArchivos"/> (recibe
    /// el <c>IdAcceso</c> y devuelve los nombres). Con tarjeta lleva su número de pedido de la pasarela (el contador de la
    /// FEP, sin carreras); por transferencia, ninguno. Si un fichero no se puede guardar, no queda nada. Un club puede tener
    /// varias en el mismo torneo: cada una es otra solicitud, como en la web antigua. Devuelve el <c>IdAcceso</c>.
    /// </summary>
    Task<int> GuardarAsync(NuevaPreinscripcion p, Func<int, Task<ArchivosPreinscripcion>> guardarArchivos, CancellationToken ct);

    /// <summary>La preinscripción no borrada (o sin finalizar), de un torneo no borrado; <c>null</c> si no existe.</summary>
    Task<PreinscripcionPendienteFila?> PendienteAsync(int idAcceso, CancellationToken ct);

    /// <summary>
    /// La pasa a pago por transferencia (<c>FP = 'T'</c>, sin pedido de la pasarela) con el justificante que guarda
    /// <paramref name="guardarJustificante"/>, en una transacción, y deja de estar sin finalizar (<c>Borrado = 'N'</c>).
    /// <c>false</c> (sin guardar nada) si entretanto se ha pagado o ya tenía justificante.
    /// </summary>
    Task<bool> PorTransferenciaAsync(int idAcceso, Func<Task<string>> guardarJustificante, CancellationToken ct);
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
    /// A quién se avisa, con copia a competición, si una preinscripción falla al guardarse (como Camp_Equipos_Error.asp).
    /// Vacío: solo a competición.
    /// </summary>
    public string? EmailErrores { get; set; } = "tics@padelfederacion.es";

    /// <summary>
    /// Dirección del pago con el <c>IdAcceso</c> al final. Vacía: la página <c>pago-equipos</c> de la web nueva si la pasarela
    /// está configurada (<c>PagoInscripciones:UrlWeb</c>) y, si no, la de la web antigua (Camp_Equipos_TPV.asp).
    /// </summary>
    public string? UrlPago { get; set; }

    /// <summary>
    /// Cuenta de la FEP para pagar por transferencia: por defecto, la que publica la web actual en Camp_Equipos_AltaClubAA.asp.
    /// Vacía: solo se puede pagar con tarjeta.
    /// </summary>
    public string? Cuenta { get; set; } = "ES04 2100 9055 1522 0086 0752";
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

    /// <summary>Ha fallado algo nuestro al hacerla (503): no está guardada y se ha avisado a la federación si se ha podido.</summary>
    Fallo,
}

/// <summary>Resultado de preinscribirse.</summary>
/// <param name="Referencia">Con <c>Fallo</c>, la del aviso, para encontrarlo en el registro.</param>
/// <param name="Error">Con <c>Fallo</c>, lo que ha fallado, para el registro (no se enseña).</param>
public sealed record RespuestaPreinscripcion(
    EstadoPreinscripcion Estado, PreinscripcionHechaDto? Valor = null, string? Mensaje = null, string? Motivo = null,
    string? Referencia = null, Exception? Error = null);

/// <summary>Resultado de terminar una preinscripción por transferencia (<c>Cerrada</c>: ya pagada o con justificante).</summary>
public sealed record RespuestaTransferencia(
    EstadoPreinscripcion Estado, TransferenciaHechaDto? Valor = null, string? Mensaje = null, string? Motivo = null);

/// <summary>
/// Preinscripción de un club en un torneo por equipos: sustituye a Camp_Equipos_InscPrevia.asp, Camp_Equipos_AltaClubAA.asp,
/// Camp_Equipos_AltaClubAC.asp y Camp_Equipos_AltaSubir2.asp. Guarda la preinscripción, la autorización del club en PDF y
/// avisa por email al responsable (con copia a competición). Se paga en el mismo proceso, con tarjeta (en la página
/// pago-equipos de la web nueva, o en la antigua si no hay pasarela) o por transferencia, con el justificante en el mismo
/// envío. Mientras no se paga con tarjeta, la solicitud está en la base de datos con <c>Borrado = 'S'</c> (la gestión no la ve)
/// y la lista de clubes la enseña sin finalizar; al confirmarse el pago pasa a <c>'N'</c>. La FEP manda la clave del club a
/// mano tras revisar la autorización y el pago, como hasta ahora. Un club puede preinscribirse más de una vez: cada una es
/// otra solicitud. A diferencia del ASP: se mira el plazo, que el club pueda participar, el máximo de equipos por
/// categoría, el tipo y tamaño de los ficheros, y el importe es la suma de la cuota de cada categoría. Como en el ASP, los
/// documentos van adjuntos en el email, que es como los recibe competición para revisarlos.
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

    /// <summary>Torneo abierto, sin club elegido.</summary>
    public const string ClubSinAlta = "Elige tu club de la lista o, si no aparece, marca «Mi club no está en la lista» y escribe su nombre.";

    /// <summary>Torneo abierto y club que no está en la lista, sin decir cuál.</summary>
    public const string FaltaNombreClub = "Escribe el nombre de tu club.";

    /// <summary>Torneo solo para clubes con la licencia de club renovada y uno que no la tiene.</summary>
    public const string ClubSinRenovar = "Ese club no puede preinscribirse: en este torneo solo entran los clubes que han renovado su licencia de club este año.";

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
        var ya = motivo is null
            ? (await repositorio.YaPreinscritosAsync(idTorneo, ct).ConfigureAwait(false))
                .Where(y => y.Solicitudes > 0).GroupBy(y => y.IdClub.Trim()).ToDictionary(g => g.Key, g => g.First())
            : [];
        return new(idTorneo, Texto.Limpio(t.Torneo) ?? "Torneo", Plazo(t.Preinscripcion, t.FinPreinscripcion, t.FinInscripcion),
            motivo is null, motivo, todos,
            [.. clubes.Select(c => new ClubPreinscribibleDto(
                    c.IdClub.Trim(), Texto.Requerido(c.Club), Texto.Limpio(c.Localidad), Texto.Limpio(c.Provincia),
                    ya.TryGetValue(c.IdClub.Trim(), out var y) ? new YaPreinscritoDto(y.Solicitudes, y.Masculinos, y.Femeninos, y.Mixtos) : null))
                .OrderBy(c => c.Nombre, StringComparer.Create(Es, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace))],
            categorias, Cuenta, renovados);
    }

    private string? Cuenta => Texto.Limpio(opciones.Cuenta);

    /// <summary>
    /// Preinscribe el club con la autorización firmada en PDF y, si paga por transferencia, el justificante (PDF, JPG o PNG).
    /// Si falla algo nuestro (la base de datos, el disco), avisa a la federación con lo que se ha rellenado y lo dice.
    /// </summary>
    public async Task<RespuestaPreinscripcion> PreinscribirAsync(
        int idTorneo, PreinscribirClubDto? p, byte[]? autorizacion, byte[]? justificante, CancellationToken ct)
    {
        var sabido = new DatosAviso();
        try
        {
            return await HacerAsync(idTorneo, p, autorizacion, justificante, sabido, ct).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Cualquier fallo: el club tiene que saberlo y la federación también. El controlador lo registra.
        catch (Exception ex) when (p is not null && !(ex is OperationCanceledException && ct.IsCancellationRequested))
#pragma warning restore CA1031
        {
            var referencia = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
            var errores = Texto.Limpio(opciones.EmailErrores);
            var competicion = Texto.Limpio(opciones.EmailCompeticion);
            var avisado = correo.Configurado && (errores ?? competicion) is { } para && await correo.EnviarAsync(
                AvisoError(para, errores is null || competicion == errores ? null : competicion, idTorneo, sabido, p, referencia, autorizacion, justificante),
                CancellationToken.None).ConfigureAwait(false);
            return new(EstadoPreinscripcion.Fallo, Referencia: referencia, Error: ex, Motivo: "fallo",
                Mensaje: "No hemos podido guardar la preinscripción por un fallo nuestro, no por tus datos. "
                    + (avisado ? "La federación ya ha recibido un aviso con lo que has rellenado. " : "")
                    + $"Vuelve a intentarlo en unos minutos y, si sigue fallando, llama al {TelefonoFep} y di esta referencia: {referencia}.");
        }
    }

    /// <summary>Teléfono de la FEP.</summary>
    private const string TelefonoFep = "915 103 400";

    /// <summary>Lo que ya se sabía al fallar: los nombres del torneo y del club.</summary>
    private sealed class DatosAviso
    {
        public string? Torneo { get; set; }

        public string? Club { get; set; }
    }

    private async Task<RespuestaPreinscripcion> HacerAsync(
        int idTorneo, PreinscribirClubDto? p, byte[]? autorizacion, byte[]? justificante, DatosAviso sabido, CancellationToken ct)
    {
        if (idTorneo < 1 || await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t || !Visible(t))
        {
            return new(EstadoPreinscripcion.NoExiste, Mensaje: "No hay ningún torneo por equipos con ese número.");
        }

        sabido.Torneo = Texto.Limpio(t.Torneo);
        if (Motivo(t, p?.Iniciada) is { } motivo)
        {
            return new(EstadoPreinscripcion.Cerrada, Mensaje: motivo switch
            {
                "cerrada" => "El plazo de preinscripción de este torneo ya ha terminado.",
                TorneoCancelado.Motivo => TorneoCancelado.SinInscripciones,
                _ => "Este torneo no tiene preinscripción de clubes.",
            }, Motivo: motivo);
        }

        if (p is null)
        {
            return Mal("Faltan los datos de la preinscripción.");
        }

        // Responsable.
        var nombre = Campo(p.Nombre, 100);
        var apellidos = Campo(p.Apellidos, 150);
        var dni = SoloDni(p.Dni);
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
        var noEsta = idClub == ClubNoEsta && todos;
        if (idClub is null || (idClub == ClubNoEsta && !noEsta))
        {
            return Mal(todos ? ClubSinAlta : "Elige tu club de la lista.");
        }

        if (noEsta)
        {
            // «NO LO ENCUENTRO»: se guarda con el nombre escrito y competición comprueba si está en la base de datos.
            if (Campo(p.NombreClub, 150) is not { } escrito || escrito.Count(char.IsLetterOrDigit) < 3)
            {
                return Mal(FaltaNombreClub);
            }

            nombreClub = escrito;
        }
        else
        {
            var clubes = await ClubesAsync(idTorneo, todos, renovados, ct).ConfigureAwait(false);
            if (clubes.FirstOrDefault(c => c.IdClub.Trim() == idClub) is not { } club || Texto.Limpio(club.Club) is not { } n)
            {
                return Mal(renovados ? ClubSinRenovar : "Ese club no puede preinscribirse en este torneo.");
            }


            nombreClub = n;
        }

        sabido.Club = nombreClub;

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

        // Cómo paga: con tarjeta o por transferencia (sin importe no hay nada que pagar).
        var formaPago = Texto.Limpio(p.FormaPago)?.ToUpperInvariant() ?? "P";
        if (formaPago is not ("P" or "T") || (formaPago == "T" && Cuenta is null))
        {
            return Mal("Elige cómo quieres pagar.");
        }

        var transferencia = formaPago == "T" && precio > 0;
        if (transferencia && ErrorJustificante(justificante) is { } malJustificante)
        {
            return Mal(malJustificante);
        }

        // Sin pasarela propia (o en torneos de otra federación) nadie confirmaría el pago: queda como hasta ahora.
        var sinFinalizar = !transferencia && PagoEquipos.SePuedePagar(pago, null, precio, t.IdFederacion);
        var codigo = await CodigoNuevoAsync(idTorneo, ct).ConfigureAwait(false);
        var ahora = reloj.AhoraMadrid.DateTime;
        int SumaDe(string g) => lineas.Where(l => l.Categoria.Genero == g).Sum(l => l.N);
        var nueva = new NuevaPreinscripcion(
            idTorneo, idClub, nombreClub, dni, $"{nombre} {apellidos}", email, telefono, codigo,
            SumaDe("M"), SumaDe("F"), SumaDe("X"), precio, ahora, transferencia, sinFinalizar);
        // Antes de guardar: si la consulta falla, no queda nada a medias.
        var parecidos = noEsta ? Parecidos(nombreClub, await ClubesAsync(idTorneo, true, false, ct).ConfigureAwait(false)) : [];
        var id = await repositorio.GuardarAsync(nueva, async idAcceso =>
        {
            var archivo = string.Create(CultureInfo.InvariantCulture, $"{idAcceso}-autorizacion.pdf");
            await documentos.GuardarAsync(archivo, autorizacion, ct).ConfigureAwait(false);
            if (!transferencia)
            {
                return new(archivo);
            }

            var resguardo = NombreJustificante(idAcceso, justificante!);
            await documentos.GuardarAsync(resguardo, justificante!, ct).ConfigureAwait(false);
            return new(archivo, resguardo);
        }, ct).ConfigureAwait(false);

        // Ya está guardada: el email sale aunque el navegador haya cortado.
        var urlPago = BaseUrlPago() + id.ToString(CultureInfo.InvariantCulture);
        var enviado = correo.Configurado && await correo.EnviarAsync(
            Aviso(Texto.Limpio(t.Torneo) ?? "el torneo", nueva, lineas.Where(l => l.N > 0).Select(l => (l.Categoria, l.N)), urlPago,
                new AdjuntoCorreo(string.Create(CultureInfo.InvariantCulture, $"{id}-autorizacion.pdf"), autorizacion, "application/pdf"),
                transferencia ? AdjuntoJustificante(id, justificante!) : null),
            CancellationToken.None).ConfigureAwait(false);
        if (noEsta && correo.Configurado && Texto.Limpio(opciones.EmailCompeticion) is { } competicion)
        {
            await correo.EnviarAsync(AvisoRevisarClub(competicion, Texto.Limpio(t.Torneo) ?? "el torneo", id, nueva, parecidos), CancellationToken.None).ConfigureAwait(false);
        }

        return new(EstadoPreinscripcion.Hecha,
            new PreinscripcionHechaDto(id, nombreClub, total, precio, urlPago, enviado, transferencia ? "T" : "P"));
    }

    /// <summary>
    /// Cómo está el pago de una preinscripción, para terminarla; <c>null</c> si no existe, es de una empresa o no tiene importe.
    /// Es pública (la usa la página del pago): no da ningún dato del responsable.
    /// </summary>
    public async Task<PagoPendienteDto?> PendienteAsync(int idAcceso, CancellationToken ct) =>
        await PendienteFilaAsync(idAcceso, ct).ConfigureAwait(false) is { } p
            ? new(p.IdAcceso, p.IdTorneo, Texto.Limpio(p.Torneo) ?? "Torneo por equipos", Texto.Limpio(p.Club) ?? "Club", p.Precio!.Value,
                PagoEquipos.EsPagado(p.CodigoPasarela) ? "pagada" : PagoEquipos.PorTransferencia(p.Fp) ? "en-verificacion"
                    : TorneoCancelado.Es(p.Torneo) ? TorneoCancelado.Motivo : FueraDePlazo(p.Cierre, reloj) ? "fuera-de-plazo" : "pendiente",
                p.IdFederacion is 0 && !TorneoCancelado.Es(p.Torneo) && !FueraDePlazo(p.Cierre, reloj) ? Cuenta : null,
                !TorneoCancelado.Es(p.Torneo) && !FueraDePlazo(p.Cierre, reloj) && !PagoEquipos.PorTransferencia(p.Fp) && PagoEquipos.SePuedePagar(pago, p.CodigoPasarela, p.Precio, p.IdFederacion))
            : null;

    /// <summary>
    /// Paga por transferencia una preinscripción que se iba a pagar con tarjeta (si el club cambia de idea o el banco la
    /// rechaza): guarda el justificante y avisa al responsable y a competición. Pide el DNI del responsable, para que no pueda
    /// hacerlo cualquiera.
    /// </summary>
    public async Task<RespuestaTransferencia> TransferenciaAsync(int idAcceso, string? dni, byte[]? justificante, CancellationToken ct)
    {
        if (await PendienteFilaAsync(idAcceso, ct).ConfigureAwait(false) is not { } p)
        {
            return new(EstadoPreinscripcion.NoExiste, Mensaje: "No hay ninguna preinscripción con ese número.");
        }

        if (PagoEquipos.EsPagado(p.CodigoPasarela) || PagoEquipos.PorTransferencia(p.Fp))
        {
            return YaTerminada;
        }

        if (TorneoCancelado.Es(p.Torneo))
        {
            return new(EstadoPreinscripcion.Cerrada, Mensaje: TorneoCancelado.SinPagos, Motivo: TorneoCancelado.Motivo);
        }

        if (FueraDePlazo(p.Cierre, reloj))
        {
            return new(EstadoPreinscripcion.Cerrada, Mensaje: PlazoPagoTerminado, Motivo: "fuera-de-plazo");
        }

        if (Cuenta is null || p.IdFederacion is not 0)
        {
            return new(EstadoPreinscripcion.Cerrada, Motivo: "no-disponible",
                Mensaje: "Esta preinscripción no se puede pagar por transferencia desde la web. Ponte en contacto con la FEP.");
        }

        var escrito = SoloDni(dni);
        if (escrito.Length == 0 || escrito != SoloDni(p.Dni))
        {
            return new(EstadoPreinscripcion.DatosIncorrectos, Mensaje: "El DNI o NIE no es el del responsable que hizo la preinscripción.");
        }

        if (ErrorJustificante(justificante) is { } mal)
        {
            return new(EstadoPreinscripcion.DatosIncorrectos, Mensaje: mal);
        }

        var guardada = await repositorio.PorTransferenciaAsync(idAcceso, async () =>
        {
            var archivo = NombreJustificante(idAcceso, justificante!);
            await documentos.GuardarAsync(archivo, justificante!, ct).ConfigureAwait(false);
            return archivo;
        }, ct).ConfigureAwait(false);
        if (!guardada)
        {
            return YaTerminada;
        }

        var torneo = Texto.Limpio(p.Torneo) ?? "Torneo por equipos";
        var club = Texto.Limpio(p.Club) ?? "Club";
        var enviado = correo.Configurado && Texto.Limpio(p.Email) is { } email && EmailValido(email)
            && await correo.EnviarAsync(AvisoTransferencia(p, torneo, club, email, AdjuntoJustificante(idAcceso, justificante!)), CancellationToken.None).ConfigureAwait(false);
        return new(EstadoPreinscripcion.Hecha, new TransferenciaHechaDto(idAcceso, p.IdTorneo, torneo, club, p.Precio!.Value, enviado));
    }

    private async Task<PreinscripcionPendienteFila?> PendienteFilaAsync(int idAcceso, CancellationToken ct) =>
        idAcceso > 0 && await repositorio.PendienteAsync(idAcceso, ct).ConfigureAwait(false) is { Precio: > 0 } p
        && Texto.Limpio(p.Empresas)?.ToUpperInvariant() != "S" ? p : null;

    private static readonly RespuestaTransferencia YaTerminada = new(EstadoPreinscripcion.Cerrada,
        Mensaje: "Esta preinscripción ya está pagada o ya tenemos su justificante. No hace falta mandarlo otra vez.", Motivo: "ya-pagado");

    private static string SoloDni(string? dni) => new string((dni ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

    /// <summary>Qué le pasa al justificante de la transferencia; <c>null</c> si vale.</summary>
    internal static string? ErrorJustificante(byte[]? justificante) =>
        justificante is not { Length: > 0 } j ? "Adjunta el justificante de la transferencia."
        : j.Length > MaximoPdf ? $"El justificante no puede pasar de {MaximoPdf / 1024 / 1024} MB."
        : ExtensionJustificante(j) is null ? "El justificante tiene que ser un PDF, JPG o PNG."
        : null;

    /// <summary>Como el <c>{IdAcceso}-pago.pdf</c> de Camp_Equipos_AltaSubir2.asp, con la extensión que sea.</summary>
    private static string NombreJustificante(int idAcceso, byte[] justificante) =>
        string.Create(CultureInfo.InvariantCulture, $"{idAcceso}-pago.{ExtensionJustificante(justificante)}");

    private static AdjuntoCorreo AdjuntoJustificante(int idAcceso, byte[] justificante) => Adjunto(NombreJustificante(idAcceso, justificante), justificante);

    internal static AdjuntoCorreo Adjunto(string nombre, byte[] justificante) => new(nombre, justificante,
        ExtensionJustificante(justificante) switch { "jpg" => "image/jpeg", "png" => "image/png", _ => "application/pdf" });

    private CorreoSaliente AvisoTransferencia(PreinscripcionPendienteFila p, string torneo, string club, string email, AdjuntoCorreo justificante)
    {
        var inv = CultureInfo.InvariantCulture;
        var t = new StringBuilder()
            .AppendLine(inv, $"Pago por transferencia de la preinscripción del club {club}")
            .AppendLine(inv, $"Torneo: {torneo}")
            .AppendLine(inv, $"Preinscripción n.º {p.IdAcceso} · Importe: {p.Precio!.Value.ToString("0.##", Es)} €")
            .AppendLine()
            .AppendLine("Hemos recibido el justificante, que va adjunto. La federación lo comprobará y mandará a este email la")
            .AppendLine("clave del club, con la que podrás crear los equipos y ver los equipos de tu club.");
        var copia = Texto.Limpio(opciones.EmailCompeticion);
        return new CorreoSaliente(email, copia, $"Pago preinscripción Equipo {torneo}", t.ToString(),
            copia is not null && !string.Equals(copia, email, StringComparison.OrdinalIgnoreCase) ? copia : null, justificante);
    }

    private string BaseUrlPago() =>
        !string.IsNullOrWhiteSpace(opciones.UrlPago) ? opciones.UrlPago
        : pago is { Configurado: true } p ? (p.UrlWeb!.EndsWith('/') ? p.UrlWeb : p.UrlWeb + "/") + "pago-equipos?preinscripcion="
        : UrlPagoAntigua;


    private static RespuestaPreinscripcion Mal(string mensaje) => new(EstadoPreinscripcion.DatosIncorrectos, Mensaje: mensaje);

    private static bool Visible(TorneoPreinscripcionFila t) =>
        Texto.Limpio(t.Visible)?.ToUpperInvariant() == "S" && Texto.Limpio(t.ClaseEquipos)?.ToUpperInvariant() == "CLUBES";

    /// <summary>
    /// Hasta cuándo se da de alta un club, como Camp_Equipos.asp: con preinscripción (<c>S</c>), su plazo; sin ella, mientras
    /// está abierta la inscripción («Realizar el pago de los equipos del club para obtener el código»).
    /// </summary>
    internal static DateTime? Plazo(string? preinscripcion, DateTime? finPreinscripcion, DateTime? finInscripcion) =>
        Texto.Limpio(preinscripcion)?.ToUpperInvariant() == "S" ? finPreinscripcion : finInscripcion;

    /// <summary>
    /// Minutos tras la hora de cierre para terminar lo que ya estaba en marcha: pagar una preinscripción hecha a tiempo o acabar
    /// de subir los ficheros de una que se empezó a enviar antes.
    /// </summary>
    public const int MinutosTrasElCierre = 5;

    internal static readonly string PlazoPagoTerminado = string.Create(CultureInfo.InvariantCulture,
        $"El plazo de preinscripción ya ha terminado y han pasado más de {MinutosTrasElCierre} minutos sin completar el pago: la preinscripción no es válida.");

    /// <summary>Si una preinscripción sin finalizar ya no se puede pagar. Sin <paramref name="cierre"/> (no está a medias), nunca.</summary>
    internal static bool FueraDePlazo(DateTime? cierre, IReloj reloj) =>
        cierre is { } c && reloj.AhoraMadrid.DateTime >= c.AddMinutes(MinutosTrasElCierre);

    /// <summary>Por qué no se puede preinscribir ahora (<c>null</c> si se puede).</summary>
    private string? Motivo(TorneoPreinscripcionFila t, DateTimeOffset? iniciada = null) =>
        Texto.Limpio(t.Empresas)?.ToUpperInvariant() == "S" ? "sin-preinscripcion"
        : TorneoCancelado.Es(t.Torneo) ? TorneoCancelado.Motivo
        : Plazo(t.Preinscripcion, t.FinPreinscripcion, t.FinInscripcion) is not { } fin
            || (reloj.AhoraMadrid.DateTime >= fin && (FueraDePlazo(fin, reloj) || !(iniciada < HoraMadrid.ConDesfase(fin)))) ? "cerrada"
        : null;

    /// <summary>Los clubes que pueden preinscribirse, con nombre y sin los que no son clubes («todos», «renovados», «no está»).</summary>
    private async Task<IReadOnlyList<ClubFila>> ClubesAsync(int idTorneo, bool todos, bool renovados, CancellationToken ct) =>
        [.. (await repositorio.ClubesAsync(idTorneo, todos, renovados, reloj.AhoraMadrid.Year, ct).ConfigureAwait(false))
            .Where(c => Texto.Limpio(c.Club) is not null && c.IdClub.Trim() is not (CualquierClub or ClubesRenovados or ClubNoEsta))];

    /// <summary>
    /// Cerrado («Alta Club AC») si algún participante es un club de <c>SFEP_Clubes</c>: solo esos clubes. Si no, abierto
    /// («Alta Club AA»): todos los clubes de la FEP. Con «1111110» (y sin «1111111») también es cerrado: solo los de licencia de
    /// club renovada este año, sin la opción de escribir un club que no está en la lista.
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

    /// <summary>pdf, jpg o png según los primeros bytes; <c>null</c> si no es ninguno.</summary>
    internal static string? ExtensionJustificante(byte[] c) =>
        EsPdf(c) ? "pdf"
        : c.Length > 3 && c[0] == 0xFF && c[1] == 0xD8 && c[2] == 0xFF ? "jpg"
        : c.Length > 8 && c[0] == 0x89 && c[1] == 0x50 && c[2] == 0x4E && c[3] == 0x47 ? "png"
        : null;

    /// <summary>Empieza por «%PDF-» (se ignora lo que haya antes en los primeros bytes, como hacen los lectores).</summary>
    internal static bool EsPdf(byte[] contenido)
    {
        var inicio = Encoding.ASCII.GetString(contenido, 0, Math.Min(contenido.Length, 1024));
        return inicio.Contains("%PDF-", StringComparison.Ordinal);
    }

    /// <summary>
    /// Los clubes de la FEP cuyo nombre se parece al escrito (todas las palabras de uno están en el otro, sin contar las que
    /// llevan casi todos), para que competición los mire primero.
    /// </summary>
    internal static IReadOnlyList<ClubFila> Parecidos(string nombre, IReadOnlyList<ClubFila> clubes)
    {
        var escritas = Palabras(nombre);
        return escritas.Count == 0 ? []
            : [.. clubes.Where(c => Palabras(c.Club) is { Count: > 0 } suyas && (suyas.IsSubsetOf(escritas) || escritas.IsSubsetOf(suyas))).Take(10)];

        static HashSet<string> Palabras(string? texto) =>
            [.. string.Concat((texto ?? "").Normalize(NormalizationForm.FormD)
                    .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    .Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' '))
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length > 1 && w is not ("club" or "padel" or "de" or "del" or "la" or "las" or "el" or "los" or "cd" or "deportivo"))];
    }

    /// <summary>
    /// Para la federación: una preinscripción no se ha podido guardar. Va todo lo rellenado y los PDF, que no quedan en ningún
    /// otro sitio.
    /// </summary>
    private static CorreoSaliente AvisoError(
        string para, string? copia, int idTorneo, DatosAviso sabido, PreinscribirClubDto p, string referencia, byte[]? autorizacion, byte[]? justificante)
    {
        var inv = CultureInfo.InvariantCulture;
        var club = sabido.Club ?? Campo(p.NombreClub, 150) ?? $"club {Campo(p.IdClub, 20) ?? "sin indicar"}";
        var torneo = sabido.Torneo ?? $"torneo {idTorneo.ToString(inv)}";
        var email = Campo(p.Email, 150);
        var t = new StringBuilder()
            .AppendLine("La web no ha podido guardar esta preinscripción por un error. El club lo sabe y puede que lo haya vuelto a intentar:")
            .AppendLine("antes de hacer nada, mirad si ya está en la lista de clubes preinscritos.")
            .AppendLine()
            .AppendLine(inv, $"Referencia del error: {referencia}")
            .AppendLine(inv, $"Torneo: {torneo} (n.º {idTorneo})")
            .AppendLine(inv, $"Club: {club} (código {Campo(p.IdClub, 20) ?? "sin indicar"})")
            .AppendLine(inv, $"Equipos: {string.Join(", ", (p.Equipos ?? new Dictionary<string, int>()).Where(e => e.Value > 0).Take(20).Select(e => $"{Campo(e.Key, 40)}: {e.Value.ToString(inv)}"))}")
            .AppendLine(inv, $"Responsable: {Campo(p.Nombre, 100)} {Campo(p.Apellidos, 150)} · DNI {SoloDni(p.Dni)}")
            .AppendLine(inv, $"Contacto: {Campo(p.Telefono, 30)} · {email}")
            .AppendLine(Texto.Limpio(p.FormaPago)?.ToUpperInvariant() == "T"
                ? "Pago: por transferencia. Puede que el club ya la haya hecho."
                : "Pago: con tarjeta. No se le ha cobrado nada.")
            .AppendLine()
            .AppendLine("Van adjuntos los documentos que ha subido, si se podían leer.");
        return new CorreoSaliente(para, email is not null && EmailValido(email) ? email : null, $"ERROR PREINSCRIPCIÓN: {club} · {torneo}", t.ToString(), copia,
            autorizacion is { Length: > 0 and <= MaximoPdf } && EsPdf(autorizacion) ? new($"autorizacion-{referencia}.pdf", autorizacion, "application/pdf") : null,
            justificante is not null && ErrorJustificante(justificante) is null
                ? Adjunto($"justificante-{referencia}.{ExtensionJustificante(justificante)}", justificante) : null);
    }

    /// <summary>Para competición: hay que comprobar si el club escrito a mano está en la base de datos.</summary>
    private static CorreoSaliente AvisoRevisarClub(string competicion, string torneo, int id, NuevaPreinscripcion p, IReadOnlyList<ClubFila> parecidos)
    {
        var inv = CultureInfo.InvariantCulture;
        var t = new StringBuilder()
            .AppendLine("Un club se ha preinscrito diciendo que no está en la lista. Hay que comprobar si está en la base de datos.")
            .AppendLine()
            .AppendLine(inv, $"Club (escrito a mano): {p.NombreClub}")
            .AppendLine(inv, $"Torneo: {torneo} (n.º {p.IdTorneo})")
            .AppendLine(inv, $"Preinscripción n.º {id}")
            .AppendLine(inv, $"Responsable: {p.Responsable} · {p.Telefono} · {p.Email}");
        if (p.SinFinalizar)
        {
            t.AppendLine("Está pendiente del pago con tarjeta: si no se completa, la preinscripción no vale.");
        }

        t.AppendLine();
        if (parecidos.Count == 0)
        {
            t.AppendLine("No hay ningún club de alta con un nombre parecido.");
        }
        else
        {
            t.AppendLine("Clubes de alta con un nombre parecido:");
            foreach (var c in parecidos)
            {
                var lugar = string.Join(", ", new[] { Texto.Limpio(c.Localidad), Texto.Limpio(c.Provincia) }.Where(x => x is not null));
                t.AppendLine(inv, $"  - {c.IdClub.Trim()} · {Texto.Limpio(c.Club)}{(lugar.Length > 0 ? $" ({lugar})" : "")}");
            }
        }

        t.AppendLine()
            .AppendLine(inv, $"La preinscripción está guardada con el club {ClubNoEsta} («no lo encuentro»). Antes de mandar la clave, ponle su")
            .AppendLine("club si está en la base de datos o dalo de alta si no está.");
        return new CorreoSaliente(competicion, p.Email, $"REVISAR CLUB: {p.NombreClub} · {torneo}", t.ToString());
    }

    private CorreoSaliente Aviso(string torneo, NuevaPreinscripcion p, IEnumerable<(CategoriaPreinscripcionDto Categoria, int N)> lineas,
        string urlPago, AdjuntoCorreo autorizacion, AdjuntoCorreo? justificante)
    {
        var inv = CultureInfo.InvariantCulture;
        var t = new StringBuilder()
            .AppendLine(inv, $"Preinscripción del club {p.NombreClub}")
            .AppendLine(inv, $"Torneo: {torneo}")
            .AppendLine();
        if (p.IdClub == ClubNoEsta)
        {
            t.AppendLine("El club no estaba en la lista: la federación comprobará si está dado de alta antes de mandar la clave.")
                .AppendLine();
        }

        t.AppendLine("Equipos:");
        foreach (var (c, n) in lineas)
        {
            t.AppendLine(inv, $"  - {c.Nombre}: {n} × {c.Cuota.ToString("0.##", Es)} €");
        }

        t.AppendLine(inv, $"Importe total: {p.Precio.ToString("0.##", Es)} €")
            .AppendLine()
            .AppendLine(inv, $"Responsable: {p.Responsable} · {p.Telefono} · {p.Email}");
        if (p.Precio > 0)
        {
            t.AppendLine(p.PorTransferencia ? "Forma de pago: Transferencia" : "Forma de pago: Pasarela de pago (tarjeta)");
        }

        t.AppendLine(justificante is null ? "La autorización del club va adjunta." : "La autorización del club y el justificante de la transferencia van adjuntos.")
            .AppendLine();
        if (p.SinFinalizar)
        {
            t.AppendLine("IMPORTANTE: la preinscripción solo vale si has completado el pago con tarjeta. Si no lo has completado, sale en la")
                .AppendLine("web como «Proceso no finalizado» y tienes que hacer una preinscripción nueva.")
                .AppendLine();
        }
        else if (p.Precio > 0 && !p.PorTransferencia)
        {
            t.AppendLine("Si aún no lo has hecho, termina el pago aquí:")
                .AppendLine(urlPago)
                .AppendLine();
        }

        t.AppendLine(p.Precio > 0
                ? "La federación revisará la autorización del club y el pago y te mandará a este email la clave del club, con la que"
                : "La federación revisará la autorización del club y te mandará a este email la clave del club, con la que")
            .AppendLine("podrás crear los equipos y ver los equipos de tu club.");
        var copia = Texto.Limpio(opciones.EmailCompeticion);
        return new CorreoSaliente(p.Email, copia, $"Preinscripción Equipo {torneo}", t.ToString(),
            copia is not null && !string.Equals(copia, p.Email, StringComparison.OrdinalIgnoreCase) ? copia : null, autorizacion, justificante);
    }
}
