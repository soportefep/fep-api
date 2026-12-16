using System.Globalization;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using FEP.Contracts.Licencias;

namespace FEP.Application.Licencias;

/// <summary>La última licencia de jugador de una ficha (<c>SFEP_Licencia</c> tipo J, año ≤ el actual) y su federación.</summary>
public sealed record LicenciaJugadorFila(
    int IdFicha, int Licencia, string? Nombre, string? Apellido1, string? Apellido2, string? Email, DateTime? FechaNac,
    string? Espanol, string? Anio, int? Federacion, string? NombreFederacion, string? GestInd, string? Tramitado, string? Estado);

/// <summary>Tarifa encontrada (<c>SFEP_TarifasLicencia</c>).</summary>
public sealed record TarifaEncontrada(string? Texto, decimal Precio);

/// <summary>Renovación de la licencia de jugador que se guarda (pendiente de pago).</summary>
public sealed record RenovacionJugador(int IdFicha, int Licencia, string Anio, decimal Precio, string Categoria, string FormaPago, int Federacion);

/// <summary>Licencia (de jugador o de silla) con ese pedido de Redsys (<c>SFEP_Licencia.OrderPasarela</c>).</summary>
public sealed record PedidoLicenciaFila(
    int IdFicha, int Licencia, string Tipo, string Anio, decimal? Precio, string? CodigoPasarela, string? Estado, string? Nombre,
    string? Email, string? Espanol);

/// <summary>Lo que se cuenta a la FEP de una licencia de jugador: <see cref="EsAlta"/> si es su primera licencia de jugador.</summary>
public sealed record DatosAvisoLicencia(
    bool EsAlta, string? Dni, DateTime? FechaNac, string? Telefono, string? Club, string? Categoria, string? Tutor);

/// <summary>Lectura y escritura de las licencias que se piden y pagan en la web (todo con parámetros).</summary>
public interface IAltaLicenciasRepository
{
    /// <summary>La última licencia de jugador (año ≤ <paramref name="anio"/>) de esa licencia, o <c>null</c>.</summary>
    Task<LicenciaJugadorFila?> LicenciaJugadorAsync(int licencia, string anio, CancellationToken ct);

    /// <summary>Si la clave personal de esa licencia de jugador es esa (se compara en la BD).</summary>
    Task<bool> ClaveCorrectaAsync(int licencia, string clave, CancellationToken ct);

    /// <summary>
    /// Tarifa de la federación y el tipo para ese año de nacimiento en esa temporada, o <c>null</c>: nunca la de otra, para no
    /// cobrar un precio que no es.
    /// </summary>
    Task<TarifaEncontrada?> TarifaAsync(int federacion, string tipo, int anioNacimiento, string anio, CancellationToken ct);

    /// <summary>
    /// Guarda la licencia de jugador del año (nueva o la que ya había, pendiente), con un pedido nuevo si es con tarjeta, y el
    /// justificante con transferencia. Devuelve el pedido (0 con transferencia).
    /// </summary>
    Task<int> RenovarJugadorAsync(RenovacionJugador r, Func<Task<string>>? guardarJustificante, CancellationToken ct);

    /// <summary>Tarifas de jugador de la federación en esa temporada (vacío si aún no están cargadas).</summary>
    Task<IReadOnlyList<TarifaLicenciaFila>> TarifasJugadorAsync(int federacion, string anio, CancellationToken ct);

    /// <summary>Clubes renovados de la comunidad que no están de baja, sin los «independiente».</summary>
    Task<IReadOnlyList<ClubAltaFila>> ClubesAsync(int comunidad, CancellationToken ct);

    /// <summary>Fichas con ese DNI (si lo hay) o con ese nombre, apellidos y fecha de nacimiento.</summary>
    Task<IReadOnlyList<FichaAltaFila>> FichasAltaAsync(string dni, string nombre, string apellido1, string apellido2, DateOnly fechaNacimiento, CancellationToken ct);

