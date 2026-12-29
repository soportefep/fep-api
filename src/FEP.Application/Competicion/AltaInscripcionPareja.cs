using System.Globalization;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using FEP.Application.Comun;
using FEP.Application.Contenidos;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Torneo en el que se inscribe una pareja (<c>SFEP_Torneos</c>).</summary>
/// <param name="FinInscripcion">Cierre de la inscripción (<c>FechaInscripcion</c>, hora de Madrid).</param>
/// <param name="InscripcionSolo">«S»: inscripción individual, sin jugador/a 2.</param>
/// <param name="ObsInscripcion">«S»: el formulario pide observaciones, de hasta <c>NumCaracteresObs</c> caracteres.</param>
public sealed record TorneoAltaFila(
    int IdTorneo, string? Torneo, string? Visible, int IdFederacion, int? Anio, string? TipoTorneo, string? ModalidadTorneo,
    string? Circuito, string? Liga, DateTime? FinInscripcion, string? InscripcionSolo, string? ObsInscripcion, int? NumCaracteresObs,
    string? InfoInscripcion, string? InfFormulario);

/// <summary>Fila del desglose del torneo (<c>SFEP_Torneos_Desglose</c>) con la cuota y las restricciones de inscripción.</summary>
/// <param name="Cuota">Por jugador/a.</param>
/// <param name="RankingSorteo">Tipo de ranking (<c>SFEP_RankingFinal.TipoRanking</c>) con el que se sortea.</param>
/// <param name="Visible">«S»: la categoría se ofrece (en veteranos y menores, las que no se juegan se quedan sin marcar).</param>
/// <param name="DosCategorias">Menores: «N», quien juega esta categoría no puede jugar otra del torneo.</param>
public sealed record DesgloseAltaFila(
    string? Genero, string? Tipo, decimal? Cuota, int? AnoMin, int? AnoMax, int? ResidenciaAutonomia, int? ResidenciaProvincia,
    int? ClubAutonomia, int? ClubProvincia, string? Comunitarios, string? Residentes, string? Extranjeros, int? RankingSorteo,
    string? Visible = null, string? DosCategorias = null, string? ResidenciaAutonomiaNombre = null, string? ResidenciaProvinciaNombre = null,
    string? ClubAutonomiaNombre = null, string? ClubProvinciaNombre = null);

/// <summary>
/// Jugador/a con licencia de jugador del año del torneo (<c>SFEP_Licencia</c> tipo J + <c>SFEP_Fichas</c>), con la comunidad
/// y la provincia del club de su licencia.
/// </summary>
public sealed record JugadorAltaFila(
    int Licencia, string? Nombre, string? Apellido1, string? Apellido2, DateTime? FechaNac, string? Dni, string? Genero,
    int? Comunidad, int? Provincia, string? Tramitado, string? ClubLicencia, int? ClubComunidad, int? ClubProvincia,
    string? Espanol, string? Comunitario, string? Residente, string? AutorizadoFep = null);

/// <summary>Técnico/a con licencia renovada, para enseñar su nombre en el formulario.</summary>
/// <param name="Registro">Está en el Registro Nacional de Técnicos (<c>AutorizacionLOPDTecnico</c>): su nombre se puede enseñar.</param>
public sealed record NombreTecnicoFila(string? Nombre, bool Registro);

/// <summary>Jugador/a que se inscribe: su ficha y el contacto que deja en el formulario.</summary>
/// <param name="ClasificacionFuncional">Silla: de 1 a 4 (<c>Jug1_Clasf_Func</c> y <c>Jug2_Clasf_Func</c>).</param>
public sealed record JugadorNuevo(JugadorAltaFila Ficha, string? Movil, string? Email, decimal Puntos, int? ClasificacionFuncional = null);

/// <summary>
/// Lo que se guarda en <c>SFEP_Inscripciones</c>, como Camp_Parejas_intro.asp: pendiente de pago (<c>Borrado = 'S'</c>)
/// hasta que Redsys lo confirma.
/// </summary>
/// <param name="Reubicar">Veteranos: «S» o «N», si aceptan que se les cambie de categoría si en la suya no hay mínimo.</param>
/// <param name="CuotaMenores">Menores: la cuota de cada uno, que la gestión lee de la inscripción (<c>ImporteJug1</c> y <c>ImporteJug2</c>).</param>
/// <param name="Federacion">Copa por parejas: la federación que inscribe, donde la guardaba el ASP (<c>Ayuntamiento</c>).</param>
/// <param name="Sufijo">Número aleatorio del final del código de inscripción (<c>{torneo}-{inscripción}-{sufijo}</c>).</param>
public sealed record NuevaInscripcionPareja(
    int IdTorneo, JugadorNuevo Jugador1, JugadorNuevo? Jugador2, string Genero, string Categoria, string? Observaciones,
    int Coach, int Sufijo, DateTime Ahora, string? Reubicar = null, decimal? CuotaMenores = null,
    int? Federacion = null);

/// <summary>Inscripción guardada: su id, el número de pedido de la pasarela y el código de inscripción.</summary>
public sealed record InscripcionGuardada(int Id, int Pedido, string Codigo);

/// <summary>
/// Pareja que ya está en la lista y que aún no ha pagado: en menores, la de un torneo «especial» (los TyC Premium); en la
/// Copa por parejas, la que ha inscrito su federación.
/// </summary>
/// <param name="Licencias">Las de sus jugadores, para no repetir una pareja con dos intentos.</param>
/// <param name="Plaza">Por dónde tiene la plaza: una federación o «TYC» (<c>PlazaPremium</c>).</param>
/// <param name="Llamar">Tienen que llamar en lugar de pagar por la web: lo pide la FEP (<c>Newsletters = 'S'</c>) o Redsys ya les cobró otro importe.</param>
/// <param name="Federacion">Copa por parejas: la federación que la ha inscrito.</param>
public sealed record InscripcionPendienteFila(
    int Id, string? Genero, string? Categoria, string? Plaza, bool Llamar, IReadOnlyList<int> Licencias, IReadOnlyList<string> Jugadores,
    string? Federacion = null);

/// <summary>Inscripción buscada por su número de pedido de la pasarela, para confirmar el pago.</summary>
/// <param name="Cuota">Cuota por jugador/a de su género en el torneo.</param>
/// <param name="Pagada">Ya consta el pago (<c>PagoTPV</c> autorizado).</param>
public sealed record InscripcionPagoFila(
    int Id, int IdTorneo, string? Torneo, string? Codigo, string? Genero, string? Categoria, IReadOnlyList<string> Jugadores,
    IReadOnlyList<string> Emails, decimal? Cuota, bool Pagada, string? Modalidad = null);

/// <summary>Alta de inscripciones de parejas y su pago.</summary>
public interface IAltaInscripcionesRepository
{
    /// <summary>El torneo no borrado; <c>null</c> si no existe.</summary>
    Task<TorneoAltaFila?> TorneoAsync(int idTorneo, CancellationToken ct);

    /// <summary>Filas no borradas del desglose del torneo.</summary>
    Task<IReadOnlyList<DesgloseAltaFila>> DesglosesAsync(int idTorneo, CancellationToken ct);

    /// <summary>La licencia de jugador/a (o de silla) de ese año; <c>null</c> si no la hay.</summary>
    Task<JugadorAltaFila?> JugadorAsync(int licencia, int anio, CancellationToken ct, bool silla = false);

    /// <summary>Si es una licencia de técnico tramitada de ese año.</summary>
    Task<bool> TecnicoAsync(int licencia, int anio, CancellationToken ct);

    /// <summary>
    /// El nombre de quien tiene esa licencia de técnico tramitada de ese año y si está en el Registro Nacional de Técnicos;
    /// <c>null</c> si no la hay.
    /// </summary>
    Task<NombreTecnicoFila?> NombreTecnicoAsync(int licencia, int anio, CancellationToken ct);

    /// <summary>Si esa licencia ya está en una inscripción no borrada de ese género en el torneo.</summary>
    Task<bool> YaInscritoAsync(int idTorneo, int licencia, string genero, CancellationToken ct);

    /// <summary>
    /// Menores: si esa licencia ya está en una inscripción no borrada de esa categoría o, sin categoría (<c>null</c>), en
    /// cualquiera del torneo. Sin categoría vale también para silla, donde cada uno juega solo con una pareja.
    /// </summary>
    Task<bool> YaInscritoMenoresAsync(int idTorneo, int licencia, string? categoria, CancellationToken ct);

