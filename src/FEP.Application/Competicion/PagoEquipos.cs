using System.Globalization;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Preinscripción de un club (<c>SFEP_TorneosEquipos_Acesso</c>), con lo necesario para cobrarla.</summary>
/// <param name="CodigoPasarela">Respuesta de Redsys anotada (<c>0000</c> = pagada).</param>
/// <param name="Fp">Forma de pago elegida: <c>P</c> pasarela, <c>T</c> transferencia.</param>
/// <param name="Empresas"><c>S</c> si el torneo es de empresas: entonces es la inscripción de una empresa, con el precio sin IVA.</param>
/// <param name="Cierre">Hora de cierre del torneo, solo si está sin finalizar (<c>Borrado = 'S'</c>).</param>
public sealed record PreinscripcionPagoFila(
    int IdAcceso, int IdTorneo, string? Torneo, string? Club, decimal? Precio, string? CodigoPasarela, string? Fp, int? IdFederacion,
    string? Empresas = null, DateTime? Cierre = null);

/// <summary>Equipo inscrito (<c>SFEP_Inscripciones_Equipos</c>) con la cuota de su categoría (<c>SFEP_Torneos_Desglose</c>).</summary>
/// <param name="ResultadoTpv">Respuesta de Redsys anotada (<c>0000</c> = pagado).</param>
/// <param name="Transferencia">Justificante de transferencia subido (también cuenta como pagado, como en el ASP).</param>
public sealed record EquipoPagoFila(
    int IdEquipo, int IdTorneo, string? Torneo, string? NombreEquipo, string? Genero, decimal? Cuota, string? ResultadoTpv,
    string? Transferencia, int? IdFederacion);

/// <summary>
/// Lo que corresponde a un número de pedido de Redsys: una preinscripción o los equipos que se pagaron con él (uno, o varios
/// de una federación en la Copa).
/// </summary>
/// <param name="Tipo"><c>preinscripcion</c> o <c>equipo</c>.</param>
/// <param name="Id">La preinscripción, o el primer equipo del pedido.</param>
/// <param name="Nombre">El club, o el nombre del (primer) equipo.</param>
/// <param name="Importe">Lo que se mandó a cobrar (en la Copa, la suma de los equipos).</param>
/// <param name="Pagado">Ya consta pagado (todos los equipos del pedido).</param>
/// <param name="Equipos">Cuántos equipos lleva el pedido (1 si es una preinscripción).</param>
/// <param name="IdFederacion">Federación de los equipos (<c>Grupo2</c>, en la Copa); <c>null</c> en una preinscripción.</param>
public sealed record PedidoEquiposFila(
    string Tipo, int Id, int IdTorneo, string? Torneo, string? Nombre, decimal? Importe, bool Pagado, int Equipos = 1, int? IdFederacion = null);

/// <summary>Torneo no borrado con su federación organizadora (0 = FEP).</summary>
public sealed record TorneoPagoFila(int IdTorneo, string? Torneo, int? IdFederacion);

/// <summary>Clave de una federación en un torneo (<c>CodigoAcceso</c> de su acceso) y su email.</summary>
public sealed record ClaveFederacionFila(string? Clave, string? Email);

/// <summary>Federación autonómica con equipos aceptados en la Copa (<c>Grupo2</c> = <c>IdFederacion</c>).</summary>
public sealed record FederacionCopaFila(int IdFederacion, string? Abreviatura, string? Nombre);

/// <summary>Equipo aceptado de una federación en la Copa, con la cuota de su género en el desglose.</summary>
/// <param name="Categoria">Categoría de la Copa (1–6, <c>PuntosInicio</c>).</param>
public sealed record EquipoCopaFila(
    int IdEquipo, string? NombreEquipo, string? Genero, int? Categoria, decimal? Cuota, string? ResultadoTpv, string? Transferencia);

/// <summary>Pagos de los torneos por equipos.</summary>
public interface IPagosEquiposRepository
{
    /// <summary>La preinscripción no borrada o sin finalizar; <c>null</c> si no existe.</summary>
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

    /// <summary>La preinscripción o los equipos de ese pedido (en torneos de la FEP); <c>null</c> si no hay ninguno.</summary>
    Task<PedidoEquiposFila?> PorPedidoAsync(int pedido, CancellationToken ct);