    /// <summary>Todas las licencias de jugador de una ficha.</summary>
    Task<IReadOnlyList<LicenciaFichaFila>> LicenciasFichaAsync(int idFicha, CancellationToken ct);

    /// <summary>
    /// Guarda la ficha (si ya existe, solo rellena el email y el móvil que estén vacíos) y la licencia pendiente, con un pedido
    /// nuevo si es con tarjeta o el justificante con transferencia. <c>null</c> si otra petición ya la ha dado de alta.
    /// </summary>
    Task<(int Licencia, int Pedido)?> GuardarAltaAsync(NuevaLicenciaJugador n, Func<int, Task<string>>? guardarJustificante, CancellationToken ct);

    /// <summary>La licencia con ese pedido, o <c>null</c>.</summary>
    Task<PedidoLicenciaFila?> PorPedidoAsync(int pedido, CancellationToken ct);

    /// <summary>
    /// Da la licencia por pagada (Estado PA, CodigoPasarela 0000); a los no españoles los marca para revisar. <c>false</c> si ya
    /// constaba (Redsys avisa a la vez por la notificación y por la vuelta a la web).
    /// </summary>
    Task<bool> MarcarPagadoAsync(PedidoLicenciaFila p, int pedido, CancellationToken ct);

    /// <summary>Lo que se cuenta a la FEP de esa licencia de jugador, o <c>null</c>.</summary>
    Task<DatosAvisoLicencia?> DatosAvisoAsync(PedidoLicenciaFila p, CancellationToken ct);

    /// <summary>Anota el código de Redsys de un pago no autorizado (sin cambiar el estado).</summary>
    Task AnotarRechazoAsync(PedidoLicenciaFila p, int pedido, string codigo, CancellationToken ct);

    /// <summary>Clubes de la comunidad que no están de baja, sin los «independiente», y si están al día en la temporada.</summary>
    Task<IReadOnlyList<ClubAfiliadoFila>> ClubesAfiliablesAsync(int comunidad, string anio, CancellationToken ct);

    /// <summary>Deja la cuota del club pendiente de pago y devuelve el pedido, o <c>null</c> si ya está al día.</summary>
    Task<int?> RenovarClubAsync(string idClub, string anio, decimal importe, string contacto, CancellationToken ct);

    /// <summary>Da de alta el club con su cuota pendiente, salvo que ya conste uno con ese CIF o ese nombre.</summary>
    Task<(ResultadoAltaClub Resultado, string IdClub, int Pedido)> GuardarClubAsync(NuevoClub n, string anio, decimal importe, string contacto, CancellationToken ct);

    /// <summary>El alta o la renovación de club con ese pedido, o <c>null</c>.</summary>
    Task<PedidoClubFila?> PedidoClubAsync(int pedido, CancellationToken ct);

    /// <summary>Anota el pago y deja la cuota en <c>PA</c>.</summary>
    Task<MarcaPagoClub> MarcarClubPagadoAsync(PedidoClubFila p, int pedido, CancellationToken ct);

    /// <summary>Anota el código de Redsys de un pago no autorizado.</summary>
    Task AnotarRechazoClubAsync(PedidoClubFila p, int pedido, string codigo, CancellationToken ct);
}

/// <summary>Dónde se guardan los justificantes de las licencias: los adjuntos de la ficha en la gestión (Gestion\Adjuntos).</summary>
public interface IDocumentosLicencias
{
    /// <summary>Guarda el documento con ese nombre.</summary>
    Task GuardarAsync(string nombre, byte[] contenido, CancellationToken ct);
}

/// <summary>Opciones de las licencias que se piden en la web (sección <c>AltaLicencias</c>).</summary>
public sealed class OpcionesAltaLicencias
{
    public const string Seccion = "AltaLicencias";

    /// <summary>URL de notificación de Redsys de las licencias.</summary>
    public string UrlNotificacion { get; set; } = "https://api.padelfederacion.es/api/v1/licencias/pagos/notificacion";

