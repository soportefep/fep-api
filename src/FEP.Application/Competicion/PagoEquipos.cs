using System.Globalization;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Preinscripción de un club (<c>SFEP_TorneosEquipos_Acesso</c>), con lo necesario para cobrarla.</summary>
/// <param name="CodigoPasarela">Respuesta de Redsys anotada (<c>0000</c> = pagada).</param>
/// <param name="Fp">Forma de pago elegida: <c>P</c> pasarela, <c>T</c> transferencia.</param>
public sealed record PreinscripcionPagoFila(
    int IdAcceso, int IdTorneo, string? Torneo, string? Club, decimal? Precio, string? CodigoPasarela, string? Fp, int? IdFederacion);

/// <summary>Equipo inscrito (<c>SFEP_Inscripciones_Equipos</c>) con la cuota de su categoría (<c>SFEP_Torneos_Desglose</c>).</summary>
/// <param name="ResultadoTpv">Respuesta de Redsys anotada (<c>0000</c> = pagado).</param>
/// <param name="Transferencia">Justificante de transferencia subido (también cuenta como pagado, como en el ASP).</param>
public sealed record EquipoPagoFila(
    int IdEquipo, int IdTorneo, string? Torneo, string? NombreEquipo, string? Genero, decimal? Cuota, string? ResultadoTpv,
    string? Transferencia, int? IdFederacion);

/// <summary>Lo que corresponde a un número de pedido de Redsys: una preinscripción o un equipo.</summary>
/// <param name="Tipo"><c>preinscripcion</c> o <c>equipo</c>.</param>
/// <param name="Importe">Lo que se mandó a cobrar.</param>
public sealed record PedidoEquiposFila(string Tipo, int Id, int IdTorneo, string? Torneo, string? Nombre, decimal? Importe, bool Pagado);

/// <summary>Pagos con tarjeta de los torneos por equipos.</summary>
public interface IPagosEquiposRepository
{
    /// <summary>La preinscripción no borrada; <c>null</c> si no existe.</summary>
    Task<PreinscripcionPagoFila?> PreinscripcionAsync(int idAcceso, CancellationToken ct);

    /// <summary>El equipo no borrado con la cuota de su categoría; <c>null</c> si no existe.</summary>
    Task<EquipoPagoFila?> EquipoAsync(int idEquipo, CancellationToken ct);

    /// <summary>Esos equipos no borrados con la cuota de su categoría (para la zona del club).</summary>
    Task<IReadOnlyList<EquipoPagoFila>> EquiposAsync(IReadOnlyCollection<int> idEquipos, CancellationToken ct);

    /// <summary>
    /// Número de pedido nuevo (el contador de la FEP, sin carreras) guardado en <c>OrderPasarela</c>: Redsys no admite repetir
    /// un pedido, así que cada intento lleva el suyo.
    /// </summary>
    Task<int> NuevoPedidoPreinscripcionAsync(int idAcceso, CancellationToken ct);

    /// <summary>Número de pedido nuevo guardado en <c>IdTPV</c>, con el importe que se cobra, como Camp_Liga_TPV.asp.</summary>
    Task<int> NuevoPedidoEquipoAsync(int idEquipo, decimal importe, CancellationToken ct);

    /// <summary>La preinscripción o el equipo de ese pedido (en torneos de la FEP); <c>null</c> si no hay ninguno.</summary>
    Task<PedidoEquiposFila?> PorPedidoAsync(int pedido, CancellationToken ct);

    /// <summary>Lo da por pagado (<c>0000</c>). <c>true</c> solo la primera vez.</summary>
    Task<bool> MarcarPagadoAsync(string tipo, int id, CancellationToken ct);

    /// <summary>Anota la respuesta de un pago no válido, si no estaba ya pagado.</summary>
    Task AnotarRechazoAsync(string tipo, int id, string respuesta, CancellationToken ct);
}