    /// <summary>
    /// Vuelve a poner ese pedido a la preinscripción (o a los equipos) que se quería pagar con él, si no están pagados: cada
    /// intento guarda su pedido encima del anterior, así que al pagar el de antes ya no se encontraría.
    /// </summary>
    /// <param name="deAcceso">Si es una fila de <c>SFEP_TorneosEquipos_Acesso</c>; si no, equipos.</param>
    /// <param name="ids">La preinscripción o los equipos.</param>
    /// <param name="pedido">El pedido pagado.</param>
    /// <param name="ct">Cancelación.</param>
    /// <returns><c>true</c> si se ha recuperado alguno.</returns>
    Task<bool> RecuperarPedidoAsync(bool deAcceso, IReadOnlyCollection<int> ids, int pedido, CancellationToken ct);

    /// <summary>
    /// Lo da por pagado (<c>0000</c>): la preinscripción, o todos los equipos del torneo con ese pedido (como
    /// Camp_Copa_TPV_Pago.asp). Una preinscripción sin finalizar deja de estar borrada. <c>true</c> solo la primera vez.
    /// </summary>
    Task<bool> MarcarPagadoAsync(PedidoEquiposFila p, int pedido, CancellationToken ct);

    /// <summary>Anota la respuesta de un pago no válido en lo que aún no está pagado de ese pedido.</summary>
    Task AnotarRechazoAsync(PedidoEquiposFila p, int pedido, string respuesta, CancellationToken ct);

    /// <summary>El torneo no borrado; <c>null</c> si no existe.</summary>
    Task<TorneoPagoFila?> TorneoAsync(int idTorneo, CancellationToken ct);

    /// <summary>Federaciones con equipos aceptados (no borrados) en la Copa, por abreviatura (como Copa_AbonoFed.asp).</summary>
    Task<IReadOnlyList<FederacionCopaFila>> FederacionesCopaAsync(int idTorneo, CancellationToken ct);

    /// <summary>Los equipos aceptados (no borrados) de esa federación en la Copa, por género y categoría.</summary>
    Task<IReadOnlyList<EquipoCopaFila>> EquiposCopaAsync(int idTorneo, int idFederacion, CancellationToken ct);

    /// <summary>
    /// Número de pedido nuevo (contador de la FEP) guardado en <c>IdTPV</c> de todos esos equipos, cada uno con su importe,
    /// como Copa_AbonoFed_TPV.asp. En una transacción.
    /// </summary>
    Task<int> NuevoPedidoCopaAsync(int idTorneo, IReadOnlyList<(int IdEquipo, decimal Importe)> equipos, CancellationToken ct);

    /// <summary>Las claves de esa federación en el torneo (sus accesos no borrados).</summary>
    Task<IReadOnlyList<ClaveFederacionFila>> ClavesFederacionAsync(int idTorneo, int idFederacion, CancellationToken ct);

    /// <summary>
    /// Anota el justificante de transferencia de esos equipos como Copa_AbonoFed_Subir.asp (<c>importe</c>,
    /// <c>ArchivoTransferencia</c>, <c>FechaPago</c>) y, en la misma transacción, lo guarda con <paramref name="guardar"/>.
    /// <c>false</c> (sin guardar nada) si alguno ya estaba pagado o no existe.
    /// </summary>
    Task<bool> TransferenciaAsync(
        int idTorneo, IReadOnlyList<(int IdEquipo, decimal Importe)> equipos, string archivo, DateTime ahora, Func<Task> guardar, CancellationToken ct);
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