    /// <summary>Temporada que se renueva; sin ella, el año en curso (como el ASP).</summary>
    public int? Temporada { get; set; }

    /// <summary>Cuenta de la FEP para la transferencia.</summary>
    public string? Cuenta { get; set; }

    /// <summary>
    /// Carpeta Gestion\Adjuntos de la web, donde la ficha de la gestión busca los adjuntos (<c>AltaLicencias__CarpetaDocumentos</c>).
    /// Vacía: no se ofrece la transferencia.
    /// </summary>
    public string? CarpetaDocumentos { get; set; }

    /// <summary>Única federación cuyas licencias lleva la FEP (19, La Rioja); las demás las tramita cada federación autonómica.</summary>
    public int FederacionGestionada { get; set; } = 19;

    /// <summary>Comunidad autónoma de esa federación (13, La Rioja): de ahí salen los clubes del alta.</summary>
    public int ComunidadGestionada { get; set; } = 13;

    /// <summary>Su provincia (26, La Rioja), que también es el principio de su código postal.</summary>
    public int ProvinciaGestionada { get; set; } = 26;

    /// <summary>
    /// Las tarifas de la temporada se enseñan y se cobran en cuanto están cargadas. Con <c>false</c> no se enseñan precios ni se
    /// puede pedir ni pagar ninguna licencia, aunque lo estén.
    /// </summary>
    public bool TarifasOficiales { get; set; } = true;

    /// <summary>Euros por el alta o la renovación anual de un club de La Rioja. Con 0 no se pueden pedir.</summary>
    public decimal PrecioClub { get; set; } = 100m;

    /// <summary>Email que recibe el aviso de cada alta y renovación de La Rioja. Vacío, no se avisa.</summary>
    public string? EmailAvisos { get; set; } = "info@padelfederacion.es";

    /// <summary>Comprueba los datos sin guardar ni cobrar nada: solo para probar los formularios en un equipo de desarrollo.</summary>
    public bool Simulacro { get; set; }

    /// <summary>Primer día en que la FEP tramita esas licencias.</summary>
    public DateOnly GestionDesde { get; set; } = new(2027, 1, 1);
}

/// <summary>Cómo ha ido una petición de licencia.</summary>
public enum EstadoAltaLicencia
{
    Hecha,
    NoExiste,
    ClaveIncorrecta,
    NoRenovable,
    DatosIncorrectos,
    NoDisponible,
}

public sealed record RespuestaAltaLicencia(EstadoAltaLicencia Estado, LicenciaPedidaDto? Valor = null, string? Mensaje = null);

public sealed record RespuestaLicenciaRenovable(EstadoAltaLicencia Estado, LicenciaRenovableDto? Valor = null, string? Mensaje = null);

public sealed record RespuestaPagoLicencia(EstadoPagoInscripcion Estado, PagoLicenciaHechoDto? Valor = null);

