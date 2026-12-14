using System.Globalization;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Torneo de empresas como está en <c>SFEP_Torneos</c>.</summary>
public sealed record TorneoEmpresaFila(
    int IdTorneo, string? Torneo, string? Visible, string? Empresas, string? TipoTorneo, string? ModalidadTorneo,
    DateTime? FechaInscripcion, int? IdFederacion, string? Anio);

/// <summary>Fila del desglose del torneo por género (jugadores por equipo).</summary>
public sealed record DesgloseEmpresaFila(string? Genero, int? NumJugMin, int? NumJugMax);

/// <summary>Ficha de una persona (<c>SFEP_Fichas</c>) para inscribirla en el equipo de la empresa.</summary>
public sealed record FichaEmpresaFila(
    int IdFicha, int? LicenciaJugador, string? LicenciaTecnico, string? Nombre, string? Apellido1, string? Apellido2,
    string? Dni, DateTime? FechaNac, string? Movil, string? Email);

/// <summary>Jugador ya comprobado, listo para guardar.</summary>
/// <param name="IdFicha">Ficha que ya existe (<c>null</c>: hay que crearla, con su licencia pendiente).</param>
/// <param name="Licencia">Licencia de jugador que ya tiene (<c>null</c>: hay que crearla, pendiente).</param>
public sealed record JugadorEmpresaNuevo(
    int? IdFicha, int? Licencia, string Nombre, string Apellido1, string Apellido2, string Dni, DateTime? FechaNac,
    string Telefono, string Email, string Domicilio, string Cp, string Localidad, string Talla, bool Vinculado, bool Publicidad, int Pareja);

/// <summary>Todo lo que se guarda de la inscripción de una empresa, en una transacción.</summary>
public sealed record NuevaInscripcionEmpresa(
    int IdTorneo, string Anio, string Empresa, string Cif, string Responsable, string Email, string Telefono, string Genero,
    string FormaPago, string Codigo, decimal Precio, DateTime Ahora, IReadOnlyList<JugadorEmpresaNuevo> Jugadores);

/// <summary>Inscripción guardada.</summary>
public sealed record EmpresaGuardada(int IdAcceso, int IdEquipo);

/// <summary>Inscripciones en los torneos de empresas.</summary>
public interface IInscripcionesEmpresaRepository
{
    Task<TorneoEmpresaFila?> TorneoAsync(int idTorneo, CancellationToken ct);

    Task<IReadOnlyList<DesgloseEmpresaFila>> DesgloseAsync(int idTorneo, CancellationToken ct);

    /// <summary>Fichas con esas licencias de jugador.</summary>
    Task<IReadOnlyList<FichaEmpresaFila>> FichasPorLicenciaAsync(IReadOnlyCollection<int> licencias, CancellationToken ct);

    /// <summary>Fichas con esos DNI (sin espacios, guiones ni puntos).</summary>
    Task<IReadOnlyList<FichaEmpresaFila>> FichasPorDniAsync(IReadOnlyCollection<string> dnis, CancellationToken ct);

    /// <summary>Si ese número de inscripción ya existe en el torneo.</summary>
    Task<bool> CodigoUsadoAsync(int idTorneo, string codigo, CancellationToken ct);

    /// <summary>
    /// Guarda el acceso de la empresa (con pedido de la pasarela si paga con tarjeta), el equipo, sus jugadores (creando la
    /// ficha y la licencia pendiente de quien no las tenga) y, en femenina, una inscripción por pareja. Con
    /// <paramref name="guardarJustificante"/> (transferencia) guarda el archivo dentro de la misma transacción.
    /// </summary>
    Task<EmpresaGuardada> GuardarAsync(NuevaInscripcionEmpresa e, Func<int, Task<string>>? guardarJustificante, CancellationToken ct);
}

/// <summary>Precios y límites de los torneos de empresas (sección <c>InscripcionEmpresas</c>), los del ASP por defecto.</summary>
public sealed class OpcionesInscripcionEmpresas
{
    public const string Seccion = "InscripcionEmpresas";

    public decimal PrecioEquipo { get; set; } = 150;

    public decimal PrecioJugador { get; set; } = 25;

    public decimal PrecioPareja { get; set; } = 100;

    public decimal Iva { get; set; } = 0.21m;

    /// <summary>Jugadores para cerrar un equipo masculino (8 en el ASP).</summary>
    public int MinimoJugadores { get; set; } = 8;