    /// <summary>Lo pedido no vale: sin equipos marcados o equipos que no son de esa federación (400).</summary>
    DatosIncorrectos,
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
public sealed class PagoEquipos(
    IPagosEquiposRepository repositorio, OpcionesPagoInscripcion pago, OpcionesPagoEquipos opciones, OpcionesInscripcionEmpresas? empresas = null,
    OpcionesPreinscripcion? preinscripciones = null, IReloj? reloj = null, EliminacionCopaSinPagar? sinPagar = null)
{
    /// <summary>Cuenta de la FEP para las transferencias; <c>null</c> si no se admiten.</summary>
    internal string? Cuenta => Texto.Limpio(preinscripciones?.Cuenta);

    public const string Preinscripcion = "preinscripcion";

    /// <summary>Inscripción de una empresa en un torneo de empresas (antes Empr_Equipos_Resumen.asp): mismo acceso, precio + IVA.</summary>
    public const string Empresa = "empresa";

    /// <summary>Si el pago es de una fila de <c>SFEP_TorneosEquipos_Acesso</c> (preinscripción de club o empresa).</summary>
    public static bool EsDeAcceso(string? tipo) => tipo is Preinscripcion or Empresa;

    /// <summary>Si la fila de acceso es la inscripción de una empresa.</summary>
    public static bool EsEmpresa(PreinscripcionPagoFila p) => Texto.Limpio(p?.Empresas)?.ToUpperInvariant() == "S";

    /// <summary>Lo que paga la empresa: el precio guardado (sin IVA) más el IVA, como Empr_Equipos_Resumen.asp.</summary>
    public decimal ImporteEmpresa(decimal precio) => Math.Round(precio * (1 + (empresas?.Iva ?? 0.21m)), 2, MidpointRounding.AwayFromZero);

    /// <summary>Prepara el pago con tarjeta de la inscripción de una empresa, con un pedido nuevo.</summary>
    public async Task<RespuestaPagoEquipos> PagarEmpresaAsync(int idAcceso, CancellationToken ct)
    {
        if (idAcceso <= 0 || await repositorio.PreinscripcionAsync(idAcceso, ct).ConfigureAwait(false) is not { } p || !EsEmpresa(p))
        {
            return new(EstadoPagoEquipos.NoExiste, Mensaje: "No hay ninguna inscripción de empresa con ese número.");
        }

        if (PreinscripcionPagada(p))
        {
            return new(EstadoPagoEquipos.YaPagado, Mensaje: "Esta inscripción ya está pagada.");
        }

        if (!SePuedePagar(p))   // tampoco si mandó un justificante de transferencia
        {
            return new(EstadoPagoEquipos.NoDisponible, Mensaje: NoSeCobraAqui);
        }

        var importe = ImporteEmpresa(p.Precio!.Value);
        var pedido = await repositorio.NuevoPedidoPreinscripcionAsync(p.IdAcceso, ct).ConfigureAwait(false);
        var concepto = Corto($"Inscripción de {Texto.Limpio(p.Club) ?? "la empresa"} (IVA incluido)");
        return new(EstadoPagoEquipos.Listo, new PagoEquiposDto(
            Empresa, p.IdAcceso, p.IdTorneo, Texto.Limpio(p.Torneo) ?? "Torneo de empresas", concepto, importe, Formulario(pedido, importe, concepto, true, [p.IdAcceso])));
    }
    public const string Equipo = "equipo";

    /// <summary>Varios equipos de una federación en la Copa, con un solo pedido (antes Copa_AbonoFed_TPV.asp).</summary>
    public const string Copa = "copa";

    /// <summary>Respuesta de Redsys que la web antigua y la gestión dan por pagada.</summary>
    public const string Pagado = "0000";

    private const string NoSeCobraAqui = "Este pago no se puede hacer con tarjeta desde la web. Ponte en contacto con la FEP.";

    /// <summary>Si la preinscripción consta pagada.</summary>
    public static bool PreinscripcionPagada(PreinscripcionPagoFila p) => EsPagado(p.CodigoPasarela);

    /// <summary>Si el club mandó un justificante de transferencia (<c>FP = 'T'</c>): la FEP lo comprueba a mano.</summary>
    public static bool PorTransferencia(string? fp) => Texto.Limpio(fp)?.ToUpperInvariant() == "T";

    /// <summary>Si el equipo consta pagado: con tarjeta o con justificante de transferencia (como Camp_Equipos_Modificar.asp).</summary>
    public static bool EquipoPagado(string? resultadoTpv, string? transferencia) =>
        EsPagado(resultadoTpv) || !string.IsNullOrWhiteSpace(transferencia);

    /// <summary>Si se puede pagar con tarjeta la preinscripción (sin pagar, con importe y torneo de la FEP).</summary>
    public bool SePuedePagar(PreinscripcionPagoFila p) =>
        !PorTransferencia(p.Fp) && SePuedePagar(pago, p.CodigoPasarela, p.Precio, p.IdFederacion);

    internal static bool SePuedePagar(OpcionesPagoInscripcion? pago, string? codigoPasarela, decimal? precio, int? idFederacion) =>
        pago is { Configurado: true } && !EsPagado(codigoPasarela) && precio is > 0 && idFederacion is 0;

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
        // Quien entra ya tiene la clave, que la FEP manda tras comprobar la transferencia.
        return (p is null ? null : new PreinscripcionPagoDto(p.IdAcceso, p.Precio, PreinscripcionPagada(p) || PorTransferencia(p.Fp), SePuedePagar(p)),
            equipos.ToDictionary(e => e.IdEquipo));
    }