/// <summary>URL a la que Redsys avisa de los pagos de equipos (sección <c>PagoEquipos</c>).</summary>
public sealed class OpcionesPagoEquipos
{
    public const string Seccion = "PagoEquipos";

    /// <summary>Notificación de Redsys (pública: Redsys la llama desde fuera).</summary>
    public string UrlNotificacion { get; set; } = "https://api.padelfederacion.es/api/v1/competicion/equipos/pagos/notificacion";
}

/// <summary>Resultado de preparar un pago.</summary>
public enum EstadoPagoEquipos
{
    /// <summary>Listo para Redsys (201).</summary>
    Listo,

    /// <summary>No existe la preinscripción o el equipo (404).</summary>
    NoExiste,

    /// <summary>Ya está pagado (409, <c>motivo</c> <c>ya-pagado</c>).</summary>
    YaPagado,

    /// <summary>No se puede pagar con tarjeta aquí: sin cuota, torneo de otra federación o pasarela sin configurar (409).</summary>
    NoDisponible,
}

/// <summary>Resultado de preparar un pago.</summary>
public sealed record RespuestaPagoEquipos(EstadoPagoEquipos Estado, PagoEquiposDto? Valor = null, string? Mensaje = null);

/// <summary>Resultado de confirmar la respuesta de Redsys.</summary>
public sealed record RespuestaConfirmacionEquipos(EstadoPagoInscripcion Estado, PagoEquiposHechoDto? Valor = null);

/// <summary>
/// Pago con tarjeta de los torneos por equipos: la preinscripción del club (antes Camp_Equipos_TPV.asp, _Pago, _Ok y _Ko) y
/// la cuota de cada equipo (antes Camp_Liga_TPV.asp, Camp_Liga_TPV_Pago.asp y Camp_Copa_TPV_Pago.asp / _OK). Mismo
/// comercio y misma configuración que las inscripciones de parejas. A diferencia del ASP, solo da por pagado con una
/// respuesta de Redsys con la firma del comercio y por el importe que se mandó (la página OK del ASP lo marcaba pagado sin
/// mirar nada), cada intento lleva un pedido nuevo (Redsys no admite repetirlo) y no se cobra dos veces lo ya pagado.
/// </summary>
public sealed class PagoEquipos(IPagosEquiposRepository repositorio, OpcionesPagoInscripcion pago, OpcionesPagoEquipos opciones)
{
    public const string Preinscripcion = "preinscripcion";
    public const string Equipo = "equipo";

    /// <summary>Respuesta de Redsys que la web antigua y la gestión dan por pagada.</summary>
    public const string Pagado = "0000";

    private const string NoSeCobraAqui = "Este pago no se puede hacer con tarjeta desde la web. Ponte en contacto con la FEP.";

    /// <summary>Si la preinscripción consta pagada.</summary>
    public static bool PreinscripcionPagada(PreinscripcionPagoFila p) => EsPagado(p.CodigoPasarela);

    /// <summary>Si el equipo consta pagado: con tarjeta o con justificante de transferencia (como Camp_Equipos_Modificar.asp).</summary>
    public static bool EquipoPagado(string? resultadoTpv, string? transferencia) =>
        EsPagado(resultadoTpv) || !string.IsNullOrWhiteSpace(transferencia);

    /// <summary>Si se puede pagar con tarjeta la preinscripción (sin pagar, con importe y torneo de la FEP).</summary>
    public bool SePuedePagar(PreinscripcionPagoFila p) =>
        pago.Configurado && !PreinscripcionPagada(p) && p.Precio is > 0 && p.IdFederacion is 0;

    /// <summary>Si se puede pagar con tarjeta la cuota del equipo.</summary>
    public bool SePuedePagar(EquipoPagoFila e) =>
        pago.Configurado && !EquipoPagado(e.ResultadoTpv, e.Transferencia) && e.Cuota is > 0 && e.IdFederacion is 0;