    /// <summary>Máximo si el desglose del torneo no lo dice.</summary>
    public int MaximoJugadores { get; set; } = 12;

    public int MaximoParejas { get; set; } = 20;

    /// <summary>Texto con la cuenta de la FEP para la transferencia.</summary>
    public string? Cuenta { get; set; }
}

/// <summary>Qué ha pasado al inscribir la empresa.</summary>
public enum EstadoInscripcionEmpresa
{
    /// <summary>Hecha (201).</summary>
    Hecha,

    /// <summary>No hay torneo de empresas con ese número (404).</summary>
    NoExiste,

    /// <summary>Inscripción cerrada (409).</summary>
    Cerrada,

    /// <summary>Faltan datos o no valen (400).</summary>
    DatosIncorrectos,
}

/// <summary>Resultado de inscribir la empresa.</summary>
public sealed record RespuestaInscripcionEmpresa(EstadoInscripcionEmpresa Estado, InscripcionEmpresaHechaDto? Valor = null, string? Mensaje = null);

/// <summary>
/// Inscripción de una empresa en un torneo de empresas (<c>Empresas='S'</c>, por equipos, no de menores): sustituye a
/// Empr_Equipos.asp, Empr_Equipos_IntroPrevia, _Jugadores, _IntroJug, _Intro, Empr_Parejas_* y Empr_Equipos_Resumen.asp. Todo
/// de una vez (sin las tablas auxiliares del ASP): la empresa, la forma de pago y sus jugadores (masculina) o parejas
/// (femenina). Precio como el ASP (150 € + 25 € por jugador, o 100 € por pareja, más IVA). Quien no tiene licencia queda
/// con su ficha y una licencia de jugador pendiente, como hacía el ASP. A diferencia de él: se comprueba en el servidor el
/// plazo, el mínimo y el máximo, que no haya repetidos, que nadie sea técnico (también con licencia y en parejas), que en
/// cada pareja haya alguien de la empresa; el número de inscripción es aleatorio seguro y no se repite; todo en una
/// transacción, y el pago con tarjeta se confirma con la firma de Redsys (página pago-equipos).
/// </summary>
public sealed class InscripcionEmpresa(
    IInscripcionesEmpresaRepository repositorio, IDocumentosPreinscripcion documentos, IEnvioCorreo correo,
    OpcionesInscripcionEmpresas opciones, OpcionesPreinscripcion preinscripcion, IReloj reloj, OpcionesPagoInscripcion? pago = null)
{
    /// <summary>Tamaño máximo del justificante de la transferencia.</summary>
    public const int MaximoJustificante = 5 * 1024 * 1024;

    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");
    private static readonly string[] Tallas = ["S", "M", "L", "XL", "XXL"];

    /// <summary>Formulario; <c>null</c> si no hay torneo de empresas con ese número.</summary>
    public async Task<FormularioEmpresaDto?> FormularioAsync(int idTorneo, CancellationToken ct)
    {
        if (await TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t)
        {
            return null;
        }

        var modalidades = await ModalidadesAsync(idTorneo, ct).ConfigureAwait(false);
        return new(idTorneo, Texto.Limpio(t.Torneo) ?? "Torneo de empresas", t.FechaInscripcion, Abierta(t), ConTarjeta(t), opciones.Iva,
            modalidades, Texto.Limpio(opciones.Cuenta));
    }

    /// <summary>Inscribe la empresa; <paramref name="justificante"/> solo con transferencia.</summary>
    public async Task<RespuestaInscripcionEmpresa> InscribirAsync(
        int idTorneo, InscribirEmpresaDto? d, byte[]? justificante, string? nombreJustificante, CancellationToken ct)
    {
        if (await TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t)
        {
            return new(EstadoInscripcionEmpresa.NoExiste, Mensaje: "No hay ningún torneo de empresas con ese número.");
        }

        if (!Abierta(t))
        {
            return new(EstadoInscripcionEmpresa.Cerrada, Mensaje: "La inscripción de este torneo está cerrada.");
        }

        if (d is null)
        {
            return Mal("Faltan los datos de la inscripción.");
        }

        // Empresa y responsable.
        var empresa = Campo(d.Empresa, 150);
        var cif = Documento(d.Cif);
        var responsable = Campo(d.Responsable, 150);
        var email = Campo(d.Email, 150);
        var telefono = Campo(d.Telefono, 30);
        if (empresa is null)
        {
            return Mal("Escribe el nombre de la empresa.");
        }

        if (cif.Length is < 8 or > 12)
        {
            return Mal("Escribe el CIF de la empresa.");
        }

        if (Campo(d.Domicilio, 200) is null || Campo(d.Cp, 10) is null || Campo(d.Localidad, 100) is null)
        {
            return Mal("Escribe el domicilio, el código postal y la localidad de la empresa.");
        }

        if (responsable is null)
        {
            return Mal("Escribe el nombre del responsable o capitán.");
        }

        if (email is null || !EmailValido(email))
        {
            return Mal("Escribe un email válido del responsable: ahí te llegará el resguardo con el número de inscripción.");
        }

        if (telefono is null || telefono.Count(char.IsDigit) < 9)
        {
            return Mal("Escribe un teléfono de contacto del responsable.");
        }

        if (!d.AceptaCondiciones)
        {
            return Mal("Tienes que confirmar que los jugadores son mayores de edad y aceptar las condiciones y la política de privacidad.");
        }

        var genero = Texto.Limpio(d.Genero)?.ToUpperInvariant();
        var modalidad = (await ModalidadesAsync(idTorneo, ct).ConfigureAwait(false)).FirstOrDefault(m => m.Genero == genero);
        if (modalidad is null)
        {
            return Mal("Elige la modalidad: masculina (equipo) o femenina (parejas).");
        }

        var formaPago = Texto.Limpio(d.FormaPago)?.ToUpperInvariant();
        if (formaPago is not ("P" or "T"))
        {
            return Mal("Elige cómo vas a pagar: con tarjeta o por transferencia.");
        }

        if (formaPago == "P" && !ConTarjeta(t))
        {
            return Mal("En este torneo no se puede pagar con tarjeta: elige transferencia y adjunta el justificante.");
        }

        if (formaPago == "T")
        {
            if (justificante is null || justificante.Length == 0)
            {
                return Mal("Adjunta el justificante de la transferencia (PDF o imagen).");
            }

            if (justificante.Length > MaximoJustificante)
            {
                return Mal($"El justificante no puede pasar de {MaximoJustificante / 1024 / 1024} MB.");
            }

            if (ExtensionJustificante(justificante) is null)
            {
                return Mal("El justificante tiene que ser un PDF, JPG o PNG.");
            }
        }

        // Jugadores.
        var (jugadores, error) = await JugadoresAsync(d.Jugadores ?? [], modalidad, ct).ConfigureAwait(false);
        if (error is not null)
        {
            return Mal(error);
        }

        var unidades = modalidad.PorParejas ? jugadores.Select(j => j.Pareja).Distinct().Count() : jugadores.Count;
        var precio = modalidad.PrecioBase + (modalidad.PrecioPorUnidad * unidades);
        var importe = ConIva(precio);
        var codigo = await CodigoNuevoAsync(idTorneo, modalidad.Genero, ct).ConfigureAwait(false);
        var ahora = reloj.AhoraMadrid.DateTime;
        var anio = Texto.Limpio(t.Anio) ?? ahora.Year.ToString(CultureInfo.InvariantCulture);
        var nueva = new NuevaInscripcionEmpresa(idTorneo, anio, empresa, cif, responsable, email, telefono, modalidad.Genero, formaPago,
            codigo, precio, ahora, jugadores);
        var guardada = await repositorio.GuardarAsync(nueva, formaPago != "T" ? null : async idAcceso =>
        {
            var archivo = string.Create(CultureInfo.InvariantCulture, $"{idAcceso}-justificante-empresa.{ExtensionJustificante(justificante!)}");
            await documentos.GuardarAsync(archivo, justificante!, ct).ConfigureAwait(false);
            return archivo;
        }, ct).ConfigureAwait(false);

        var urlPago = formaPago == "P" ? UrlPago(guardada.IdAcceso) : null;
        var enviado = correo.Configurado && await correo.EnviarAsync(
            Resguardo(Texto.Limpio(t.Torneo) ?? "el torneo", nueva, modalidad, importe, urlPago), ct).ConfigureAwait(false);
        return new(EstadoInscripcionEmpresa.Hecha, new InscripcionEmpresaHechaDto(
            guardada.IdEquipo, guardada.IdAcceso, codigo, empresa, unidades, precio, importe, formaPago, urlPago, enviado));
    }

    /// <summary>Precio con IVA, en euros con dos decimales.</summary>
    public decimal ConIva(decimal precio) => Math.Round(precio * (1 + opciones.Iva), 2, MidpointRounding.AwayFromZero);

    private async Task<TorneoEmpresaFila?> TorneoAsync(int idTorneo, CancellationToken ct) =>
        idTorneo > 0 && await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is { } t && EsDeEmpresas(t) ? t : null;

    /// <summary>Como Torneos_Previo.asp: <c>Empresas='S'</c>, <c>TipoTorneo='EQUIPOS'</c> y no de menores.</summary>
    public static bool EsDeEmpresas(TorneoEmpresaFila t) =>
        Texto.Limpio(t.Empresas)?.ToUpperInvariant() == "S"
        && Texto.Limpio(t.TipoTorneo)?.ToUpperInvariant() == "EQUIPOS"
        && Texto.Limpio(t.ModalidadTorneo)?.ToUpperInvariant() != "MENORES"
        && Texto.Limpio(t.Visible)?.ToUpperInvariant() != "N";

    private bool Abierta(TorneoEmpresaFila t) => t.FechaInscripcion is { } fin && reloj.AhoraMadrid.DateTime < fin;

    private bool ConTarjeta(TorneoEmpresaFila t) => pago is { Configurado: true } && t.IdFederacion is 0 or null;

    private async Task<IReadOnlyList<ModalidadEmpresaDto>> ModalidadesAsync(int idTorneo, CancellationToken ct)
    {
        var desglose = await repositorio.DesgloseAsync(idTorneo, ct).ConfigureAwait(false);
        int? Max(string g) => desglose.Where(x => Texto.Limpio(x.Genero)?.ToUpperInvariant() == g && x.NumJugMax is > 0).Select(x => x.NumJugMax).FirstOrDefault();
        var maxM = Math.Max(Max("M") ?? opciones.MaximoJugadores, opciones.MinimoJugadores);
        return
        [
            new("M", "Masculina (equipos)", false, opciones.MinimoJugadores, maxM, opciones.PrecioEquipo, opciones.PrecioJugador),
            new("F", "Femenina (parejas)", true, 1, opciones.MaximoParejas, 0, opciones.PrecioPareja),
        ];
    }

    private async Task<(List<JugadorEmpresaNuevo> Jugadores, string? Error)> JugadoresAsync(
        IReadOnlyList<JugadorEmpresaDto> lista, ModalidadEmpresaDto m, CancellationToken ct)
    {
        var filas = lista.Where(j => j is not null && (j.Licencia is > 0 || Texto.Limpio(j.Dni) is not null || Texto.Limpio(j.Nombre) is not null)).ToList();
        if (m.PorParejas)
        {
            var parejas = filas.GroupBy(j => j.Pareja ?? 0).ToList();
            if (parejas.Any(p => p.Key <= 0 || p.Count() != 2))
            {
                return ([], "Cada pareja tiene que tener dos jugadoras.");
            }

            if (parejas.Count < m.Minimo || parejas.Count > m.Maximo)
            {
                return ([], $"Inscribe entre {m.Minimo} y {m.Maximo} parejas.");
            }

            if (parejas.Any(p => !p.Any(j => j.Vinculado)))
            {
                return ([], "En cada pareja, al menos una jugadora tiene que estar vinculada laboralmente con la empresa.");
            }
        }
        else if (filas.Count < m.Minimo || filas.Count > m.Maximo)
        {
            return ([], $"El equipo tiene que tener entre {m.Minimo} y {m.Maximo} jugadores (ahora {filas.Count}).");
        }

        var licencias = filas.Where(j => j.Licencia is > 0).Select(j => j.Licencia!.Value).Distinct().ToList();
        var dnis = filas.Where(j => j.Licencia is not > 0).Select(j => Documento(j.Dni)).Where(x => x.Length > 0).Distinct().ToList();
        var porLicencia = licencias.Count == 0 ? new Dictionary<int, FichaEmpresaFila>()
            : (await repositorio.FichasPorLicenciaAsync(licencias, ct).ConfigureAwait(false))
                .Where(f => f.LicenciaJugador is > 0).GroupBy(f => f.LicenciaJugador!.Value).ToDictionary(g => g.Key, g => g.First());
        var porDni = dnis.Count == 0 ? new Dictionary<string, FichaEmpresaFila>(StringComparer.OrdinalIgnoreCase)
            : (await repositorio.FichasPorDniAsync(dnis, ct).ConfigureAwait(false))
                .Where(f => Texto.Limpio(f.Dni) is not null).GroupBy(f => Documento(f.Dni), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(f => f.LicenciaJugador is > 0).First(), StringComparer.OrdinalIgnoreCase);

        List<JugadorEmpresaNuevo> jugadores = [];
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < filas.Count; i++)
        {
            var j = filas[i];
            var quien = $"Jugador/a {i + 1}";
            var talla = Texto.Limpio(j.Talla)?.ToUpperInvariant();
            if (talla is null || !Tallas.Contains(talla))
            {
                return ([], $"{quien}: elige la talla de camiseta.");
            }

            FichaEmpresaFila? f;
            if (j.Licencia is > 0 and var lic)
            {
                if (!porLicencia.TryGetValue(lic, out f))
                {
                    return ([], $"{quien}: no hay ningún jugador/a con la licencia {lic}.");
                }
            }
            else
            {
                var dni = Documento(j.Dni);
                if (dni.Length is < 6 or > 12 || Campo(j.Nombre, 100) is null || Campo(j.Apellido1, 100) is null || Campo(j.Apellido2, 100) is null)
                {
                    return ([], $"{quien}: escribe su número de licencia o, si no tiene, su DNI, nombre y apellidos.");
                }

                if (j.FechaNacimiento is not { } nac || nac.Year < 1920 || nac > DateOnly.FromDateTime(reloj.AhoraMadrid.DateTime).AddYears(-18))
                {
                    return ([], $"{quien}: escribe su fecha de nacimiento (tiene que ser mayor de edad).");
                }

                if (Campo(j.Email, 150) is not { } em || !EmailValido(em) || Campo(j.Telefono, 30) is not { } tel || tel.Count(char.IsDigit) < 9)
                {
                    return ([], $"{quien}: escribe su email y su teléfono.");
                }

                f = porDni.GetValueOrDefault(dni);
            }

            if (Texto.Limpio(f?.LicenciaTecnico) is { } tec && tec != "0")
            {
                return ([], $"{quien}: está en el Registro Nacional de Técnicos y por normativa no puede participar.");
            }

            var clave = f is not null ? "F" + f.IdFicha.ToString(CultureInfo.InvariantCulture) : "D" + Documento(j.Dni);
            if (!vistos.Add(clave))
            {
                return ([], $"{quien} está repetido/a.");
            }

            jugadores.Add(f is not null
                ? new JugadorEmpresaNuevo(f.IdFicha, f.LicenciaJugador is > 0 ? f.LicenciaJugador : null,
                    Texto.Limpio(f.Nombre) ?? Campo(j.Nombre, 100) ?? "", Texto.Limpio(f.Apellido1) ?? Campo(j.Apellido1, 100) ?? "",
                    Texto.Limpio(f.Apellido2) ?? Campo(j.Apellido2, 100) ?? "", Documento(f.Dni), f.FechaNac,
                    Texto.Limpio(f.Movil) ?? Campo(j.Telefono, 30) ?? "", Texto.Limpio(f.Email) ?? Campo(j.Email, 150) ?? "",
                    "", "", "", talla, j.Vinculado, j.Publicidad, j.Pareja ?? 0)
                : new JugadorEmpresaNuevo(null, null, Campo(j.Nombre, 100)!.ToUpperInvariant(), Campo(j.Apellido1, 100)!.ToUpperInvariant(),
                    Campo(j.Apellido2, 100)!.ToUpperInvariant(), Documento(j.Dni), j.FechaNacimiento!.Value.ToDateTime(TimeOnly.MinValue),
                    Campo(j.Telefono, 30)!, Campo(j.Email, 150)!, Campo(j.Domicilio, 200) ?? "", Campo(j.Cp, 10) ?? "", Campo(j.Localidad, 100) ?? "",
                    talla, j.Vinculado, j.Publicidad, j.Pareja ?? 0));
        }

        // En parejas, en el orden de las parejas.
        return (m.PorParejas ? [.. jugadores.OrderBy(x => x.Pareja)] : jugadores, null);
    }

    private string UrlPago(int idAcceso)
    {
        var web = pago?.UrlWeb is { Length: > 0 } u ? (u.EndsWith('/') ? u : u + "/") : "https://www.padelfederacion.es/";
        return web + "pago-equipos?empresa=" + idAcceso.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Como el ASP: torneo-género-número, pero con un número aleatorio seguro y sin repetir en el torneo.</summary>
    private async Task<string> CodigoNuevoAsync(int idTorneo, string genero, CancellationToken ct)
    {
        for (var i = 0; ; i++)
        {
            var codigo = string.Create(CultureInfo.InvariantCulture, $"{idTorneo}-{genero}-{RandomNumberGenerator.GetInt32(100_000, 1_000_000)}");
            if (i >= 9 || !await repositorio.CodigoUsadoAsync(idTorneo, codigo, ct).ConfigureAwait(false))
            {
                return codigo;
            }
        }
    }

    private static RespuestaInscripcionEmpresa Mal(string mensaje) => new(EstadoInscripcionEmpresa.DatosIncorrectos, Mensaje: mensaje);

    private static string? Campo(string? valor, int maximo) =>
        Texto.Limpio(valor) is { } v ? (v.Length > maximo ? v[..maximo] : v).Replace('\r', ' ').Replace('\n', ' ') : null;

    /// <summary>DNI o CIF sin espacios, guiones ni puntos, en mayúsculas (como el ASP).</summary>
    private static string Documento(string? valor) => new string((valor ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

    private static bool EmailValido(string email) =>
        email.Length <= 150 && MailAddress.TryCreate(email, out var m) && m.Address == email && email.Contains('.', StringComparison.Ordinal);

    /// <summary>pdf, jpg o png según los primeros bytes; <c>null</c> si no es ninguno.</summary>
    internal static string? ExtensionJustificante(byte[] c) =>
        PreinscripcionClub.EsPdf(c) ? "pdf"
        : c.Length > 3 && c[0] == 0xFF && c[1] == 0xD8 && c[2] == 0xFF ? "jpg"
        : c.Length > 8 && c[0] == 0x89 && c[1] == 0x50 && c[2] == 0x4E && c[3] == 0x47 ? "png"
        : null;

    private CorreoSaliente Resguardo(string torneo, NuevaInscripcionEmpresa e, ModalidadEmpresaDto m, decimal importe, string? urlPago)
    {
        var inv = CultureInfo.InvariantCulture;
        var t = new StringBuilder()
            .AppendLine(inv, $"Inscripción del equipo {e.Empresa}")
            .AppendLine(inv, $"Torneo: {torneo} · {m.Nombre}")
            .AppendLine()
            .AppendLine(inv, $"NÚMERO DE INSCRIPCIÓN: {e.Codigo}")
            .AppendLine("Guárdalo: con él puedes modificar el equipo hasta el cierre de la inscripción, en «Equipos inscritos» del torneo.")
            .AppendLine()
            .AppendLine(inv, $"Responsable: {e.Responsable} · {e.Telefono} · {e.Email}")
            .AppendLine()
            .AppendLine(m.PorParejas ? "Parejas:" : "Integrantes:");
        foreach (var g in e.Jugadores.GroupBy(j => m.PorParejas ? j.Pareja : 0))
        {
            if (m.PorParejas)
            {
                t.AppendLine(inv, $"  - Pareja {g.Key}: {string.Join(" / ", g.Select(Nombre))}");
            }
            else
            {
                foreach (var j in g)
                {
                    t.AppendLine(inv, $"  - {Nombre(j)}");
                }
            }
        }

        t.AppendLine()
            .AppendLine(inv, $"Importe: {importe.ToString("0.00", Es)} € (IVA incluido)");
        if (urlPago is not null)
        {
            t.AppendLine("Si aún no lo has hecho, paga la inscripción con tarjeta aquí:").AppendLine(urlPago);
        }
        else
        {
            t.AppendLine("Forma de pago: transferencia. La federación revisará el justificante.");
        }

        var copia = Texto.Limpio(preinscripcion.EmailCompeticion);
        return new CorreoSaliente(e.Email, copia, $"Resguardo inscripción Equipo: {torneo}", t.ToString(),
            copia is not null && !string.Equals(copia, e.Email, StringComparison.OrdinalIgnoreCase) ? copia : null);

        static string Nombre(JugadorEmpresaNuevo j) =>
            (j.Licencia is { } l ? l.ToString(CultureInfo.InvariantCulture) + " - " : "") + $"{j.Nombre} {j.Apellido1} {j.Apellido2}".Trim();
    }
}
