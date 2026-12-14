using System.Globalization;
using System.Net.Mail;
using System.Text;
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

/// <summary>Ficha que coincide con el DNI o con el nombre y la fecha de nacimiento de la persona de silla.</summary>
public sealed record FichaSillaFila(
    int IdFicha, string? Dni, string? Nombre, string? Apellido1, string? Apellido2, DateTime? FechaNac, int? LicenciaSilla);

/// <summary>Licencia de silla de una ficha en una temporada.</summary>
public sealed record LicenciaSillaAnioFila(string? Estado, string? Tramitado);

/// <summary>Licencia de silla que se guarda (ficha nueva si <see cref="IdFicha"/> es <c>null</c>; número nuevo si <see cref="Licencia"/> lo es).</summary>
public sealed record NuevaLicenciaSilla(
    int? IdFicha, int? Licencia, string Anio, decimal Precio, string Categoria, string Dni, string Nombre, string Apellido1,
    string Apellido2, string Genero, DateOnly FechaNacimiento, bool Menor, int Nacionalidad, bool Espanol, bool Comunitario,
    bool Residente, int Comunidad, int Provincia, string Domicilio, string Localidad, string Cp, string Telefono, string Email,
    int Funcionalidad);

/// <summary>Licencia (de jugador o de silla) con ese pedido de Redsys (<c>SFEP_Licencia.OrderPasarela</c>).</summary>
public sealed record PedidoLicenciaFila(
    int IdFicha, int Licencia, string Tipo, string Anio, decimal? Precio, string? CodigoPasarela, string? Estado, string? Nombre,
    string? Email, string? Espanol);

/// <summary>Lectura y escritura de las licencias que se piden y pagan en la web (todo con parámetros).</summary>
public interface IAltaLicenciasRepository
{
    /// <summary>La última licencia de jugador (año ≤ <paramref name="anio"/>) de esa licencia, o <c>null</c>.</summary>
    Task<LicenciaJugadorFila?> LicenciaJugadorAsync(int licencia, string anio, CancellationToken ct);

    /// <summary>Si la clave personal de esa licencia de jugador es esa (se compara en la BD).</summary>
    Task<bool> ClaveCorrectaAsync(int licencia, string clave, CancellationToken ct);

    /// <summary>
    /// Tarifa de la federación y el tipo para ese año de nacimiento: la de la temporada <paramref name="anio"/> o, sin ella
    /// (<c>null</c>), la más reciente; con temporada, la de esa temporada o la última anterior. <c>null</c> si no hay.
    /// </summary>
    Task<TarifaEncontrada?> TarifaAsync(int federacion, string tipo, int anioNacimiento, string? anio, CancellationToken ct);

    /// <summary>Tarifas de silla de la temporada o, si no hay, de la última temporada que las tenga (los precios no cambian cada año).</summary>
    Task<IReadOnlyList<TarifaLicenciaFila>> TarifasSillaAsync(string anio, CancellationToken ct);

    /// <summary>
    /// Guarda la licencia de jugador del año (nueva o la que ya había, pendiente), con un pedido nuevo si es con tarjeta, y el
    /// justificante con transferencia. Devuelve el pedido (0 con transferencia).
    /// </summary>
    Task<int> RenovarJugadorAsync(RenovacionJugador r, Func<Task<string>>? guardarJustificante, CancellationToken ct);

    /// <summary>Fichas con ese DNI o con ese nombre, apellidos y fecha de nacimiento.</summary>
    Task<IReadOnlyList<FichaSillaFila>> FichasSillaAsync(string dni, string nombre, string apellido1, string apellido2, DateOnly fechaNacimiento, CancellationToken ct);

    /// <summary>La licencia de silla de esa ficha en esa temporada, o <c>null</c>.</summary>
    Task<LicenciaSillaAnioFila?> LicenciaSillaAsync(int idFicha, string anio, CancellationToken ct);

    /// <summary>Guarda la ficha (nueva o la existente, con los datos de contacto) y la licencia de silla pendiente, con un pedido nuevo.</summary>
    Task<(int Licencia, int Pedido)> GuardarSillaAsync(NuevaLicenciaSilla s, CancellationToken ct);

    /// <summary>La licencia con ese pedido, o <c>null</c>.</summary>
    Task<PedidoLicenciaFila?> PorPedidoAsync(int pedido, CancellationToken ct);