    /// <summary>
    /// Cómo están los pagos de un club en la zona del club: su preinscripción y la cuota de cada uno de sus equipos (por
    /// <c>IdEquipo</c>).
    /// </summary>
    public async Task<(PreinscripcionPagoDto? Preinscripcion, IReadOnlyDictionary<int, EquipoPagoFila> Equipos)> ClubAsync(
        int idAcceso, IReadOnlyCollection<int> idEquipos, CancellationToken ct)
    {
        var p = await repositorio.PreinscripcionAsync(idAcceso, ct).ConfigureAwait(false);
        IReadOnlyList<EquipoPagoFila> equipos = idEquipos.Count == 0 ? [] : await repositorio.EquiposAsync(idEquipos, ct).ConfigureAwait(false);
        return (p is null ? null : new PreinscripcionPagoDto(p.IdAcceso, p.Precio, PreinscripcionPagada(p), SePuedePagar(p)),
            equipos.ToDictionary(e => e.IdEquipo));
    }

    /// <summary>Prepara el pago de la preinscripción de un club, con un pedido nuevo.</summary>
    public async Task<RespuestaPagoEquipos> PagarPreinscripcionAsync(int idAcceso, CancellationToken ct)
    {
        if (idAcceso <= 0 || await repositorio.PreinscripcionAsync(idAcceso, ct).ConfigureAwait(false) is not { } p)
        {
            return new(EstadoPagoEquipos.NoExiste, Mensaje: "No hay ninguna preinscripción con ese número.");
        }

        if (PreinscripcionPagada(p))
        {
            return new(EstadoPagoEquipos.YaPagado, Mensaje: "Esta preinscripción ya está pagada.");
        }

        if (!SePuedePagar(p))
        {
            return new(EstadoPagoEquipos.NoDisponible, Mensaje: NoSeCobraAqui);
        }

        var pedido = await repositorio.NuevoPedidoPreinscripcionAsync(p.IdAcceso, ct).ConfigureAwait(false);
        var concepto = Corto($"Preinscripción de {Texto.Limpio(p.Club) ?? "club"}");
        var torneo = Texto.Limpio(p.Torneo) ?? "Torneo por equipos";
        return new(EstadoPagoEquipos.Listo, new PagoEquiposDto(
            Preinscripcion, p.IdAcceso, p.IdTorneo, torneo, concepto, p.Precio!.Value, Formulario(pedido, p.Precio.Value, concepto)));
    }

    /// <summary>Prepara el pago de la cuota de un equipo, con un pedido nuevo.</summary>
    public async Task<RespuestaPagoEquipos> PagarEquipoAsync(int idEquipo, CancellationToken ct)
    {
        if (idEquipo <= 0 || await repositorio.EquipoAsync(idEquipo, ct).ConfigureAwait(false) is not { } e)
        {
            return new(EstadoPagoEquipos.NoExiste, Mensaje: "No hay ningún equipo inscrito con ese número.");
        }

        if (EquipoPagado(e.ResultadoTpv, e.Transferencia))
        {
            return new(EstadoPagoEquipos.YaPagado, Mensaje: "La cuota de este equipo ya está pagada.");
        }

        if (!SePuedePagar(e))
        {
            return new(EstadoPagoEquipos.NoDisponible, Mensaje: NoSeCobraAqui);
        }

        var pedido = await repositorio.NuevoPedidoEquipoAsync(e.IdEquipo, e.Cuota!.Value, ct).ConfigureAwait(false);
        var concepto = Corto($"Cuota del equipo {Texto.Limpio(e.NombreEquipo) ?? e.IdEquipo.ToString(CultureInfo.InvariantCulture)}");
        var torneo = Texto.Limpio(e.Torneo) ?? "Torneo por equipos";
        return new(EstadoPagoEquipos.Listo, new PagoEquiposDto(
            Equipo, e.IdEquipo, e.IdTorneo, torneo, concepto, e.Cuota.Value, Formulario(pedido, e.Cuota.Value, concepto)));
    }