    /// <summary>
    /// La cuota de un equipo recién creado, si se puede pagar con tarjeta. Si no se puede consultar, <c>null</c>: el equipo ya
    /// está creado y la cuota se paga también desde la zona del club.
    /// </summary>
    internal async Task<decimal?> CuotaAsync(int idEquipo, CancellationToken ct)
    {
        try
        {
            return await repositorio.EquipoAsync(idEquipo, ct).ConfigureAwait(false) is { } e && SePuedePagar(e) ? e.Cuota : null;
        }
        catch (System.Data.Common.DbException)
        {
            return null;
        }
    }

    /// <summary>Enlace de la web para pagar la cuota de un equipo con tarjeta (el botón «Pagar la cuota»).</summary>
    internal string EnlacePago(int idEquipo) =>
        (pago.UrlWeb!.EndsWith('/') ? pago.UrlWeb : pago.UrlWeb + "/") + "pago-equipos?equipo=" + idEquipo.ToString(CultureInfo.InvariantCulture);

    /// <summary>Prepara el pago de la preinscripción de un club, con un pedido nuevo.</summary>
    public async Task<RespuestaPagoEquipos> PagarPreinscripcionAsync(int idAcceso, CancellationToken ct)
    {
        if (idAcceso <= 0 || await repositorio.PreinscripcionAsync(idAcceso, ct).ConfigureAwait(false) is not { } p || EsEmpresa(p))
        {
            return new(EstadoPagoEquipos.NoExiste, Mensaje: "No hay ninguna preinscripción con ese número.");
        }

        if (PreinscripcionPagada(p))
        {
            return new(EstadoPagoEquipos.YaPagado, Mensaje: "Esta preinscripción ya está pagada.");
        }

        if (PorTransferencia(p.Fp))
        {
            return new(EstadoPagoEquipos.NoDisponible,
                Mensaje: "Ya tenemos el justificante de transferencia de esta preinscripción: la federación lo está comprobando. Si quieres pagar con tarjeta, ponte en contacto con la FEP.");
        }

        // Solo para empezar a pagar: si el banco ya ha cobrado, ConfirmarPagoAsync lo da por pagado sea la hora que sea.
        if (reloj is not null && PreinscripcionClub.FueraDePlazo(p.Cierre, reloj))
        {
            return new(EstadoPagoEquipos.NoDisponible, Mensaje: PreinscripcionClub.PlazoPagoTerminado);
        }

        if (!SePuedePagar(p))
        {
            return new(EstadoPagoEquipos.NoDisponible, Mensaje: NoSeCobraAqui);
        }

        var pedido = await repositorio.NuevoPedidoPreinscripcionAsync(p.IdAcceso, ct).ConfigureAwait(false);
        var concepto = Corto($"Preinscripción de {Texto.Limpio(p.Club) ?? "club"}");
        var torneo = Texto.Limpio(p.Torneo) ?? "Torneo por equipos";
        return new(EstadoPagoEquipos.Listo, new PagoEquiposDto(
            Preinscripcion, p.IdAcceso, p.IdTorneo, torneo, concepto, p.Precio!.Value, Formulario(pedido, p.Precio.Value, concepto, true, [p.IdAcceso])));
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
            Equipo, e.IdEquipo, e.IdTorneo, torneo, concepto, e.Cuota.Value, Formulario(pedido, e.Cuota.Value, concepto, false, [e.IdEquipo])));
    }

    /// <summary>
    /// Pago de varios equipos de una federación en la Copa (antes Copa_AbonoFed.asp): las federaciones con equipos aceptados
    /// y la elegida, sin sus equipos: si están pagados solo lo ve la federación con su clave (<see cref="AccesoPagoCopa"/>). <c>null</c> si el torneo no existe o no tiene
    /// equipos de federaciones (no es de la Copa).
    /// </summary>
    public async Task<PagoCopaDto?> CopaAsync(int idTorneo, int? idFederacion, CancellationToken ct) =>
        await CopaConEquiposAsync(idTorneo, idFederacion, ct).ConfigureAwait(false) is { } copa ? copa with { Equipos = [] } : null;

    /// <summary>Lo mismo con los equipos de la federación y si están pagados: solo tras comprobar su clave.</summary>
    internal async Task<PagoCopaDto?> CopaConEquiposAsync(int idTorneo, int? idFederacion, CancellationToken ct)
    {
        if (idTorneo <= 0 || await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t)
        {
            return null;
        }

        var federaciones = await repositorio.FederacionesCopaAsync(idTorneo, ct).ConfigureAwait(false);
        if (federaciones.Count == 0)
        {
            return null;
        }

        var lista = federaciones.Select(f => new FederacionCopaDto(f.IdFederacion, NombreFederacion(f))).ToList();
        var elegida = lista.FirstOrDefault(f => f.Id == idFederacion);
        IReadOnlyList<EquipoCopaDto> equipos = [];
        var conTarjeta = pago.Configurado && t.IdFederacion is 0;
        var cuenta = t.IdFederacion is 0 ? Cuenta : null;
        var disponible = conTarjeta || cuenta is not null;
        if (elegida is not null)
        {
            equipos = [.. (await repositorio.EquiposCopaAsync(idTorneo, elegida.Id, ct).ConfigureAwait(false)).Select(e =>
            {
                var pagado = EquipoPagado(e.ResultadoTpv, e.Transferencia);
                return new EquipoCopaDto(
                    e.IdEquipo, Texto.Limpio(e.NombreEquipo) ?? e.IdEquipo.ToString(CultureInfo.InvariantCulture), NombreGenero(e.Genero),
                    e.Categoria is >= 1 and <= 6 ? CategoriasCopa[e.Categoria.Value - 1] : null, e.Cuota is > 0 ? e.Cuota : null,
                    pagado, disponible && !pagado && e.Cuota is > 0);
            })];
        }

        return new PagoCopaDto(idTorneo, Texto.Limpio(t.Torneo) ?? "Copa", lista, elegida, equipos, disponible, conTarjeta, cuenta);
    }

    /// <summary>
    /// Prepara con un pedido nuevo el pago de los equipos marcados de una federación en la Copa: la suma de la cuota de cada
    /// uno (la del desglose del torneo; el ASP ponía 160 € fijos, que es lo que tiene ahora el desglose).
    /// </summary>
    public async Task<RespuestaPagoEquipos> PagarCopaAsync(int idTorneo, PagarCopaDto? peticion, CancellationToken ct)
    {
        var (copa, marcados, fallo) = await MarcadosAsync(idTorneo, peticion, ct).ConfigureAwait(false);
        if (copa is null)
        {
            return fallo!;
        }

        if (!copa.ConTarjeta)
        {
            return new(EstadoPagoEquipos.NoDisponible, Mensaje: NoSeCobraAqui);
        }

        var importe = marcados.Sum(e => e.Cuota!.Value);
        var pedido = await repositorio.NuevoPedidoCopaAsync(idTorneo, [.. marcados.Select(e => (e.Id, e.Cuota!.Value))], ct).ConfigureAwait(false);
        var concepto = Corto(ConceptoCopa(copa, marcados.Count));
        return new(EstadoPagoEquipos.Listo, new PagoEquiposDto(
            Copa, copa.Federacion!.Id, idTorneo, copa.Torneo, concepto, importe, Formulario(pedido, importe, concepto, false, [.. marcados.Select(e => e.Id)])));
    }

    internal static string ConceptoCopa(PagoCopaDto copa, int equipos) => string.Create(CultureInfo.InvariantCulture,
        $"{equipos} {(equipos == 1 ? "equipo" : "equipos")} de {copa.Federacion!.Nombre} en la Copa");

    /// <summary>Los equipos marcados de una federación, si se pueden pagar todos; si no, por qué no.</summary>
    internal async Task<(PagoCopaDto? Copa, IReadOnlyList<EquipoCopaDto> Equipos, RespuestaPagoEquipos? Fallo)> MarcadosAsync(
        int idTorneo, PagarCopaDto? peticion, CancellationToken ct)
    {
        static (PagoCopaDto?, IReadOnlyList<EquipoCopaDto>, RespuestaPagoEquipos?) No(EstadoPagoEquipos estado, string mensaje) =>
            (null, [], new(estado, Mensaje: mensaje));

        var copa = peticion is null ? null : await CopaConEquiposAsync(idTorneo, peticion.IdFederacion, ct).ConfigureAwait(false);
        if (copa is null)
        {
            return No(EstadoPagoEquipos.NoExiste, "Este torneo no tiene pago de equipos por federación.");
        }

        if (copa.Federacion is null)
        {
            return No(EstadoPagoEquipos.DatosIncorrectos, "Elige la federación.");
        }

        var marcados = (peticion!.Equipos ?? []).Distinct().ToList();
        if (marcados.Count == 0)
        {
            return No(EstadoPagoEquipos.DatosIncorrectos, "Marca al menos un equipo para pagar.");
        }

        var suyos = copa.Equipos.ToDictionary(e => e.Id);
        if (marcados.Any(id => !suyos.ContainsKey(id)))
        {
            return No(EstadoPagoEquipos.DatosIncorrectos, "Alguno de los equipos marcados no es de esa federación en este torneo.");
        }

        if (marcados.Any(id => suyos[id].Pagado))
        {
            return No(EstadoPagoEquipos.YaPagado, "Alguno de los equipos marcados ya está pagado. Vuelve a cargar la lista.");
        }

        return !copa.Disponible || marcados.Any(id => !suyos[id].SePuedePagar)
            ? No(EstadoPagoEquipos.NoDisponible, NoSeCobraAqui)
            : (copa, [.. marcados.Select(id => suyos[id])], null);
    }

    private static IReadOnlyList<string> CategoriasCopa => EquipoCopa.Categorias;

    private static string NombreFederacion(FederacionCopaFila f) =>
        Texto.Limpio(f.Nombre) ?? Texto.Limpio(f.Abreviatura) ?? f.IdFederacion.ToString(CultureInfo.InvariantCulture);

    internal static string NombreGenero(string? genero) => Texto.Limpio(genero)?.ToUpperInvariant() switch
    {
        "M" => "Masculino",
        "F" => "Femenino",
        "X" => "Mixto",
        var g => g ?? "",
    };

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

        if (!int.TryParse(FirmaRedsys.Valor(valores, "Ds_Order"), NumberStyles.None, CultureInfo.InvariantCulture, out var pedido))
        {
            return new(EstadoPagoInscripcion.NoExiste);
        }

        var encontrado = await repositorio.PorPedidoAsync(pedido, ct).ConfigureAwait(false);
        if (encontrado is null && FirmaRedsys.Autorizado(FirmaRedsys.Valor(valores, "Ds_Response"))
            && QueSePaga(FirmaRedsys.Valor(valores, "Ds_MerchantData")) is { } que
            && await repositorio.RecuperarPedidoAsync(que.DeAcceso, que.Ids, pedido, ct).ConfigureAwait(false))
        {
            // Se ha pagado un intento anterior al último que se abrió: el dinero está cobrado y tiene que constar.
            encontrado = await repositorio.PorPedidoAsync(pedido, ct).ConfigureAwait(false);
        }

        if (encontrado is not { } p)
        {
            // En la Copa, el pago rechazado ya eliminó sus equipos (otra respuesta de Redsys llegó antes): se dice así.
            if (sinPagar is not null && !FirmaRedsys.Autorizado(FirmaRedsys.Valor(valores, "Ds_Response"))
                && await sinPagar.YaEliminadosAsync(pedido, ct).ConfigureAwait(false) is { Count: > 0 } ya)
            {
                var e0 = ya[0];
                return new(EstadoPagoInscripcion.Valida, new PagoEquiposHechoDto(
                    Copa, e0.IdEquipo, e0.IdTorneo, Texto.Limpio(e0.Torneo) ?? "Torneo por equipos", ConceptoEquiposCopa(ya.Count), ya.Sum(e => e.Importe ?? 0), false,
                    FirmaRedsys.MotivoRechazo(FirmaRedsys.Valor(valores, "Ds_Response")), e0.IdFederacion is > 0 ? e0.IdFederacion : null,
                    [.. ya.Select(EliminacionCopaSinPagar.Nombre)]));
            }

            return new(EstadoPagoInscripcion.NoExiste);
        }

        if (p.Tipo == Empresa && p.Importe is { } sinIva)
        {
            p = p with { Importe = ImporteEmpresa(sinIva) };
        }

        var pagado = p.Pagado;
        string? motivo = null;
        IReadOnlyList<string>? eliminados = null;
        if (!pagado)
        {
            var respuesta = FirmaRedsys.Valor(valores, "Ds_Response") ?? "";
            var importeOk = p.Importe is > 0 and var imp
                && long.TryParse(FirmaRedsys.Valor(valores, "Ds_Amount"), NumberStyles.None, CultureInfo.InvariantCulture, out var cent)
                && cent == Centimos(imp);
            if (FirmaRedsys.Autorizado(respuesta) && importeOk)
            {
                await repositorio.MarcarPagadoAsync(p, pedido, ct).ConfigureAwait(false);
                pagado = true;
            }
            else
            {
                // Autorizado por otro importe: se anota aparte, para que no cuente como pagado (0000).
                var anotar = FirmaRedsys.Autorizado(respuesta) ? "IMPORTE" : respuesta.Length is > 0 and <= 10 ? respuesta : "KO";
                motivo = anotar == "IMPORTE"
                    ? "El banco lo ha autorizado por otro importe, así que no cuenta como pagado. Ponte en contacto con la federación."
                    : FirmaRedsys.MotivoRechazo(respuesta);
                await repositorio.AnotarRechazoAsync(p, pedido, anotar, ct).ConfigureAwait(false);
                if (anotar != "IMPORTE" && p.Tipo == Equipo && p.IdFederacion is > 0 && sinPagar is not null)
                {
                    eliminados = await sinPagar.EliminarAsync(pedido, motivo, ct).ConfigureAwait(false) is { Count: > 0 } quitados ? quitados : null;
                }
            }
        }

        // En la Copa los equipos llevan su federación (Grupo2), aunque el pedido sea de uno solo.
        var tipo = p.Tipo == Equipo && (p.Equipos > 1 || p.IdFederacion is > 0) ? Copa : p.Tipo;
        var concepto = tipo switch
        {
            Preinscripcion => $"Preinscripción de {Texto.Limpio(p.Nombre) ?? "club"}",
            Empresa => $"Inscripción de {Texto.Limpio(p.Nombre) ?? "la empresa"} en el torneo de empresas",
            Copa => ConceptoEquiposCopa(p.Equipos),
            _ => $"Cuota del equipo {Texto.Limpio(p.Nombre) ?? p.Id.ToString(CultureInfo.InvariantCulture)}",
        };
        return new(EstadoPagoInscripcion.Valida, new PagoEquiposHechoDto(
            tipo, p.Id, p.IdTorneo, Texto.Limpio(p.Torneo) ?? "Torneo por equipos", concepto, p.Importe ?? 0, pagado, motivo,
            tipo == Copa && p.IdFederacion is > 0 ? p.IdFederacion : null, eliminados));
    }

    private static string ConceptoEquiposCopa(int equipos) =>
        string.Create(CultureInfo.InvariantCulture, $"{equipos} {(equipos == 1 ? "equipo" : "equipos")} de la Copa");

    internal static bool EsPagado(string? respuesta) => string.Equals(respuesta?.Trim(), Pagado, StringComparison.Ordinal);

    /// <summary>Lo que se mandó a Redsys en <c>DS_MERCHANT_MERCHANTDATA</c>; <c>null</c> si no está o no se entiende.</summary>
    private static (bool DeAcceso, IReadOnlyCollection<int> Ids)? QueSePaga(string? dato)
    {
        if (dato is not { Length: > 1 } || dato[0] is not ('A' or 'E'))
        {
            return null;
        }

        List<int> ids = [];
        foreach (var parte in dato[1..].Split('-'))
        {
            if (!int.TryParse(parte, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
            {
                return null;
            }
            ids.Add(id);
        }
        return (dato[0] == 'A', ids);
    }

    /// <summary>Redsys admite 125 caracteres en la descripción del producto.</summary>
    private static string Corto(string texto) => texto.Length <= 125 ? texto : texto[..122] + "...";

    private static long Centimos(decimal euros) => (long)Math.Round(euros * 100, MidpointRounding.AwayFromZero);

    /// <summary>Formulario de Redsys del pedido (tarjeta, euros, vuelta a la web nueva: <c>pago-equipos</c>).</summary>
    private PagoRedsysDto Formulario(int numero, decimal importe, string concepto, bool deAcceso, IReadOnlyCollection<int> ids)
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
            // Vuelve firmado en Ds_MerchantData: dice qué se pagaba aunque después se haya abierto otro intento.
            ["DS_MERCHANT_MERCHANTDATA"] = (deAcceso ? "A" : "E") + string.Join('-', ids.Select(i => i.ToString(CultureInfo.InvariantCulture))),
        });
        return new(pago.UrlRedsys, FirmaRedsys.Version, parametros, FirmaRedsys.Firmar(pago.Clave!, pedido, parametros));
    }
}