    /// <summary>
    /// Si tiene una inhabilitación nacional vigente: sin fecha de fin o con ella sin pasar (decidido el 29/12/2026: el ASP, fuera de
    /// menores, solo miraba las sanciones de un torneo de 2020). En silla, la ficha se busca por la licencia de silla.
    /// </summary>
    Task<bool> SancionadoAsync(int licencia, CancellationToken ct, bool silla = false);

    /// <summary>Puntos de la licencia en ese ranking (0 si no está).</summary>
    Task<decimal> PuntosAsync(int licencia, int idFederacion, int tipoRanking, CancellationToken ct);

    /// <summary>Guarda la inscripción pendiente de pago con un número de pedido nuevo del contador de la FEP.</summary>
    Task<InscripcionGuardada> GuardarAsync(NuevaInscripcionPareja p, CancellationToken ct);

    /// <summary>
    /// Guarda una inscripción que no se paga: cuenta desde el primer momento (<c>Borrado = 'N'</c>). <c>null</c> si alguno de
    /// los dos ya está en otra que cuenta (p. ej. si se manda el formulario dos veces seguidas): de ese género o de esa
    /// categoría, si se dicen, o en cualquiera del torneo.
    /// </summary>
    Task<InscripcionGuardada?> GuardarSinPagoAsync(NuevaInscripcionPareja p, CancellationToken ct, string? genero = null, string? categoria = null);

    /// <summary>
    /// Parejas sin pagar de un torneo «especial» de menores (Torneo_Inscritos.asp de la web del circuito), de la última a la
    /// primera; ninguna si no es especial. Sin las que ya tienen en su categoría otra inscripción que cuenta.
    /// </summary>
    Task<IReadOnlyList<InscripcionPendienteFila>> PendientesAsync(int idTorneo, CancellationToken ct);

    /// <summary>
    /// Prepara el pago de una inscripción pendiente, con la cuota de cada uno: le da un pedido (el que tenía, si aún no se ha
    /// usado) y un código, si no lo tenía. <c>null</c> si ya no está pendiente.
    /// </summary>
    Task<InscripcionGuardada?> PrepararPagoAsync(int id, decimal cuota, int sufijo, CancellationToken ct);

    /// <summary>La inscripción con ese número de pedido en un torneo de la FEP; <c>null</c> si no la hay.</summary>
    Task<InscripcionPagoFila?> PorPedidoAsync(int pedido, CancellationToken ct);

    /// <summary>
    /// Anota el pago autorizado (<c>PagoTPV</c>) y da de alta la inscripción (<c>Borrado = 'N'</c>). <c>true</c> solo si
    /// estaba sin pagar: así el resguardo se manda una vez aunque lleguen la notificación y la vuelta del pago.
    /// </summary>
    Task<bool> MarcarPagadaAsync(int id, string respuesta, CancellationToken ct);

    /// <summary>
    /// Menores, al pagar: apunta el coach en la lista de coach del torneo (la que usa la gestión) y quita a los dos de «Busco
    /// pareja». Si falla no se pierde el pago: queda en el registro.
    /// </summary>
    Task AnotarMenoresAsync(int id, DateTime ahora, CancellationToken ct);

    /// <summary>Anota el código de un pago no autorizado, si no estaba ya pagada.</summary>
    Task AnotarRechazoAsync(int id, string respuesta, CancellationToken ct);
}

/// <summary>
/// Pasarela de pago Redsys de las inscripciones (sección <c>PagoInscripciones</c>). La clave del comercio solo va en la
/// configuración del servidor (variables de entorno o user-secrets), nunca en appsettings.json ni en el código. Sin ella, el
/// formulario dice que la inscripción se hace en la web actual.
/// </summary>
public sealed class OpcionesPagoInscripcion
{
    public const string Seccion = "PagoInscripciones";

    /// <summary>Página de pago de Redsys (pruebas: https://sis-t.redsys.es:25443/sis/realizarPago).</summary>
    public string UrlRedsys { get; set; } = "https://sis.redsys.es/sis/realizarPago";

    /// <summary>Código de comercio (FUC).</summary>
    public string? CodigoComercio { get; set; }

    /// <summary>Terminal del comercio.</summary>
    public string Terminal { get; set; } = "002";

    /// <summary>Clave secreta del comercio para HMAC_SHA256_V1 (base64).</summary>
    public string? Clave { get; set; }

    /// <summary>URL pública de la API a la que Redsys manda la notificación del pago.</summary>
    public string? UrlNotificacion { get; set; }

    /// <summary>Web pública (termina en /): la vuelta del pago es <c>inscripcion-pago</c> y el resguardo enlaza <c>eliminar-inscripcion</c>.</summary>
    public string? UrlWeb { get; set; }

    /// <summary>Todo lo necesario para cobrar.</summary>
    public bool Configurado =>
        !string.IsNullOrWhiteSpace(CodigoComercio) && !string.IsNullOrWhiteSpace(Clave) && !string.IsNullOrWhiteSpace(Terminal)
        && Uri.TryCreate(UrlRedsys, UriKind.Absolute, out _) && Uri.TryCreate(UrlNotificacion, UriKind.Absolute, out _)
        && ConWeb;

    /// <summary>Está la dirección de la web, para los enlaces de los emails.</summary>
    public bool ConWeb => Uri.TryCreate(UrlWeb, UriKind.Absolute, out _);
}

/// <summary>Qué ha pasado al inscribirse.</summary>
public enum EstadoAltaInscripcion
{
    /// <summary>Guardada: pendiente de pago o, si no hay nada que pagar aquí (silla o cuota de 0 €), ya hecha (201).</summary>
    Creada,

    /// <summary>No existe el torneo o no es visible (404).</summary>
    NoExiste,

    /// <summary>No se puede inscribir aquí ahora: plazo cerrado, torneo de la web actual o sin pasarela (409).</summary>
    NoDisponible,

    /// <summary>Faltan datos o algún jugador/a no cumple (400).</summary>
    DatosIncorrectos,
}

/// <summary>Resultado de inscribirse.</summary>
public sealed record RespuestaAltaInscripcion(
    EstadoAltaInscripcion Estado, InscripcionParejaCreadaDto? Valor = null, string? Mensaje = null, string? Motivo = null);

/// <summary>Qué ha pasado al confirmar un pago.</summary>
public enum EstadoPagoInscripcion
{
    /// <summary>Respuesta válida de Redsys (autorizada o no).</summary>
    Valida,

    /// <summary>Sin firma de Redsys o firma que no es la del comercio (400).</summary>
    FirmaIncorrecta,

    /// <summary>No hay ninguna inscripción con ese pedido (404).</summary>
    NoExiste,
}

/// <summary>Resultado de confirmar un pago.</summary>
public sealed record RespuestaPagoInscripcion(EstadoPagoInscripcion Estado, PagoInscripcionParejaDto? Valor = null);