    /// <summary>
    /// Respuesta de Redsys (la notificación o la vuelta a la web): si la firma es la del comercio y el pago está autorizado
    /// por el importe del pedido, lo da por pagado; si no, anota la respuesta.
    /// </summary>
    public async Task<RespuestaConfirmacionEquipos> ConfirmarPagoAsync(ConfirmarPagoInscripcionDto? r, CancellationToken ct)
    {
        if (!pago.Configurado || r is null
            || FirmaRedsys.Verificar(pago.Clave, r.VersionFirma, r.Parametros, r.Firma) is not { } valores
            || !string.Equals(FirmaRedsys.Valor(valores, "Ds_MerchantCode")?.TrimStart('0'), pago.CodigoComercio!.Trim().TrimStart('0'), StringComparison.Ordinal))
        {
            return new(EstadoPagoInscripcion.FirmaIncorrecta);
        }

        if (!int.TryParse(FirmaRedsys.Valor(valores, "Ds_Order"), NumberStyles.None, CultureInfo.InvariantCulture, out var pedido)
            || await repositorio.PorPedidoAsync(pedido, ct).ConfigureAwait(false) is not { } p)
        {
            return new(EstadoPagoInscripcion.NoExiste);
        }

        var pagado = p.Pagado;
        if (!pagado)
        {
            var respuesta = FirmaRedsys.Valor(valores, "Ds_Response") ?? "";
            var importeOk = p.Importe is > 0 and var imp
                && long.TryParse(FirmaRedsys.Valor(valores, "Ds_Amount"), NumberStyles.None, CultureInfo.InvariantCulture, out var cent)
                && cent == Centimos(imp);
            if (FirmaRedsys.Autorizado(respuesta) && importeOk)
            {
                await repositorio.MarcarPagadoAsync(p.Tipo, p.Id, ct).ConfigureAwait(false);
                pagado = true;
            }
            else
            {
                // Autorizado por otro importe: se anota aparte, para que no cuente como pagado (0000).
                var anotar = FirmaRedsys.Autorizado(respuesta) ? "IMPORTE" : respuesta.Length is > 0 and <= 10 ? respuesta : "KO";
                await repositorio.AnotarRechazoAsync(p.Tipo, p.Id, anotar, ct).ConfigureAwait(false);
            }
        }

        var concepto = p.Tipo == Preinscripcion
            ? $"Preinscripción de {Texto.Limpio(p.Nombre) ?? "club"}"
            : $"Cuota del equipo {Texto.Limpio(p.Nombre) ?? p.Id.ToString(CultureInfo.InvariantCulture)}";
        return new(EstadoPagoInscripcion.Valida, new PagoEquiposHechoDto(
            p.Tipo, p.Id, p.IdTorneo, Texto.Limpio(p.Torneo) ?? "Torneo por equipos", concepto, p.Importe ?? 0, pagado));
    }

    private static bool EsPagado(string? respuesta) => string.Equals(respuesta?.Trim(), Pagado, StringComparison.Ordinal);

    /// <summary>Redsys admite 125 caracteres en la descripción del producto.</summary>
    private static string Corto(string texto) => texto.Length <= 125 ? texto : texto[..122] + "...";

    private static long Centimos(decimal euros) => (long)Math.Round(euros * 100, MidpointRounding.AwayFromZero);

    /// <summary>Formulario de Redsys del pedido (tarjeta, euros, vuelta a la web nueva: <c>pago-equipos</c>).</summary>
    private PagoRedsysDto Formulario(int numero, decimal importe, string concepto)
    {
        var pedido = numero.ToString("D4", CultureInfo.InvariantCulture);
        var web = pago.UrlWeb!.EndsWith('/') ? pago.UrlWeb : pago.UrlWeb + "/";
        var vuelta = web + "pago-equipos";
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
}