    /// <summary>Da la licencia por pagada (Estado PA, CodigoPasarela 0000); a los no españoles los marca para revisar.</summary>
    Task MarcarPagadoAsync(PedidoLicenciaFila p, int pedido, CancellationToken ct);

    /// <summary>Anota el código de Redsys de un pago no autorizado (sin cambiar el estado).</summary>
    Task AnotarRechazoAsync(PedidoLicenciaFila p, int pedido, string codigo, CancellationToken ct);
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

    /// <summary>Email que recibe el aviso de las licencias de silla (en el ASP, el de TIC). Sin él, no se avisa.</summary>
    public string? EmailAvisos { get; set; }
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
/// Licencias que se piden y pagan en la web: la renovación de la licencia de jugador de las federaciones que no gestionan sus
/// licencias (antes Licencias_TuLicencia.asp → Licencias_TuLicenciaOk.asp → Licencias_RenovarJugador.asp, con Elavon) y el
/// alta o renovación de la licencia de pádel en silla (Licencias_Intro.asp → Licencias_TPVN.asp → Licencias_TPV_Ok.asp). El
/// pago con tarjeta va por Redsys con el contador de pedidos de la FEP; la notificación se acepta solo con la firma del comercio.
/// </summary>
public sealed class AltaLicencias(
    IAltaLicenciasRepository repositorio, IDocumentosPreinscripcion documentos, IEnvioCorreo correo, OpcionesPagoInscripcion pago,
    OpcionesAltaLicencias opciones, IReloj reloj)
{
    public const string Jugador = "jugador";
    public const string Silla = "silla";
    public const int MaximoJustificante = 5 * 1024 * 1024;
    private const string Pagado = "0000";

    /// <summary>Países comunitarios (además de España), como la lista de Licencias_Intro.asp.</summary>
    private static readonly HashSet<int> Comunitarios = [20, 26, 37, 48, 61, 192, 73, 76, 78, 4, 86, 98, 104, 124, 137, 142, 143, 151, 177, 186, 187, 196, 69, 70, 220, 190];
    private const int Espana = 71;

    private bool ConTarjeta => pago.Configurado && Uri.TryCreate(opciones.UrlNotificacion, UriKind.Absolute, out _);

    /// <summary>Temporada que se renueva.</summary>
    public int Temporada => opciones.Temporada is > 2000 and var t ? t : reloj.HoyMadrid.Year;

    private string Anio => Temporada.ToString(CultureInfo.InvariantCulture);

    /// <summary>La licencia de jugador y si se puede renovar, con la clave personal.</summary>
    public async Task<RespuestaLicenciaRenovable> ConsultarAsync(AccesoLicenciaDto? a, CancellationToken ct)
    {
        var (estado, l, mensaje) = await AccederAsync(a, ct).ConfigureAwait(false);
        if (l is null)
        {
            return new(estado, Mensaje: mensaje);
        }

        var tarifa = await TarifaJugadorAsync(l, ct).ConfigureAwait(false);
        var situacion = Situacion(l, tarifa);
        return new(EstadoAltaLicencia.Hecha, new LicenciaRenovableDto(
            l.Licencia, NombreDe(l.Nombre, l.Apellido1, l.Apellido2), Temporada, Entero(l.Anio), Texto.Limpio(l.NombreFederacion),
            Texto.Limpio(tarifa?.Texto), tarifa?.Precio, situacion, ConTarjeta, Texto.Limpio(opciones.Cuenta)));
    }

    /// <summary>Renueva la licencia de jugador: con tarjeta devuelve el formulario de Redsys; con transferencia guarda el justificante.</summary>
    public async Task<RespuestaAltaLicencia> RenovarAsync(RenovarLicenciaDto? d, byte[]? justificante, CancellationToken ct)
    {
        var (estado, l, mensaje) = await AccederAsync(d is null ? null : new AccesoLicenciaDto(d.Licencia, d.Clave), ct).ConfigureAwait(false);
        if (l is null)
        {
            return new(estado, Mensaje: mensaje);
        }

        var tarifa = await TarifaJugadorAsync(l, ct).ConfigureAwait(false);
        switch (Situacion(l, tarifa))
        {
            case "renovada":
                return new(EstadoAltaLicencia.NoRenovable, Mensaje: $"Tu licencia de {Anio} ya está renovada.");
            case "federacion":
                return new(EstadoAltaLicencia.NoRenovable, Mensaje: "Tu licencia la renueva tu federación territorial: ponte en contacto con ella.");
            case "sin-tarifa":
                return new(EstadoAltaLicencia.NoRenovable, Mensaje: "No hay tarifa de licencia para tu edad en tu federación. Escribe a la FEP.");
        }

        var fp = Texto.Limpio(d!.FormaPago)?.ToUpperInvariant();
        if (fp is not ("P" or "T"))
        {
            return Mal("Elige cómo pagar: con tarjeta o por transferencia.");
        }

        if (fp == "P" && !ConTarjeta)
        {
            return new(EstadoAltaLicencia.NoDisponible, Mensaje: "Ahora mismo no se puede pagar con tarjeta: paga por transferencia.");
        }

        string? extension = null;
        if (fp == "T")
        {
            if (justificante is not { Length: > 0 })
            {
                return Mal("Adjunta el justificante de la transferencia (PDF, JPG o PNG).");
            }

            if (justificante.Length > MaximoJustificante)
            {
                return Mal($"El justificante no puede pasar de {MaximoJustificante / 1024 / 1024} MB.");
            }

            extension = InscripcionEmpresa.ExtensionJustificante(justificante);
            if (extension is null)
            {
                return Mal("El justificante tiene que ser un PDF, JPG o PNG.");
            }
        }

        var precio = tarifa!.Precio;
        var r = new RenovacionJugador(l.IdFicha, l.Licencia, Anio, precio, Corto(Texto.Limpio(tarifa.Texto) ?? "", 50), fp, l.Federacion ?? 0);
        Func<Task<string>>? guardar = null;
        if (fp == "T")
        {
            var archivo = string.Create(CultureInfo.InvariantCulture, $"licencia-{l.Licencia}-{Anio}-justificante.{extension}");
            guardar = async () =>
            {
                await documentos.GuardarAsync(archivo, justificante!, ct).ConfigureAwait(false);
                return archivo;
            };
        }

        var pedido = await repositorio.RenovarJugadorAsync(r, guardar, ct).ConfigureAwait(false);
        var nombre = NombreDe(l.Nombre, l.Apellido1, l.Apellido2);
        var concepto = Corto($"Licencia de jugador {Anio} · {l.Licencia.ToString(CultureInfo.InvariantCulture)}", 125);
        return new(EstadoAltaLicencia.Hecha, new LicenciaPedidaDto(
            Jugador, l.Licencia, Temporada, nombre, concepto, precio, fp, fp == "P" ? Formulario(pedido, precio, concepto) : null));
    }

    /// <summary>Formulario de la licencia de silla: tarifas de la temporada.</summary>
    public async Task<FormularioSillaDto> FormularioSillaAsync(CancellationToken ct)
    {
        var tarifas = await repositorio.TarifasSillaAsync(Anio, ct).ConfigureAwait(false);
        var lista = tarifas.Where(t => t.Precio is > 0)
            .Select(t => new TarifaSillaDto(Texto.Limpio(t.Texto) ?? "Licencia de silla", t.AnoInicial, t.AnoFinal, t.Precio!.Value)).ToList();
        return new(Temporada, ConTarjeta && lista.Count > 0, lista);
    }

    /// <summary>Alta o renovación de la licencia de pádel en silla, con tarjeta.</summary>
    public async Task<RespuestaAltaLicencia> PedirSillaAsync(LicenciaSillaDto? d, CancellationToken ct)
    {
        if (!ConTarjeta)
        {
            return new(EstadoAltaLicencia.NoDisponible, Mensaje: "Ahora mismo no se puede pedir la licencia de silla en la web.");
        }

        if (d is null)
        {
            return Mal("Faltan los datos.");
        }

        var dni = Documento(d.Dni);
        var nombre = Campo(d.Nombre, 50)?.ToUpperInvariant();
        var ap1 = Campo(d.Apellido1, 50)?.ToUpperInvariant();
        var ap2 = Campo(d.Apellido2, 50)?.ToUpperInvariant() ?? "";
        var genero = Texto.Limpio(d.Genero)?.ToUpperInvariant();
        if (dni.Length is < 5 or > 15 || nombre is null || ap1 is null)
        {
            return Mal("Escribe el DNI o NIE, el nombre y los apellidos.");
        }

        if (genero is not ("M" or "F"))
        {
            return Mal("Indica el género.");
        }

        var hoy = reloj.HoyMadrid;
        if (d.FechaNacimiento is not { } nacimiento || nacimiento > hoy || nacimiento.Year < hoy.Year - 110)
        {
            return Mal("La fecha de nacimiento no es válida.");
        }

        if (d.Funcionalidad is not (>= 1 and <= 4))
        {
            return Mal("Indica la clase funcional (de 1 a 4).");
        }

        if (d.Nacionalidad is not > 0 || d.Comunidad is not > 0 || d.Provincia is not > 0)
        {
            return Mal("Indica la nacionalidad, la comunidad y la provincia.");
        }

        var domicilio = Campo(d.Domicilio, 150);
        var localidad = Campo(d.Localidad, 100);
        var cp = Campo(d.Cp, 10);
        var telefono = Campo(d.Telefono, 30);
        var email = Campo(d.Email, 150);
        if (domicilio is null || localidad is null || cp is null)
        {
            return Mal("Escribe el domicilio, la localidad y el código postal.");
        }

        if (telefono is null || telefono.Count(char.IsDigit) < 9 || email is null || !EmailValido(email))
        {
            return Mal("Escribe un teléfono y un email válidos.");
        }

        if (!d.AceptaCondiciones)
        {
            return Mal("Tienes que aceptar las condiciones y la política de privacidad.");
        }

        var tarifa = await repositorio.TarifaAsync(0, "S", nacimiento.Year, Anio, ct).ConfigureAwait(false);
        if (tarifa is not { Precio: > 0 })
        {
            return new(EstadoAltaLicencia.NoRenovable, Mensaje: "No hay tarifa de licencia de silla para tu edad esta temporada. Escribe a la FEP.");
        }

        // Quién es (Licencias_Intro.asp): por el DNI con sus datos; el mismo DNI con otros datos, u otra ficha con los mismos
        // datos y otro DNI, no se resuelve aquí (Licencias_ErrorLicencia.asp).
        var fichas = await repositorio.FichasSillaAsync(dni, nombre, ap1, ap2, nacimiento, ct).ConfigureAwait(false);
        var conDni = fichas.Where(f => Documento(f.Dni) == dni).ToList();
        FichaSillaFila? ficha = null;
        if (conDni.Count > 0)
        {
            ficha = conDni.FirstOrDefault(f => Igual(f.Nombre, nombre) && Igual(f.Apellido1, ap1) && Igual(f.Apellido2, ap2)
                && f.FechaNac is { } fn && DateOnly.FromDateTime(fn) == nacimiento);
            if (ficha is null)
            {
                return Mal("Ese DNI ya consta en la federación con otro nombre o fecha de nacimiento. Escribe a la FEP para corregirlo.");
            }
        }
        else if (fichas.Count > 0)
        {
            return Mal("Ya constas en la federación con otro DNI. Escribe a la FEP para corregirlo.");
        }

        if (ficha is not null && await repositorio.LicenciaSillaAsync(ficha.IdFicha, Anio, ct).ConfigureAwait(false) is { } ya
            && (Texto.Limpio(ya.Tramitado)?.ToUpperInvariant() == "S" || Texto.Limpio(ya.Estado)?.ToUpperInvariant() is "PA" or "RE"))
        {
            return new(EstadoAltaLicencia.NoRenovable, Mensaje: $"Tu licencia de silla de {Anio} ya está renovada.");
        }

        var nacionalidad = d.Nacionalidad.Value;
        var espanol = nacionalidad == Espana;
        var nueva = new NuevaLicenciaSilla(
            ficha?.IdFicha, ficha?.LicenciaSilla is > 0 ? ficha.LicenciaSilla : null, Anio, tarifa.Precio, Corto(Texto.Limpio(tarifa.Texto) ?? "", 50),
            dni, nombre, ap1, ap2, genero, nacimiento, Edad(nacimiento, hoy) < 18, nacionalidad, espanol,
            espanol || Comunitarios.Contains(nacionalidad), espanol || d.Residente, d.Comunidad.Value, d.Provincia.Value, domicilio,
            localidad, cp, telefono, email, d.Funcionalidad.Value);
        var (licencia, pedido) = await repositorio.GuardarSillaAsync(nueva, ct).ConfigureAwait(false);
        var concepto = Corto($"Licencia de pádel en silla {Anio} · SR{licencia.ToString(CultureInfo.InvariantCulture)}", 125);
        await AvisarSillaAsync(nueva, licencia, ct).ConfigureAwait(false);
        return new(EstadoAltaLicencia.Hecha, new LicenciaPedidaDto(
            Silla, licencia, Temporada, NombreDe(nombre, ap1, ap2), concepto, tarifa.Precio, "P", Formulario(pedido, tarifa.Precio, concepto),
            nueva.Licencia is null));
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

        if (!int.TryParse(FirmaRedsys.Valor(valores, "Ds_Order"), NumberStyles.None, CultureInfo.InvariantCulture, out var pedido) || pedido <= 0
            || await repositorio.PorPedidoAsync(pedido, ct).ConfigureAwait(false) is not { } p)
        {
            return new(EstadoPagoInscripcion.NoExiste);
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
                await repositorio.MarcarPagadoAsync(p, pedido, ct).ConfigureAwait(false);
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

    private Task<TarifaEncontrada?> TarifaJugadorAsync(LicenciaJugadorFila l, CancellationToken ct) =>
        l.FechaNac is { } fn && l.Federacion is { } fed
            ? repositorio.TarifaAsync(fed, "J", fn.Year, null, ct)
            : Task.FromResult<TarifaEncontrada?>(null);

    /// <summary>renovable, renovada, federacion o sin-tarifa (Licencias_TuLicenciaOk.asp).</summary>
    private string Situacion(LicenciaJugadorFila l, TarifaEncontrada? tarifa)
    {
        var deEsteAnio = Texto.Limpio(l.Anio) == Anio;
        if (deEsteAnio && (Texto.Limpio(l.Tramitado)?.ToUpperInvariant() == "S" || Texto.Limpio(l.Estado)?.ToUpperInvariant() is "PA" or "RE"))
        {
            return "renovada";
        }

        if (Texto.Limpio(l.GestInd)?.ToUpperInvariant() == "S")
        {
            return "federacion";
        }

        return tarifa is { Precio: > 0 } ? "renovable" : "sin-tarifa";
    }

    private async Task AvisarSillaAsync(NuevaLicenciaSilla s, int licencia, CancellationToken ct)
    {
        if (Texto.Limpio(opciones.EmailAvisos) is not { } para || !correo.Configurado)
        {
            return;
        }

        var inv = CultureInfo.InvariantCulture;
        var t = new StringBuilder()
            .AppendLine(inv, $"{(s.Licencia is null ? "Alta" : "Renovación")} de licencia de pádel en silla {s.Anio}: SR{licencia} (pendiente del pago con tarjeta)")
            .AppendLine(inv, $"Nombre: {NombreDe(s.Nombre, s.Apellido1, s.Apellido2)}")
            .AppendLine(inv, $"DNI: {s.Dni} · Género: {(s.Genero == "M" ? "Masculino" : "Femenino")} · Nacimiento: {s.FechaNacimiento:dd/MM/yyyy}")
            .AppendLine(inv, $"Clase funcional: {s.Funcionalidad} · Categoría: {s.Categoria} · Precio: {s.Precio:0.00} €")
            .AppendLine(inv, $"Domicilio: {s.Domicilio}, {s.Cp} {s.Localidad}")
            .AppendLine(inv, $"Teléfono: {s.Telefono} · Email: {s.Email}");
        try
        {
            await correo.EnviarAsync(new CorreoSaliente(para, s.Email, $"Licencia de silla SR{licencia}", t.ToString()), ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // El aviso es informativo: la licencia ya está guardada.
        }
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

    private static string? Campo(string? valor, int maximo) =>
        Texto.Limpio(valor) is { } v ? (v.Length > maximo ? v[..maximo] : v).Replace('\r', ' ').Replace('\n', ' ') : null;

    private static string Documento(string? valor) => new string((valor ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

    private static bool EmailValido(string email) =>
        email.Length <= 150 && MailAddress.TryCreate(email, out var m) && m.Address == email && email.Contains('.', StringComparison.Ordinal);

    private static bool Igual(string? a, string? b) =>
        string.Compare(Texto.Limpio(a) ?? "", Texto.Limpio(b) ?? "", CultureInfo.GetCultureInfo("es-ES"),
            CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) == 0;

    private static int Edad(DateOnly nacimiento, DateOnly hoy) => hoy.Year - nacimiento.Year - (hoy < nacimiento.AddYears(hoy.Year - nacimiento.Year) ? 1 : 0);

    private static int? Entero(string? texto) =>
        int.TryParse(Texto.Limpio(texto), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;

    private static string NombreDe(string? nombre, string? ap1, string? ap2) =>
        string.Join(' ', new[] { nombre, ap1, ap2 }.Select(Texto.Limpio).Where(x => x is not null));
}