/// <summary>
/// Inscripción de una pareja en un torneo con pago por Redsys: sustituye a Camp_Parejas.asp y Camp_Parejas_Veteranos.asp (formularios),
/// Camp_Parejas_intro.asp (comprobaciones y alta), Camp_Parejas_TPV.asp (pago), Camp_Parejas_TPV_Pago.asp (notificación) y
/// Camp_Parejas_TPV_OK.asp (vuelta y resguardo). Mismas comprobaciones que el ASP (licencia del año tramitada, DNI y fecha
/// de nacimiento de la ficha, ya inscrito, inhabilitación nacional, nacionalidad y comunidad o provincia de residencia o del club) y
/// además: plazo, años de nacimiento del torneo, la misma licencia dos veces, coach con licencia de técnico renovada y email.
/// A diferencia del ASP, solo da por pagada una inscripción con una respuesta de Redsys con la firma del comercio (la página
/// de vuelta del ASP la daba por pagada con solo abrirla) y del importe que tocaba. En veteranos se elige además la
/// categoría de edad y se dice si se acepta la reubicación; el género sale de las fichas, como en comboGenero.asp. La licencia
/// tiene que ser la del año del torneo: el ASP pedía a la vez la del año en curso y en diciembre no dejaba apuntarse a enero.
/// <para>Menores por parejas (Torneo.asp, comboCatMenores.asp y Torneo_intro.asp de la web del circuito): se elige la categoría
/// de edad, no se pide el DNI (muchos no lo tienen), los no españoles necesitan la autorización de la FEP.
/// Chico y chica van a la categoría mixta, si el torneo la tiene: el ASP la ofrecía y luego guardaba
/// la del jugador 1. El coach y «Busco pareja» se anotan al pagar, no al rellenar el formulario.</para>
/// <para>Silla de ruedas (Camp_Silla.asp y Camp_Silla_intro.asp): con la licencia de silla y la clasificación funcional de cada
/// uno, en la categoría mixta. Como en el ASP, no se cobra aunque haya cuota: queda hecha al
/// momento (decidido el 28/12/2026). El DNI se comprueba (en el ASP estaba comentado) y nadie puede estar en dos parejas.</para>
/// </summary>
public sealed partial class AltaInscripcionPareja(
    IAltaInscripcionesRepository repositorio, IEnvioCorreo correo, IHtmlSeguro html, OpcionesPagoInscripcion pago, IReloj reloj,
    ICopaParejasRepository? copa = null, IntentosClaveClub? intentos = null)
{
    /// <summary>Caracteres de las observaciones si el torneo las pide sin decir cuántos.</summary>
    public const int ObservacionesPorDefecto = 200;

    /// <summary>Categoría de las inscripciones absolutas (Camp_Parejas.asp no la pide); en veteranos se elige.</summary>
    public const string Categoria = "ABSOLUTO";

    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    /// <summary>Datos del formulario; <c>null</c> si el torneo no existe o no es visible.</summary>
    public async Task<FormularioInscripcionParejaDto?> FormularioAsync(int idTorneo, CancellationToken ct)
    {
        if (idTorneo < 1 || await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t || !Visible(t))
        {
            return null;
        }

        var desgloses = await DesglosesAsync(idTorneo, ct).ConfigureAwait(false);
        var federaciones = await FederacionesCopaAsync(t, ct).ConfigureAwait(false);
        var motivo = Motivo(t, desgloses) ?? FaltanClaves(t, federaciones);
        var veteranos = EsVeteranos(t.ModalidadTorneo);
        var menores = EsMenores(t.ModalidadTorneo);
        if (veteranos || menores)
        {
            desgloses = Admitidos(t, desgloses);
        }

        var anios = desgloses.Where(d => d.AnoMin is > 0).Select(d => d.AnoMin!.Value).DefaultIfEmpty().Min();
        var aniosMax = desgloses.Where(d => d.AnoMax is > 0).Select(d => d.AnoMax!.Value).DefaultIfEmpty().Max();
        return new(idTorneo, Texto.Limpio(t.Torneo) ?? "Torneo", t.FinInscripcion, motivo is null, motivo, Individual(t),
            MaxObservaciones(t), anios > 0 ? anios : null, aniosMax > 0 ? aniosMax : null,
            Html(t.InfoInscripcion), Html(t.InfFormulario),
            veteranos || menores ? CuotasPorEdad(desgloses, menores) : [.. desgloses.Where(d => Texto.Limpio(d.Tipo)?.ToUpperInvariant() == Categoria)
                .Select(d => Texto.Requerido(d.Genero).ToUpperInvariant()).Where(g => g is "M" or "F" or "X").Distinct()
                .OrderBy(g => g switch { "M" => 0, "F" => 1, _ => 2 })
                .Select(g => ConRequisitos(new CuotaInscripcionParejaDto(g, NombreCategoria(Categoria, g), Cuota(desgloses, g)),
                    desgloses.First(d => Clave(d.Tipo) == Categoria && Clave(d.Genero) == g)))], veteranos, menores,
            Opciones(federaciones), EsSilla(t.Circuito));
    }

    /// <summary>
    /// Cada categoría de edad y género de un torneo de veteranos o de menores, con su cuota y sus años de nacimiento. En
    /// menores, de mayores a pequeños, como comboCatMenores.asp.
    /// </summary>
    private static IReadOnlyList<CuotaInscripcionParejaDto> CuotasPorEdad(IReadOnlyList<DesgloseAltaFila> desgloses, bool menores) =>
        [.. desgloses.Select(d => (Fila: d, Tipo: Texto.Requerido(d.Tipo), Genero: Texto.Requerido(d.Genero).ToUpperInvariant()))
            .Where(d => d.Genero is "M" or "F" or "X")
            .OrderBy(d => menores ? d.Fila.AnoMin ?? 0 : 0).ThenBy(d => d.Tipo, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.Genero switch { "M" => 0, "F" => 1, _ => 2 })
            .Select(d => ConRequisitos(new CuotaInscripcionParejaDto(d.Genero, NombreCategoria(d.Tipo, d.Genero), Math.Max(d.Fila.Cuota ?? 0, 0),
                d.Tipo, d.Fila.AnoMin is > 0 ? d.Fila.AnoMin : null, d.Fila.AnoMax is > 0 ? d.Fila.AnoMax : null), d.Fila))];

    /// <summary>De qué comunidad o provincia hay que ser, para decirlo antes de rellenar el formulario.</summary>
    private static CuotaInscripcionParejaDto ConRequisitos(CuotaInscripcionParejaDto cuota, DesgloseAltaFila d) => cuota with
    {
        ComunidadResidencia = d.ResidenciaAutonomia is > 0 ? Texto.Limpio(d.ResidenciaAutonomiaNombre) : null,
        ComunidadClub = d.ClubAutonomia is > 0 ? Texto.Limpio(d.ClubAutonomiaNombre) : null,
        ProvinciaResidencia = d.ResidenciaProvincia is > 0 ? Texto.Limpio(d.ResidenciaProvinciaNombre) : null,
        ProvinciaClub = d.ClubProvincia is > 0 ? Texto.Limpio(d.ClubProvinciaNombre) : null,
    };

    /// <summary>
    /// Si en este torneo una pareja se inscribe (y paga) aquí: el «Inscribirme» de la ficha lleva al formulario nuevo. Si no se
    /// cobra nada (silla o, con <paramref name="cobra"/> a <c>false</c>, todas las categorías de 0 €), no hace falta la pasarela.
    /// </summary>
    public static bool SeInscribeAqui(OpcionesPagoInscripcion pago, int idFederacion, string? tipoTorneo, string? modalidad, string? circuito, string? liga, bool cobra = true) =>
        (pago.Configurado || (pago.ConWeb && (!cobra || EsSilla(circuito)))) && TipoAdmitido(idFederacion, tipoTorneo, modalidad, circuito, liga);

    /// <summary>
    /// De quién es una licencia, para verlo al escribirla en el formulario (antes datonombre.asp, datoape1.asp, datoape2.asp y
    /// datotecnico.asp). Solo con la inscripción del torneo abierta. En menores, solo el nombre de pila, como en la web del
    /// circuito; en veteranos, también el género, que decide las categorías (antes comboCatVeteranos.asp y comboGenero.asp); de un
    /// técnico/a, si está en el Registro Nacional de Técnicos. <c>null</c> si el torneo no existe o no está abierto.
    /// </summary>
    public async Task<NombreLicenciaDto?> NombreAsync(int idTorneo, int licencia, bool tecnico, CancellationToken ct)
    {
        if (idTorneo < 1 || licencia < 1 || await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t || !Visible(t)
            || Motivo(t, await DesglosesAsync(idTorneo, ct).ConfigureAwait(false)) is not null)
        {
            return null;
        }

        var anio = AnioLicencias(t);
        if (tecnico)
        {
            return await repositorio.NombreTecnicoAsync(licencia, anio, ct).ConfigureAwait(false) is { } n
                ? new(true, n.Registro ? Texto.Limpio(n.Nombre) : null)
                : new(false, null, Anio: anio);
        }

        return await repositorio.JugadorAsync(licencia, anio, ct, EsSilla(t.Circuito)).ConfigureAwait(false) is { } f
            ? new(true, EsMenores(t.ModalidadTorneo) ? Texto.Limpio(f.Nombre) : NombreCompleto(f),
                EsVeteranos(t.ModalidadTorneo) ? Texto.Limpio(f.Genero)?.ToUpperInvariant() : null)
            : new(false, null, Anio: anio);
    }

    /// <summary>El año de las licencias: el del torneo.</summary>
    private int AnioLicencias(TorneoAltaFila t) => t.Anio is > 2000 ? t.Anio.Value : reloj.AhoraMadrid.Year;

    /// <summary>
    /// Comprueba la pareja y guarda la inscripción pendiente de pago, con lo que hay que mandar a Redsys. En silla no se
    /// cobra, aunque haya cuota (como Camp_Silla_intro.asp), ni en las categorías de 0 € (el ASP mandaba a pagar 0 € al banco):
    /// queda hecha y se manda el resguardo.
    /// </summary>
    public async Task<RespuestaAltaInscripcion> InscribirAsync(int idTorneo, InscribirParejaDto? p, CancellationToken ct)
    {
        if (idTorneo < 1 || await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t || !Visible(t))
        {
            return new(EstadoAltaInscripcion.NoExiste, Mensaje: "No hay ningún torneo con ese número.");
        }

        var desgloses = await DesglosesAsync(idTorneo, ct).ConfigureAwait(false);
        var federaciones = await FederacionesCopaAsync(t, ct).ConfigureAwait(false);
        if ((Motivo(t, desgloses) ?? FaltanClaves(t, federaciones)) is { } motivo)
        {
            return new(EstadoAltaInscripcion.NoDisponible, Mensaje: motivo switch
            {
                TorneoCancelado.Motivo => TorneoCancelado.SinInscripciones,
                "cerrada" => "La inscripción de este torneo está cerrada.",
                SinClaves => "En este torneo inscribe la federación autonómica y aún no están dadas las claves. Ponte en contacto con la FEP.",
                "liga" => "Las ligas por parejas no se inscriben por la web. Escribe a competicion@padelfederacion.es.",
                "sin-pago" => "La inscripción con pago aún no está disponible en esta web. Inscríbete en la web actual de la FEP.",
                _ => "Este torneo se inscribe en la web actual de la FEP.",
            }, Motivo: motivo);
        }

        if (p?.Jugador1 is null)
        {
            return Mal("Faltan los datos del jugador/a 1.");
        }

        var individual = Individual(t);
        if (!individual && p.Jugador2 is null)
        {
            return Mal("Faltan los datos del jugador/a 2.");
        }

        if (!p.AceptaPrivacidad)
        {
            return Mal("Tienes que aceptar la política de privacidad.");
        }

        // Copa por parejas: antes de mirar a los jugadores, la clave de la federación.
        if (federaciones.Count > 0 && ErrorClave(idTorneo, federaciones, p) is { } errorClave)
        {
            return Mal(errorClave);
        }

        // Datos del formulario. En menores no se pide el DNI, como en la web del circuito.
        var menores = EsMenores(t.ModalidadTorneo);
        var silla = EsSilla(t.Circuito);
        var formulario = individual ? new[] { (1, p.Jugador1) } : new[] { (1, p.Jugador1), (2, p.Jugador2!) };
        foreach (var (n, j) in formulario)
        {
            if (j.Licencia is not > 0)
            {
                return Mal($"Escribe el número de licencia{(silla ? " de silla" : "")} del jugador/a {n}.");
            }

            if (silla && j.ClasificacionFuncional is not (>= 1 and <= 4))
            {
                return Mal($"Elige la clasificación funcional del jugador/a {n}: de 1 a 4.");
            }

            if (!menores && Dni(j.Dni) is not { Length: >= 5 })
            {
                return Mal($"Escribe el DNI o NIE del jugador/a {n}.");
            }

            if (j.FechaNacimiento is null)
            {
                return Mal($"Escribe la fecha de nacimiento del jugador/a {n}.");
            }

            if (Campo(j.Email, 150) is { } e && !EmailValido(e))
            {
                return Mal($"El email del jugador/a {n} no es válido.");
            }
        }

        // Obligatorio para los dos en todas las inscripciones (28/12/2026); en la web actual no lo es.
        var aviso = federaciones.Count > 0 ? "a los dos les mandamos el enlace para pagar" : "ahí mandamos el resguardo de la inscripción";
        if (Campo(p.Jugador1.Email, 150) is null)
        {
            return Mal($"Escribe el email del jugador/a 1: {aviso}.");
        }

        if (!individual && Campo(p.Jugador2!.Email, 150) is null)
        {
            return Mal($"Escribe el email del jugador/a 2: {aviso}.");
        }

        if (!individual && p.Jugador1.Licencia == p.Jugador2!.Licencia)
        {
            return Mal("Los dos jugadores/as no pueden tener la misma licencia.");
        }

        // Veteranos y menores: la categoría de edad (como se llama en el desglose). En veteranos, además, la reubicación.
        desgloses = Admitidos(t, desgloses);
        var veteranos = EsVeteranos(t.ModalidadTorneo);
        var categoria = Categoria;
        if (veteranos || menores)
        {
            var pedida = Texto.Limpio(p.Categoria);
            if (pedida is null || desgloses.Select(d => Texto.Limpio(d.Tipo)).FirstOrDefault(c => string.Equals(c, pedida, StringComparison.OrdinalIgnoreCase)) is not { } elegida)
            {
                return Mal("Elige la categoría en la que vais a jugar.");
            }

            categoria = elegida;
            if (veteranos && p.AceptaReubicacion is null)
            {
                return Mal("Di si aceptáis que os cambiemos de categoría si en la vuestra no hay suficientes parejas.");
            }
        }

        var anio = AnioLicencias(t);
        var fichas = new List<JugadorAltaFila>();
        var errores = new List<string>();
        foreach (var (n, j) in formulario)
        {
            var f = await repositorio.JugadorAsync(j.Licencia!.Value, anio, ct, silla).ConfigureAwait(false);
            if (Identidad(f, j, anio, menores, silla) is { } error)
            {
                errores.Add($"Jugador/a {n}: {error}");
            }
            else
            {
                fichas.Add(f!);
            }
        }

        if (errores.Count > 0)
        {
            return Mal(string.Join(" ", errores));
        }

        // Género de la inscripción, como el ASP: el de los dos si coincide; si no (o individual), mixta. En silla el ASP guardaba
        // siempre mixta, que es la única categoría de esos torneos; si uno no la tuviera, como en los demás.
        var g1 = Texto.Limpio(fichas[0].Genero)?.ToUpperInvariant();
        var soloMixta = silla && desgloses.Any(d => Clave(d.Genero) == "X");
        var genero = !soloMixta && fichas.Count == 2 && g1 is ("M" or "F") && g1 == Texto.Limpio(fichas[1].Genero)?.ToUpperInvariant() ? g1 : "X";
        var desglose = desgloses.FirstOrDefault(d => string.Equals(Texto.Limpio(d.Tipo), categoria, StringComparison.OrdinalIgnoreCase)
            && Texto.Limpio(d.Genero)?.ToUpperInvariant() == genero);
        if (desglose is null)
        {
            var nombre = NombreCategoria(categoria, genero).ToLower(Es);
            return Mal($"Este torneo no tiene {(nombre.StartsWith("categoría", StringComparison.Ordinal) ? "" : "categoría ")}{nombre}.");
        }

        var cuota = Math.Max(desglose.Cuota ?? 0, 0);
        if (desglose.Cuota is not >= 0 && !silla)   // sin escribir no es lo mismo que 0 €
        {
            return new(EstadoAltaInscripcion.NoDisponible, Mensaje: "Este torneo se inscribe en la web actual de la FEP.", Motivo: "web-actual");
        }

        for (var i = 0; i < fichas.Count; i++)
        {
            if (await Restricciones(idTorneo, fichas[i], genero, desglose, menores, silla, ct).ConfigureAwait(false) is { } error)
            {
                errores.Add($"Jugador/a {i + 1}: {error}");
            }
        }

        var comoEliminar = ComoEliminar(silla || cuota == 0);
        if (errores.Count > 0)
        {
            if (errores.Any(e => e.EndsWith(YaInscrito, StringComparison.Ordinal)))
            {
                errores.Add(comoEliminar);   // una vez, aunque lo estén los dos
            }

            if (errores.Any(e => e.Contains(QueAdmite, StringComparison.Ordinal)))
            {
                errores.Add(ComoCorregirZona);
            }

            return Mal(string.Join(" ", errores));
        }

        // Coach (opcional): licencia de técnico renovada del año.
        var coach = 0;
        if (p.LicenciaCoach is > 0 and var lc)
        {
            if (!await repositorio.TecnicoAsync(lc, anio, ct).ConfigureAwait(false))
            {
                return Mal($"La licencia {lc.ToString(CultureInfo.InvariantCulture)} no es de un técnico/a con la licencia renovada para {anio.ToString(CultureInfo.InvariantCulture)}. Déjala en blanco si no lleváis coach.");
            }

            coach = lc;
        }

        string? observaciones = null;
        if (MaxObservaciones(t) is > 0 and var max && Campo(p.Observaciones, max) is { } obs)
        {
            observaciones = obs;
        }

        // Puntos con el ranking con el que se sortea la categoría.
        async Task<decimal> Puntos(JugadorAltaFila f) => desglose.RankingSorteo is > 0 and var r
            ? await repositorio.PuntosAsync(f.Licencia, t.IdFederacion, r, ct).ConfigureAwait(false)
            : 0;

        var j1 = new JugadorNuevo(fichas[0], Campo(p.Jugador1.Movil, 30), Campo(p.Jugador1.Email, 150), await Puntos(fichas[0]).ConfigureAwait(false),
            silla ? p.Jugador1.ClasificacionFuncional : null);
        var j2 = fichas.Count == 2
            ? new JugadorNuevo(fichas[1], Campo(p.Jugador2!.Movil, 30), Campo(p.Jugador2.Email, 150), await Puntos(fichas[1]).ConfigureAwait(false),
                silla ? p.Jugador2.ClasificacionFuncional : null)
            : null;
        var nueva = new NuevaInscripcionPareja(idTorneo, j1, j2, genero, categoria, observaciones, coach,
            RandomNumberGenerator.GetInt32(1000, 10_000), reloj.AhoraMadrid.DateTime, !veteranos ? null : p.AceptaReubicacion == true ? "S" : "N",
            menores ? cuota : null, federaciones.Count > 0 ? p.IdFederacion : null);
        var torneo = Texto.Limpio(t.Torneo) ?? "Torneo";
        var jugadores = fichas.Select(NombreCompleto).ToList();
        if (silla || cuota == 0)
        {
            // Los repetidos, como en Restricciones: en silla, en todo el torneo; en menores, según DosCategorias; si no, por género.
            if (await repositorio.GuardarSinPagoAsync(nueva, ct, silla || menores ? null : genero,
                    menores && Texto.Limpio(desglose.DosCategorias)?.ToUpperInvariant() != "N" ? categoria : null).ConfigureAwait(false) is not { } hecha)
            {
                return Mal($"Alguno de los dos {YaInscrito} {comoEliminar}");
            }

            var resguardo = await EnviarResguardoAsync(new InscripcionPagoFila(hecha.Id, idTorneo, t.Torneo, hecha.Codigo, genero, categoria, jugadores,
                [.. new[] { j1.Email, j2?.Email }.OfType<string>()], null, false, t.ModalidadTorneo), null, ct, conCodigo: false).ConfigureAwait(false);
            return new(EstadoAltaInscripcion.Creada, new InscripcionParejaCreadaDto(
                hecha.Id, idTorneo, torneo, NombreCategoria(categoria, genero), jugadores, 0, null, Resguardo: resguardo));
        }

        var guardada = await repositorio.GuardarAsync(nueva, ct).ConfigureAwait(false);
        var importe = cuota * fichas.Count;
        var avisados = federaciones.Count > 0
            && await AvisarPagoAsync(NombreFederacion(federaciones.First(f => f.Id == p.IdFederacion)), t, nueva, guardada, importe, ct).ConfigureAwait(false);
        return new(EstadoAltaInscripcion.Creada, new InscripcionParejaCreadaDto(
            guardada.Id, idTorneo, torneo, NombreCategoria(categoria, genero), jugadores, importe,
            Pago(guardada, importe, $"{torneo}-{guardada.Id.ToString(CultureInfo.InvariantCulture)}"), avisados));
    }

    /// <summary>
    /// Parejas de un torneo «especial» de menores (los TyC Premium) o de la Copa por parejas que están en la lista y aún no
    /// han pagado, mientras se puede pagar; <c>null</c> si el torneo no existe o no es visible.
    /// </summary>
    public async Task<IReadOnlyList<InscripcionPendienteDto>?> PendientesAsync(int idTorneo, CancellationToken ct)
    {
        if (idTorneo < 1 || await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t || !Visible(t))
        {
            return null;
        }

        var federaciones = await FederacionesCopaAsync(t, ct).ConfigureAwait(false);
        if (!EsMenores(t.ModalidadTorneo) && federaciones.Count == 0)
        {
            return [];
        }

        var desgloses = await DesglosesAsync(idTorneo, ct).ConfigureAwait(false);
        if (Motivo(t, desgloses) is not null)
        {
            return [];
        }

        return [.. (await ParejasSinPagarAsync(idTorneo, federaciones.Count > 0, ct).ConfigureAwait(false))
            .DistinctBy(p => (string.Join('-', p.Licencias.Order()), Clave(p.Genero), Clave(p.Categoria)))   // un intento por pareja: el último
            .Select(p => new InscripcionPendienteDto(p.Id, NombreCategoria(Texto.Limpio(p.Categoria) ?? "", Clave(p.Genero)), p.Jugadores,
                Texto.Limpio(p.Plaza), CuotaPendiente(desgloses, p) * p.Jugadores.Count, p.Llamar, Texto.Limpio(p.Federacion)))];
    }

    /// <summary>Si <see cref="PagarPendienteAsync"/> la encontraría: el torneo admite pagos y la pareja está en la lista sin pagar.</summary>
    private async Task<bool> SigueSinPagarAsync(int idTorneo, int id, CancellationToken ct)
    {
        if (await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t || !Visible(t))
        {
            return false;
        }

        var deCopa = (await FederacionesCopaAsync(t, ct).ConfigureAwait(false)).Count > 0;
        return (EsMenores(t.ModalidadTorneo) || deCopa)
            && Motivo(t, await DesglosesAsync(idTorneo, ct).ConfigureAwait(false)) is null
            && (await ParejasSinPagarAsync(idTorneo, deCopa, ct).ConfigureAwait(false)).Any(p => p.Id == id && !p.Llamar);
    }

    /// <summary>Las de la Copa por parejas están en su propia consulta: la de menores es solo de torneos «especiales».</summary>
    private Task<IReadOnlyList<InscripcionPendienteFila>> ParejasSinPagarAsync(int idTorneo, bool deCopa, CancellationToken ct) =>
        deCopa ? copa!.PendientesAsync(idTorneo, ct) : repositorio.PendientesAsync(idTorneo, ct);

    /// <summary>
    /// Pago de una de esas parejas (antes Pagar-Inscripcion.asp de la web del circuito y el «Pagar» de
    /// Camp_Parejas_Copa_Inscritos.asp): lo que hay que mandar a Redsys.
    /// </summary>
    public async Task<RespuestaAltaInscripcion> PagarPendienteAsync(int idTorneo, int id, CancellationToken ct)
    {
        if (idTorneo < 1 || id < 1 || await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t || !Visible(t))
        {
            return NoPendiente();
        }

        var deCopa = (await FederacionesCopaAsync(t, ct).ConfigureAwait(false)).Count > 0;
        if (!EsMenores(t.ModalidadTorneo) && !deCopa)
        {
            return NoPendiente();
        }

        var desgloses = await DesglosesAsync(idTorneo, ct).ConfigureAwait(false);
        if (Motivo(t, desgloses) is { } motivo)
        {
            return new(EstadoAltaInscripcion.NoDisponible, Mensaje: motivo switch
            {
                TorneoCancelado.Motivo => TorneoCancelado.SinInscripciones,
                "cerrada" => "La inscripción de este torneo está cerrada: ya no se puede pagar por la web. Ponte en contacto con la federación.",
                _ => "Ahora mismo no se puede pagar por la web. Ponte en contacto con la federación.",
            }, Motivo: motivo);
        }

        if ((await ParejasSinPagarAsync(idTorneo, deCopa, ct).ConfigureAwait(false)).FirstOrDefault(p => p.Id == id) is not { } pareja)
        {
            return NoPendiente();
        }

        var cuota = CuotaPendiente(desgloses, pareja);
        if (pareja.Llamar || cuota <= 0 || pareja.Jugadores.Count == 0)
        {
            return new(EstadoAltaInscripcion.NoDisponible, Mensaje: "Para pagar esta inscripción, llama a la federación.", Motivo: "llamar");
        }

        // En la Copa, el mismo pedido que con el enlace del email: por los dos caminos se paga una sola vez.
        if (await (deCopa ? copa!.PrepararPagoAsync(id, ct)
                : repositorio.PrepararPagoAsync(id, cuota, RandomNumberGenerator.GetInt32(1000, 10_000), ct)).ConfigureAwait(false) is not { } guardada)
        {
            return NoPendiente();
        }

        var importe = cuota * pareja.Jugadores.Count;
        var torneo = Texto.Limpio(t.Torneo) ?? "Torneo";
        return new(EstadoAltaInscripcion.Creada, new InscripcionParejaCreadaDto(
            id, idTorneo, torneo, NombreCategoria(Texto.Limpio(pareja.Categoria) ?? "", Clave(pareja.Genero)), pareja.Jugadores, importe,
            Pago(guardada, importe, $"{torneo}-{id.ToString(CultureInfo.InvariantCulture)}")));
    }

    private static RespuestaAltaInscripcion NoPendiente() =>
        new(EstadoAltaInscripcion.NoExiste, Mensaje: "Esa inscripción no está pendiente de pago.");

    private static string Clave(string? valor) => Texto.Requerido(valor).ToUpperInvariant();

    /// <summary>La cuota de cada uno en su categoría y género; 0 si el torneo no la tiene.</summary>
    private static decimal CuotaPendiente(IReadOnlyList<DesgloseAltaFila> desgloses, InscripcionPendienteFila p) =>
        Math.Max(desgloses.FirstOrDefault(d => Clave(d.Tipo) == Clave(p.Categoria) && Clave(d.Genero) == Clave(p.Genero))?.Cuota ?? 0, 0);

    /// <summary>
    /// Respuesta de Redsys (la notificación o la vuelta a la web): si la firma es la del comercio y el pago está autorizado
    /// por el importe que tocaba, da de alta la inscripción y, la primera vez, manda el resguardo con el código.
    /// </summary>
    public async Task<RespuestaPagoInscripcion> ConfirmarPagoAsync(ConfirmarPagoInscripcionDto? r, CancellationToken ct)
    {
        if (!pago.Configurado || r is null
            || FirmaRedsys.Verificar(pago.Clave, r.VersionFirma, r.Parametros, r.Firma) is not { } valores
            || !string.Equals(FirmaRedsys.Valor(valores, "Ds_MerchantCode")?.TrimStart('0'), pago.CodigoComercio!.Trim().TrimStart('0'), StringComparison.Ordinal))
        {
            return new(EstadoPagoInscripcion.FirmaIncorrecta);
        }

        if (!int.TryParse(FirmaRedsys.Valor(valores, "Ds_Order"), NumberStyles.None, CultureInfo.InvariantCulture, out var pedido)
            || await repositorio.PorPedidoAsync(pedido, ct).ConfigureAwait(false) is not { } insc)
        {
            return new(EstadoPagoInscripcion.NoExiste);
        }

        var importe = insc.Cuota is > 0 and var c ? c * insc.Jugadores.Count : (decimal?)null;
        var respuesta = FirmaRedsys.Valor(valores, "Ds_Response") ?? "";
        var pagada = insc.Pagada;
        if (!pagada)
        {
            var importeOk = importe is { } imp && long.TryParse(FirmaRedsys.Valor(valores, "Ds_Amount"), NumberStyles.None, CultureInfo.InvariantCulture, out var cent)
                && cent == Centimos(imp);
            if (FirmaRedsys.Autorizado(respuesta) && importeOk)
            {
                if (await repositorio.MarcarPagadaAsync(insc.Id, "0000", ct).ConfigureAwait(false))
                {
                    if (EsMenores(insc.Modalidad))
                    {
                        await repositorio.AnotarMenoresAsync(insc.Id, reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false);
                    }

                    await EnviarResguardoAsync(insc, importe, ct).ConfigureAwait(false);
                }

                pagada = true;
            }
            else
            {
                // Autorizado por otro importe: se anota aparte, para que no cuente como pagada (PagoTPV 0000).
                var anotar = FirmaRedsys.Autorizado(respuesta) ? "IMPORTE" : respuesta.Length is > 0 and <= 10 ? respuesta : "KO";
                await repositorio.AnotarRechazoAsync(insc.Id, anotar, ct).ConfigureAwait(false);
            }
        }

        var cobradaSinContar = !pagada && FirmaRedsys.Autorizado(respuesta);
        var porPagar = !pagada && !cobradaSinContar && await SigueSinPagarAsync(insc.IdTorneo, insc.Id, ct).ConfigureAwait(false);
        return new(EstadoPagoInscripcion.Valida, new PagoInscripcionParejaDto(
            insc.Id, insc.IdTorneo, Texto.Limpio(insc.Torneo) ?? "Torneo", pagada, pagada ? Texto.Limpio(insc.Codigo) : null, insc.Jugadores,
            Texto.Limpio(insc.Genero) is { } g ? NombreCategoria(Texto.Limpio(insc.Categoria) ?? Categoria, g.ToUpperInvariant()) : null,
            importe, Destinatarios(insc).Count > 0, cobradaSinContar, porPagar));
    }

    private static RespuestaAltaInscripcion Mal(string mensaje) => new(EstadoAltaInscripcion.DatosIncorrectos, Mensaje: mensaje);

    /// <summary>«Absoluta masculina», «Categoría +40 años femenina», «Alevín mixta» (la gestión guarda «ALEVIN»).</summary>
    internal static string NombreCategoria(string categoria, string genero) => ConsultarCompeticionTorneo.NombreCategoria(categoria.ToUpperInvariant() switch
    {
        "BENJAMIN" => "Benjamín",
        "ALEVIN" => "Alevín",
        "INFANTIL" => "Infantil",
        "CADETE" => "Cadete",
        "JUNIOR" => "Junior",
        _ => categoria,
    }, genero);

    private static bool Visible(TorneoAltaFila t) => Si(t.Visible);

    private static bool Si(string? valor) => string.Equals(Texto.Limpio(valor), "S", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Torneos que se inscribían en Camp_Parejas.asp, Camp_Parejas_Veteranos.asp y la web del circuito de menores: de la FEP (la pasarela de la web
    /// antigua solo confirmaba esos), por parejas absolutos (también los de silla, de Camp_Silla.asp), de veteranos o de menores, que no son de liga ni del circuito inclusivo.
    /// </summary>
    private static bool TipoAdmitido(int idFederacion, string? tipoTorneo, string? modalidad, string? circuito, string? liga) =>
        idFederacion == 0
        && string.Equals(Texto.Limpio(tipoTorneo), "PAREJAS", StringComparison.OrdinalIgnoreCase)
        && (string.Equals(Texto.Limpio(modalidad), "ABSOLUTO", StringComparison.OrdinalIgnoreCase) || PorEdad(modalidad))
        && !Si(liga)
        && Texto.Limpio(circuito)?.ToUpperInvariant() is not "INCLUSIVO";

    /// <summary>Circuito de silla de ruedas: se inscriben con la licencia de silla.</summary>
    private static bool EsSilla(string? circuito) => string.Equals(Texto.Limpio(circuito), "SILLA", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Liga por parejas de la FEP: no se inscribe por la web, ni aquí ni en la actual, cuyo formulario (Camp_Liga.asp) es el
    /// de una jornada de madres e hijas de 2022.
    /// </summary>
    private static bool EsLigaParejas(TorneoAltaFila t) =>
        t.IdFederacion == 0 && Si(t.Liga) && string.Equals(Texto.Limpio(t.TipoTorneo), "PAREJAS", StringComparison.OrdinalIgnoreCase);

    private static bool EsVeteranos(string? modalidad) => string.Equals(Texto.Limpio(modalidad), "VETERANOS", StringComparison.OrdinalIgnoreCase);

    private static bool EsMenores(string? modalidad) => string.Equals(Texto.Limpio(modalidad), "MENORES", StringComparison.OrdinalIgnoreCase);

    /// <summary>Si se elige la categoría de edad entre las visibles: veteranos y menores.</summary>
    private static bool PorEdad(string? modalidad) => EsVeteranos(modalidad) || EsMenores(modalidad);

    /// <summary>Inscripción sin jugador/a 2. En veteranos y menores siempre es de dos: su formulario no miraba <c>InscripcionSolo</c>.</summary>
    private static bool Individual(TorneoAltaFila t) => Si(t.InscripcionSolo) && !PorEdad(t.ModalidadTorneo);

    /// <summary>
    /// Si una fila del desglose, con su cuota, es de una categoría que se inscribe aquí: la absoluta o, en veteranos y menores,
    /// cualquiera (la ficha solo trae las visibles). Con 0 € vale: no se
    /// paga. Sin escribir (<c>null</c>), solo en silla, donde nunca se paga aquí.
    /// </summary>
    public static bool ConCuota(string? modalidad, string? tipo, decimal? cuota, string? circuito = null) =>
        (cuota is >= 0 || EsSilla(circuito)) && (PorEdad(modalidad) ? Texto.Limpio(tipo) is not null : Texto.Limpio(tipo)?.ToUpperInvariant() == Categoria);

    /// <summary>Las filas del desglose en las que se puede inscribir: la absoluta o, en veteranos y menores, las categorías visibles.</summary>
    private static IReadOnlyList<DesgloseAltaFila> Admitidos(TorneoAltaFila t, IReadOnlyList<DesgloseAltaFila> desgloses) =>
        PorEdad(t.ModalidadTorneo)
            ? [.. desgloses.Where(d => Si(d.Visible) && Texto.Limpio(d.Tipo) is not null)]
            : [.. desgloses.Where(d => Texto.Limpio(d.Tipo)?.ToUpperInvariant() == Categoria)];

    /// <summary>Por qué no se puede inscribir ahora (<c>null</c> si se puede).</summary>
    private string? Motivo(TorneoAltaFila t, IReadOnlyList<DesgloseAltaFila> desgloses) =>
        TorneoCancelado.Es(t.Torneo) ? TorneoCancelado.Motivo
        : EsLigaParejas(t) ? t.FinInscripcion is { } cierre && reloj.AhoraMadrid.DateTime < cierre ? "liga" : "cerrada"
        : !TipoAdmitido(t.IdFederacion, t.TipoTorneo, t.ModalidadTorneo, t.Circuito, t.Liga)
            || !Admitidos(t, desgloses).Any(d => d.Cuota is >= 0 || EsSilla(t.Circuito)) ? "web-actual"
        : t.FinInscripcion is not { } fin || reloj.AhoraMadrid.DateTime >= fin ? "cerrada"
        : EsSilla(t.Circuito) || !Admitidos(t, desgloses).Any(d => d.Cuota is > 0) ? pago.ConWeb ? null : "sin-pago"   // sin pasarela: solo hace falta la dirección de la web, para el resguardo
        : !pago.Configurado ? "sin-pago"
        : null;

    private async Task<IReadOnlyList<DesgloseAltaFila>> DesglosesAsync(int idTorneo, CancellationToken ct) =>
        await repositorio.DesglosesAsync(idTorneo, ct).ConfigureAwait(false);

    private static decimal Cuota(IReadOnlyList<DesgloseAltaFila> desgloses, string genero) =>
        Math.Max(desgloses.FirstOrDefault(d => Texto.Limpio(d.Tipo)?.ToUpperInvariant() == Categoria
            && Texto.Limpio(d.Genero)?.ToUpperInvariant() == genero)?.Cuota ?? 0, 0);

    private static int MaxObservaciones(TorneoAltaFila t) =>
        !Si(t.ObsInscripcion) ? 0 : t.NumCaracteresObs is > 0 and <= 2000 and var n ? n : ObservacionesPorDefecto;

    private string? Html(string? valor) => html.Sanear(valor) is { } h && Texto.Limpio(System.Text.RegularExpressions.Regex.Replace(h, "<[^>]*>|&nbsp;", " ")) is not null ? h : null;

    /// <summary>
    /// Que la licencia exista y sea de quien dice (DNI y fecha de nacimiento de la ficha), como el ASP. En menores, solo la
    /// fecha de nacimiento.
    /// </summary>
    private static string? Identidad(JugadorAltaFila? f, JugadorAltaDto j, int anio, bool menores, bool silla)
    {
        if (f is null)
        {
            return string.Create(CultureInfo.InvariantCulture, $"no encontramos su licencia de {(silla ? "silla" : "jugador/a")} de {anio} en la FEP. Comprueba el número y que esté renovada para ese año. Si no, ponte en contacto con la FEP o con tu federación autonómica.");
        }

        var dni = Dni(f.Dni);
        if (f.FechaNac is null || (!menores && dni is not { Length: > 0 }))
        {
            return $"en la FEP no tenemos {(menores ? "" : "su DNI o ")}su fecha de nacimiento y sin eso no se puede hacer la inscripción. Pide a la FEP que lo añada y después vuelve a mandar este formulario, antes del cierre de la inscripción.";
        }

        if (DateOnly.FromDateTime(f.FechaNac.Value) != j.FechaNacimiento)
        {
            return "la fecha de nacimiento no coincide con la de su ficha en la FEP.";
        }

        if (!menores && !Texto.MismoDni(f.Dni, j.Dni))
        {
            return "el DNI no coincide con el de su ficha en la FEP.";
        }

        return string.Equals(Texto.Limpio(f.Tramitado), "N", StringComparison.OrdinalIgnoreCase)
            ? string.Create(CultureInfo.InvariantCulture, $"tenemos una incidencia en la renovación de su licencia de {anio}. Ponte en contacto con tu federación autonómica.")
            : null;
    }

    private const string YaInscrito = "ya está inscrito/a en este torneo.";

    /// <summary>Cómo se quita la inscripción anterior: con su código desde los inscritos de la ficha o, donde no hay código, llamando.</summary>
    private static string ComoEliminar(bool sinCodigo) => sinCodigo
        ? "Si es por un cambio de pareja, llama antes a la FEP (91 510 34 00) para que elimine la inscripción anterior y después haced la nueva."
        : "Si es por un cambio de pareja, elimina antes la inscripción anterior: en los inscritos de la ficha del torneo, pulsa «Eliminar o modificar» junto a esa pareja y escribe el código que llegó por email con el resguardo. Después, haced la nueva.";

    /// <summary>Restricciones del torneo, ya inscrito, como el ASP, e inhabilitación nacional.</summary>
    private async Task<string?> Restricciones(int idTorneo, JugadorAltaFila f, string genero, DesgloseAltaFila d, bool menores, bool silla, CancellationToken ct)
    {
        var anio = f.FechaNac!.Value.Year;
        if ((d.AnoMin is > 0 and var min && anio < min) || (d.AnoMax is > 0 and var max && anio > max))
        {
            return "su año de nacimiento no está entre los que admite la categoría.";
        }

        // Menores: con DosCategorias «N» no puede estar en ninguna otra del torneo; si no, solo se mira la misma. Silla: en
        // ninguna (el ASP miraba el género de la pareja pero guardaba «X», y la misma pareja podía entrar dos veces).
        var ya = silla ? await repositorio.YaInscritoMenoresAsync(idTorneo, f.Licencia, null, ct).ConfigureAwait(false)
            : menores
            ? await repositorio.YaInscritoMenoresAsync(idTorneo, f.Licencia, No(d.DosCategorias) ? null : Texto.Limpio(d.Tipo), ct).ConfigureAwait(false)
            : await repositorio.YaInscritoAsync(idTorneo, f.Licencia, genero, ct).ConfigureAwait(false);
        if (ya)
        {
            return YaInscrito;
        }

        if (await repositorio.SancionadoAsync(f.Licencia, ct, silla).ConfigureAwait(false))
        {
            return "tiene una incidencia en un torneo anterior. Ponte en contacto con tu federación para aclararlo.";
        }

        if (menores && No(f.Espanol) && No(f.AutorizadoFep))
        {
            return "no tiene nacionalidad española y le falta la autorización de la FEP. Ponte en contacto con la FEP para solucionarlo.";
        }

        // Extranjero/a es quien tiene las tres en «N», como el ASP: con la ficha en blanco no se sabe y no se rechaza.
        if ((No(d.Comunitarios) && Si(f.Comunitario)) || (No(d.Residentes) && Si(f.Residente))
            || (No(d.Extranjeros) && No(f.Espanol) && No(f.Comunitario) && No(f.Residente)))
        {
            return "no cumple las restricciones de nacionalidad del torneo. Ponte en contacto con tu federación para aclararlo.";
        }

        return d.ResidenciaAutonomia is > 0 and var ra && f.Comunidad != ra
            ? $"su comunidad autónoma de residencia no es la {QueAdmite}{Cual(d.ResidenciaAutonomiaNombre)}."
            : ZonaDelClubOProvincia(f, d);

        static bool No(string? v) => string.Equals(Texto.Limpio(v), "N", StringComparison.OrdinalIgnoreCase);
    }

    private const string QueAdmite = "que admite el torneo";

    /// <summary>Qué hacer si la comunidad, la provincia o el club de la ficha están mal.</summary>
    internal const string ComoCorregirZona = "Si ese dato no es correcto, pide a la federación autonómica que lo corrija y después vuelve a mandar este formulario, antes del cierre de la inscripción.";

    /// <summary>« (Madrid)»: qué comunidad o provincia se admite.</summary>
    private static string Cual(string? nombre) => Texto.Limpio(nombre) is { } n ? $" ({n})" : "";

    /// <summary>Comunidad y provincia del club de la licencia y provincia de residencia (también en los torneos inclusivos).</summary>
    internal static string? ZonaDelClubOProvincia(JugadorAltaFila f, DesgloseAltaFila d)
    {
        var sinClub = Texto.Limpio(f.ClubLicencia) is null;
        return d.ClubAutonomia is > 0 and var ca && (sinClub || f.ClubComunidad != ca)
                ? $"el club de su licencia no es de la comunidad autónoma {QueAdmite}{Cual(d.ClubAutonomiaNombre)}."
            : d.ResidenciaProvincia is > 0 and var rp && f.Provincia != rp
                ? $"su provincia de residencia no es la {QueAdmite}{Cual(d.ResidenciaProvinciaNombre)}."
            : d.ClubProvincia is > 0 and var cp && (sinClub || f.ClubProvincia != cp)
                ? $"el club de su licencia no es de la provincia {QueAdmite}{Cual(d.ClubProvinciaNombre)}."
            : null;
    }

    /// <summary>Formulario de Redsys del pedido, como Camp_Parejas_TPV.asp (tarjeta, euros, vuelta a la web nueva).</summary>
    private PagoRedsysDto Pago(InscripcionGuardada g, decimal importe, string concepto)
    {
        var pedido = g.Pedido.ToString("D4", CultureInfo.InvariantCulture);
        var web = pago.UrlWeb!.EndsWith('/') ? pago.UrlWeb : pago.UrlWeb + "/";
        var vuelta = web + "inscripcion-pago";
        var parametros = FirmaRedsys.Parametros(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["DS_MERCHANT_AMOUNT"] = Centimos(importe).ToString(CultureInfo.InvariantCulture),
            ["DS_MERCHANT_ORDER"] = pedido,
            ["DS_MERCHANT_MERCHANTCODE"] = pago.CodigoComercio!.Trim(),
            ["DS_MERCHANT_CURRENCY"] = "978",
            ["DS_MERCHANT_TRANSACTIONTYPE"] = "0",
            ["DS_MERCHANT_TERMINAL"] = pago.Terminal.Trim(),
            ["DS_MERCHANT_MERCHANTURL"] = pago.UrlNotificacion!,
            ["DS_MERCHANT_URLOK"] = vuelta,
            ["DS_MERCHANT_URLKO"] = vuelta,
            ["DS_MERCHANT_PRODUCTDESCRIPTION"] = concepto.Length > 125 ? concepto[..125] : concepto,
            ["DS_MERCHANT_PAYMETHODS"] = "C",
        });
        return new(pago.UrlRedsys, FirmaRedsys.Version, parametros, FirmaRedsys.Firmar(pago.Clave!, pedido, parametros));
    }

    private static long Centimos(decimal euros) => (long)Math.Round(euros * 100, MidpointRounding.AwayFromZero);

    /// <summary>Los emails a los que va el resguardo: puede no haber ninguno.</summary>
    private static List<string> Destinatarios(InscripcionPagoFila insc) => EmailsValidos(insc.Emails);

    /// <summary>Los que se pueden usar, sin repetir (los dos de la pareja pueden haber puesto el mismo).</summary>
    internal static List<string> EmailsValidos(IEnumerable<string> emails) =>
        [.. emails.Select(e => Campo(e, 150)).OfType<string>().Where(EmailValido).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>El resguardo; <c>false</c> si no se ha podido mandar. El código solo va en los torneos que se pagan: en silla y en los de 0 €, para eliminarla se llama a la FEP.</summary>
    private async Task<bool> EnviarResguardoAsync(InscripcionPagoFila insc, decimal? importe, CancellationToken ct, bool conCodigo = true)
    {
        var emails = Destinatarios(insc);
        if (emails.Count == 0 || !correo.Configurado)
        {
            return false;
        }

        var inv = CultureInfo.InvariantCulture;
        var torneo = Texto.Limpio(insc.Torneo) ?? "el torneo";
        var web = pago.UrlWeb!.EndsWith('/') ? pago.UrlWeb : pago.UrlWeb + "/";
        var t = new StringBuilder()
            .AppendLine(inv, $"Inscripción en el torneo {torneo}")
            .AppendLine();
        if (conCodigo)
        {
            t.AppendLine(inv, $"Código de inscripción de la pareja: {Texto.Limpio(insc.Codigo)}").AppendLine();
        }

        t.AppendLine(inv, $"Jugadores/as: {string.Join(" y ", insc.Jugadores)}");
        if (Texto.Limpio(insc.Genero) is { } g)
        {
            t.AppendLine(inv, $"Categoría: {NombreCategoria(Texto.Limpio(insc.Categoria) ?? Categoria, g.ToUpperInvariant())}");
        }

        if (importe is { } imp)
        {
            t.AppendLine(inv, $"Importe pagado: {imp.ToString("0.00", Es)} €");
        }

        t.AppendLine();
        if (conCodigo)
        {
            t.AppendLine("Guarda este código. Hasta el cierre de la inscripción puedes eliminar la inscripción con él (por un cambio de pareja")
            .AppendLine("o una lesión) y volver a inscribiros:")
            .AppendLine(inv, $"{web}eliminar-inscripcion?pareja={insc.Id.ToString(inv)}");
        }
        else
        {
            t.AppendLine("Para eliminar o cambiar la inscripción (por un cambio de pareja o una lesión), llama a la federación: 91 510 34 00.");
        }

        t.AppendLine()
            .AppendLine(EsMenores(insc.Modalidad)
                ? "Tras el cierre de la inscripción, el padre, la madre o el tutor/a legal de cada menor tiene que firmar sus autorizaciones desde la ficha del torneo."
                : "Tras el cierre de la inscripción, cada jugador/a tiene que firmar sus autorizaciones desde la ficha del torneo, con su número de licencia y su clave personal.");
        return await correo.EnviarAsync(new CorreoSaliente(emails[0], null, $"Resguardo inscripción Torneo {torneo}", t.ToString(),
            emails.Count > 1 ? emails[1] : null), ct).ConfigureAwait(false);
    }

    private static string NombreCompleto(JugadorAltaFila f) =>
        string.Join(' ', new[] { f.Nombre, f.Apellido1, f.Apellido2 }.Select(Texto.Limpio).OfType<string>());

    /// <summary>DNI/NIE sin espacios, guiones ni puntos, en mayúsculas.</summary>
    private static string? Dni(string? valor) =>
        Texto.Limpio(valor) is { } v ? new string(v.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant() : null;

    private static string? Campo(string? valor, int maximo) =>
        Texto.Limpio(valor) is { } v ? (v.Length > maximo ? v[..maximo] : v).Replace('\r', ' ').Replace('\n', ' ') : null;

    private static bool EmailValido(string email) =>
        email.Length <= 150 && MailAddress.TryCreate(email, out var m) && m.Address == email && email.Contains('.', StringComparison.Ordinal);
}