/// <summary>
/// Alta (AltaLicenciaJugador.cs) y renovación de la licencia de jugador pagadas en la web. La renovación, con la clave personal (antes Licencias_TuLicencia.asp → Licencias_TuLicenciaOk.asp →
/// Licencias_RenovarJugador.asp, con Elavon). Las altas y renovaciones las hacen las federaciones autonómicas, y las de silla
/// también: no se piden aquí. La FEP solo lleva las de jugador de La Rioja, desde
/// <see cref="OpcionesAltaLicencias.GestionDesde"/>. De silla solo se confirman los pagos que ya estuvieran iniciados. El
/// pago con tarjeta va por Redsys con el contador de pedidos de la FEP; la notificación se acepta solo con la firma del comercio.
/// </summary>
public sealed partial class AltaLicencias(
    IAltaLicenciasRepository repositorio, IDocumentosLicencias documentos, IEnvioCorreo correo, OpcionesPagoInscripcion pago,
    OpcionesAltaLicencias opciones, IReloj reloj)
{
    public const string Jugador = "jugador";
    public const string Silla = "silla";
    public const int MaximoJustificante = 5 * 1024 * 1024;
    private const string Pagado = "0000";

    private bool ConTarjeta => opciones.Simulacro || pago.Configurado && Uri.TryCreate(opciones.UrlNotificacion, UriKind.Absolute, out _);

    /// <summary>
    /// Sin una cuenta no hay dónde hacer la transferencia, y sin la carpeta de la gestión el justificante no se podría abrir
    /// desde la ficha: si falta alguna en la configuración, no se ofrece.
    /// </summary>
    private bool ConTransferencia => Texto.Limpio(opciones.Cuenta) is not null && Texto.Limpio(opciones.CarpetaDocumentos) is not null;

    /// <summary>
    /// Nombre del justificante, con una parte aleatoria: la carpeta de la gestión se ve desde internet y el nombre no se tiene
    /// que poder adivinar con el número de licencia.
    /// </summary>
    private string NombreJustificante(int licencia, string? extension) => string.Create(CultureInfo.InvariantCulture,
        $"licencia-{licencia}-{Anio}-justificante-{System.Security.Cryptography.RandomNumberGenerator.GetHexString(24, lowercase: true)}.{extension}");

    /// <summary>
    /// Tarifas de La Rioja en la temporada; vacío si todavía no hay precio oficial. Sin ellas no se cobra nada (en simulacro se
    /// puede ver el formulario, sin precio).
    /// </summary>
    private async Task<IReadOnlyList<TarifaLicenciaFila>> TarifasOficialesAsync(CancellationToken ct) => !opciones.TarifasOficiales ? []
        : [.. (await repositorio.TarifasJugadorAsync(opciones.FederacionGestionada, Anio, ct).ConfigureAwait(false)).Where(t => t.Precio is > 0)];

    private string AvisoPrecio => $"El precio oficial de la licencia de {Anio} todavía no está publicado. En cuanto lo esté, podrás pedirla aquí.";

    private static RespuestaAltaLicencia Simulacro =>
        new(EstadoAltaLicencia.NoDisponible, Mensaje: "Modo de prueba: los datos son correctos, pero no se ha guardado ni cobrado nada.");

    /// <summary>Temporada que se renueva.</summary>
    public int Temporada => opciones.Temporada is > 2000 and var t ? t : reloj.HoyMadrid.Year;

    private string Anio => Temporada.ToString(CultureInfo.InvariantCulture);

    /// <summary>Si la FEP ya tramita las licencias de La Rioja.</summary>
    private bool GestionAbierta => reloj.HoyMadrid >= opciones.GestionDesde;

    private string AvisoFederacion(bool gestionada) => gestionada
        ? string.Create(CultureInfo.GetCultureInfo("es-ES"), $"La FEP tramitará las licencias de La Rioja a partir del {opciones.GestionDesde:d 'de' MMMM 'de' yyyy}.")
        : "Las altas y renovaciones las tramita tu federación autonómica: ponte en contacto con ella.";

    /// <summary>La licencia de jugador y si se puede renovar, con la clave personal.</summary>
    public async Task<RespuestaLicenciaRenovable> ConsultarAsync(AccesoLicenciaDto? a, CancellationToken ct)
    {
        var (estado, l, mensaje) = await AccederAsync(a, ct).ConfigureAwait(false);
        if (l is null)
        {
            return new(estado, Mensaje: mensaje);
        }

        var (situacion, tarifa) = await SituacionAsync(l, ct).ConfigureAwait(false);
        return new(EstadoAltaLicencia.Hecha, new LicenciaRenovableDto(
            l.Licencia, NombreDe(l.Nombre, l.Apellido1, l.Apellido2), Temporada, Entero(l.Anio), Texto.Limpio(l.NombreFederacion),
            Texto.Limpio(tarifa?.Texto), tarifa?.Precio, situacion, ConTarjeta, (ConTransferencia ? Texto.Limpio(opciones.Cuenta) : null),
            situacion == "federacion" ? AvisoFederacion(l.Federacion == opciones.FederacionGestionada)
                : situacion == "precio-pendiente" ? AvisoPrecio : null));
    }

    /// <summary>Renueva la licencia de jugador: con tarjeta devuelve el formulario de Redsys; con transferencia guarda el justificante.</summary>
    public async Task<RespuestaAltaLicencia> RenovarAsync(RenovarLicenciaDto? d, byte[]? justificante, CancellationToken ct)
    {
        var (estado, l, mensaje) = await AccederAsync(d is null ? null : new AccesoLicenciaDto(d.Licencia, d.Clave), ct).ConfigureAwait(false);
        if (l is null)
        {
            return new(estado, Mensaje: mensaje);
        }

        var (situacion, tarifa) = await SituacionAsync(l, ct).ConfigureAwait(false);
        switch (situacion)
        {
            case "renovada":
                return new(EstadoAltaLicencia.NoRenovable, Mensaje: $"Tu licencia de {Anio} ya está renovada.");
            case "federacion":
                return new(EstadoAltaLicencia.NoRenovable, Mensaje: AvisoFederacion(l.Federacion == opciones.FederacionGestionada));
            case "sin-tarifa":
                return new(EstadoAltaLicencia.NoRenovable, Mensaje: "No hay tarifa de licencia para tu edad en tu federación. Escribe a la FEP.");
            case "precio-pendiente":
                return new(EstadoAltaLicencia.NoDisponible, Mensaje: AvisoPrecio);
        }

        var fp = Texto.Limpio(d!.FormaPago)?.ToUpperInvariant();
        if (ErrorPago(fp, justificante, out var extension) is { } errorPago)
        {
            return errorPago;
        }

        if (opciones.Simulacro)
        {
            return Simulacro;
        }

        var precio = tarifa!.Precio;
        var r = new RenovacionJugador(l.IdFicha, l.Licencia, Anio, precio, Corto(Texto.Limpio(tarifa.Texto) ?? "", 50), fp!, l.Federacion ?? 0);
        Func<Task<string>>? guardar = null;
        if (fp == "T")
        {
            var archivo = NombreJustificante(l.Licencia, extension);
            guardar = async () =>
            {
                await documentos.GuardarAsync(archivo, justificante!, ct).ConfigureAwait(false);
                return archivo;
            };
        }

        var pedido = await repositorio.RenovarJugadorAsync(r, guardar, ct).ConfigureAwait(false);
        var nombre = NombreDe(l.Nombre, l.Apellido1, l.Apellido2);
        if (fp == "T")
        {
            // Con tarjeta se avisa cuando el pago está confirmado.
            await AvisarAsync(l.Licencia, Anio, nombre, l.Email, precio, fp,
                new DatosAvisoLicencia(false, null, l.FechaNac, null, null, r.Categoria, null), ct).ConfigureAwait(false);
        }

        var concepto = Corto($"Licencia de jugador {Anio} · {l.Licencia.ToString(CultureInfo.InvariantCulture)}", 125);
        return new(EstadoAltaLicencia.Hecha, new LicenciaPedidaDto(
            Jugador, l.Licencia, Temporada, nombre, concepto, precio, fp!, fp == "P" ? Formulario(pedido, precio, concepto) : null));
    }

    /// <summary>Por qué no vale la forma de pago o su justificante; <c>null</c> si vale.</summary>
    private RespuestaAltaLicencia? ErrorPago(string? fp, byte[]? justificante, out string? extension)
    {
        extension = null;
        if (fp is not ("P" or "T"))
        {
            return Mal("Elige cómo pagar.");
        }

        if (fp == "P")
        {
            return ConTarjeta ? null : new(EstadoAltaLicencia.NoDisponible, Mensaje: "Ahora mismo no se puede pagar con tarjeta.");
        }

        if (!ConTransferencia)
        {
            return new(EstadoAltaLicencia.NoDisponible, Mensaje: "Ahora mismo no se puede pagar por transferencia.");
        }

        if (justificante is not { Length: > 0 })
        {
            return Mal("Adjunta el justificante de la transferencia (PDF, JPG o PNG).");
        }

        if (justificante.Length > MaximoJustificante)
        {
            return Mal($"El justificante no puede pasar de {MaximoJustificante / 1024 / 1024} MB.");
        }

        extension = InscripcionEmpresa.ExtensionJustificante(justificante);
        return extension is null ? Mal("El justificante tiene que ser un PDF, JPG o PNG.") : null;
    }

    /// <summary>
    /// Respuesta de Redsys (la notificación o la vuelta a la web): si la firma es la del comercio y el pago está autorizado por
    /// el importe de la licencia, la da por pagada. Se puede repetir.
    /// </summary>
    public async Task<RespuestaPagoLicencia> ConfirmarPagoAsync(ConfirmarPagoInscripcionDto? r, CancellationToken ct)
    {
        if (!pago.Configurado || r is null
            || FirmaRedsys.Verificar(pago.Clave, r.VersionFirma, r.Parametros, r.Firma) is not { } valores
            || !string.Equals(FirmaRedsys.Valor(valores, "Ds_MerchantCode")?.TrimStart('0'), pago.CodigoComercio!.Trim().TrimStart('0'), StringComparison.Ordinal))
        {
            return new(EstadoPagoInscripcion.FirmaIncorrecta);
        }

        if (!int.TryParse(FirmaRedsys.Valor(valores, "Ds_Order"), NumberStyles.None, CultureInfo.InvariantCulture, out var pedido) || pedido <= 0)
        {
            return new(EstadoPagoInscripcion.NoExiste);
        }

        if (await repositorio.PorPedidoAsync(pedido, ct).ConfigureAwait(false) is not { } p)
        {
            return await ConfirmarPagoClubAsync(
                pedido, FirmaRedsys.Valor(valores, "Ds_Response") ?? "", FirmaRedsys.Valor(valores, "Ds_Amount"), ct).ConfigureAwait(false)
                ?? new(EstadoPagoInscripcion.NoExiste);
        }

        var pagado = string.Equals(Texto.Limpio(p.CodigoPasarela), Pagado, StringComparison.Ordinal)
            || Texto.Limpio(p.Estado)?.ToUpperInvariant() is "PA" or "RE";
        if (!pagado)
        {
            var respuesta = FirmaRedsys.Valor(valores, "Ds_Response") ?? "";
            var importeOk = p.Precio is > 0 and var imp
                && long.TryParse(FirmaRedsys.Valor(valores, "Ds_Amount"), NumberStyles.None, CultureInfo.InvariantCulture, out var cent)
                && cent == Centimos(imp);
            if (FirmaRedsys.Autorizado(respuesta) && importeOk)
            {
                if (await repositorio.MarcarPagadoAsync(p, pedido, ct).ConfigureAwait(false))
                {
                    await AvisarPagoAsync(p, ct).ConfigureAwait(false);
                }

                pagado = true;
            }
            else
            {
                var anotar = FirmaRedsys.Autorizado(respuesta) ? "IMPORTE" : respuesta.Length is > 0 and <= 10 ? respuesta : "KO";
                await repositorio.AnotarRechazoAsync(p, pedido, anotar, ct).ConfigureAwait(false);
            }
        }

        var silla = Texto.Limpio(p.Tipo)?.ToUpperInvariant() == "S";
        var anio = Entero(p.Anio) ?? Temporada;
        var concepto = silla
            ? string.Create(CultureInfo.InvariantCulture, $"Licencia de pádel en silla {anio} · SR{p.Licencia}")
            : string.Create(CultureInfo.InvariantCulture, $"Licencia de jugador {anio} · {p.Licencia}");
        return new(EstadoPagoInscripcion.Valida, new PagoLicenciaHechoDto(silla ? Silla : Jugador, p.Licencia, anio, concepto, p.Precio ?? 0, pagado));
    }

    private async Task<(EstadoAltaLicencia Estado, LicenciaJugadorFila? Licencia, string? Mensaje)> AccederAsync(AccesoLicenciaDto? a, CancellationToken ct)
    {
        var clave = Texto.Limpio(a?.Clave);
        if (a?.Licencia is not > 0 || clave is null || clave.Length > 100)
        {
            return (EstadoAltaLicencia.DatosIncorrectos, null, "Escribe tu número de licencia y tu clave personal.");
        }

        // La clave se comprueba antes de decir nada de la licencia: sin ella no se sabe si existe.
        if (!await repositorio.ClaveCorrectaAsync(a.Licencia.Value, clave, ct).ConfigureAwait(false))
        {
            return (EstadoAltaLicencia.ClaveIncorrecta, null, "El número de licencia o la clave personal no son correctos.");
        }

        var l = await repositorio.LicenciaJugadorAsync(a.Licencia.Value, Anio, ct).ConfigureAwait(false);
        return l is null
            ? (EstadoAltaLicencia.NoExiste, null, "No encontramos ninguna licencia de jugador con ese número.")
            : (EstadoAltaLicencia.Hecha, l, null);
    }

    /// <summary>
    /// renovable, renovada, federacion o sin-tarifa (Licencias_TuLicenciaOk.asp), o precio-pendiente si la temporada aún no tiene
    /// tarifas; con la tarifa de su edad si se puede renovar.
    /// </summary>
    private async Task<(string Situacion, TarifaEncontrada? Tarifa)> SituacionAsync(LicenciaJugadorFila l, CancellationToken ct)
    {
        var deEsteAnio = Texto.Limpio(l.Anio) == Anio;
        if (deEsteAnio && (Texto.Limpio(l.Tramitado)?.ToUpperInvariant() == "S" || Texto.Limpio(l.Estado)?.ToUpperInvariant() is "PA" or "RE"))
        {
            return ("renovada", null);
        }

        if (l.Federacion != opciones.FederacionGestionada || !GestionAbierta)
        {
            return ("federacion", null);
        }

        if ((await TarifasOficialesAsync(ct).ConfigureAwait(false)).Count == 0)
        {
            return (opciones.Simulacro ? "renovable" : "precio-pendiente", null);
        }

        var tarifa = l.FechaNac is { } fn
            ? await repositorio.TarifaAsync(opciones.FederacionGestionada, "J", fn.Year, Anio, ct).ConfigureAwait(false)
            : null;
        return tarifa is { Precio: > 0 } ? ("renovable", tarifa) : ("sin-tarifa", null);
    }

    /// <summary>Formulario de Redsys del pedido (tarjeta, euros, vuelta a la web nueva: <c>licencia-pago</c>).</summary>
    private PagoRedsysDto Formulario(int numero, decimal importe, string concepto)
    {
        var pedido = numero.ToString("D4", CultureInfo.InvariantCulture);
        var web = pago.UrlWeb!.EndsWith('/') ? pago.UrlWeb : pago.UrlWeb + "/";
        var vuelta = web + "licencia-pago";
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

    private static RespuestaAltaLicencia Mal(string mensaje) => new(EstadoAltaLicencia.DatosIncorrectos, Mensaje: mensaje);

    private static long Centimos(decimal euros) => (long)Math.Round(euros * 100, MidpointRounding.AwayFromZero);

    private static string Corto(string texto, int maximo) => texto.Length <= maximo ? texto : texto[..(maximo - 3)] + "...";

    private static int? Entero(string? texto) =>
        int.TryParse(Texto.Limpio(texto), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;

    private static string NombreDe(string? nombre, string? ap1, string? ap2) =>
        string.Join(' ', new[] { nombre, ap1, ap2 }.Select(Texto.Limpio).Where(x => x is not null));
}
