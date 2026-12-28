using System.Globalization;
using System.Text;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Federación con clave en un torneo por parejas (<c>SFEP_TorneosEquipos_Acesso</c>).</summary>
public sealed record FederacionConClaveFila(int Id, string? Nombre, string? Clave);

/// <summary>Inscripción buscada por su código para pagarla.</summary>
/// <param name="Cuenta">Ya cuenta como inscrita (<c>Borrado = 'N'</c>) o consta su pago.</param>
/// <param name="EnRevision">Redsys cobró otro importe: no se vuelve a cobrar, lo mira la FEP.</param>
public sealed record PendienteCopaFila(
    int Id, string? Genero, string? Categoria, IReadOnlyList<int> Licencias, IReadOnlyList<string> Jugadores, bool Cuenta, bool EnRevision);

/// <summary>Copa por parejas: las claves de las federaciones y las inscripciones que esperan el pago.</summary>
public interface ICopaParejasRepository
{
    /// <summary>Federaciones autonómicas con clave en el torneo, por nombre. Ninguna: no es una Copa.</summary>
    Task<IReadOnlyList<FederacionConClaveFila>> FederacionesAsync(int idTorneo, CancellationToken ct);

    /// <summary>La inscripción de ese torneo con ese código; <c>null</c> si no la hay.</summary>
    Task<PendienteCopaFila?> PorCodigoAsync(int idTorneo, string codigo, CancellationToken ct);

    /// <summary>
    /// Las parejas que han inscrito las federaciones y no han pagado (Camp_Parejas_Copa_Inscritos.asp), de la última a la
    /// primera. Sin las que tienen a alguno de los dos en otra inscripción que ya cuenta, que no se cobrarían.
    /// </summary>
    Task<IReadOnlyList<InscripcionPendienteFila>> PendientesAsync(int idTorneo, CancellationToken ct);

    /// <summary>
    /// El pedido con el que se paga: el que ya tenía o, si Redsys lo rechazó, uno nuevo. <c>null</c> si ya no está pendiente.
    /// </summary>
    Task<InscripcionGuardada?> PrepararPagoAsync(int id, CancellationToken ct);
}

/// <summary>
/// Copa por parejas (antes Camp_Parejas_Copa.asp y Camp_Parejas_Copa_intro.asp): inscribe la federación, con su clave en el
/// torneo, y los jugadores pagan después con el enlace que reciben por email. La web antigua la reconocía por un número de
/// torneo fijo (20255); aquí lo es cualquier torneo por parejas en el que la FEP haya dado claves a las federaciones (o del
/// circuito COPA, que no se abre hasta que las haya). La clave
/// es la que comprobaba el ASP y tiene el límite de intentos de la Copa por equipos. A diferencia del ASP, se miran el plazo al
/// guardar y el DNI y la fecha de nacimiento, como en los demás torneos.
/// </summary>
public sealed partial class AltaInscripcionPareja
{
    private const int MaximoCodigoInscripcion = 40;

    /// <summary>Motivo de la Copa en la que la FEP aún no ha dado las claves: no se abre a cualquiera mientras tanto.</summary>
    private const string SinClaves = "sin-claves";

    private static bool CircuitoCopa(string? modalidad, string? circuito) =>
        !EsMenores(modalidad) && Texto.Limpio(circuito)?.ToUpperInvariant() is "COPA" or "COPA1";

    private static string? FaltanClaves(TorneoAltaFila t, IReadOnlyList<FederacionConClaveFila> federaciones) =>
        federaciones.Count == 0 && CircuitoCopa(t.ModalidadTorneo, t.Circuito) ? SinClaves : null;

    /// <summary>Para la ficha: si a las parejas de este torneo (que se inscribe aquí) las inscribe su federación.</summary>
    public static async Task<bool> EsCopaAsync(ICopaParejasRepository copa, int idTorneo, string? modalidad, string? circuito, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(copa);
        return CircuitoCopa(modalidad, circuito)
            || (!EsMenores(modalidad) && (await copa.FederacionesAsync(idTorneo, ct).ConfigureAwait(false)).Any(f => Texto.Limpio(f.Clave) is not null));
    }

    private async Task<IReadOnlyList<FederacionConClaveFila>> FederacionesCopaAsync(TorneoAltaFila t, CancellationToken ct) =>
        copa is null || EsMenores(t.ModalidadTorneo) || !TipoAdmitido(t.IdFederacion, t.TipoTorneo, t.ModalidadTorneo, t.Circuito, t.Liga)
            ? []
            : [.. (await copa.FederacionesAsync(t.IdTorneo, ct).ConfigureAwait(false)).Where(f => Texto.Limpio(f.Clave) is not null)];

    private static IReadOnlyList<FederacionCopaDto>? Opciones(IReadOnlyList<FederacionConClaveFila> federaciones) =>
        federaciones.Count == 0 ? null
            : [.. federaciones.DistinctBy(f => f.Id).Select(f => new FederacionCopaDto(f.Id, NombreFederacion(f)))];

    private static string NombreFederacion(FederacionConClaveFila f) =>
        Texto.Limpio(f.Nombre) ?? string.Create(CultureInfo.InvariantCulture, $"Federación {f.Id}");

    /// <summary>Qué le pasa a la federación o a la clave escritas; <c>null</c> si son buenas.</summary>
    private string? ErrorClave(int idTorneo, IReadOnlyList<FederacionConClaveFila> federaciones, InscribirParejaDto p)
    {
        var suyas = federaciones.Where(f => f.Id == p.IdFederacion).ToList();
        if (suyas.Count == 0)
        {
            return "Elige la federación que inscribe a la pareja.";
        }

        var clave = p.ClaveFederacion?.Trim();
        if (string.IsNullOrEmpty(clave) || clave.Length > EliminacionEquipo.MaximoCodigo)
        {
            return "Escribe la clave de la federación en este torneo.";
        }

        if (intentos?.Intentos.Bloqueada(idTorneo) == true)
        {
            return $"Demasiados intentos equivocados. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos.";
        }

        if (suyas.Any(f => EliminacionEquipo.Igual(clave, f.Clave)))
        {
            return null;
        }

        intentos?.Intentos.Fallo(idTorneo);
        return "La clave no es la de esta federación en este torneo.";
    }

    /// <summary>Pago de una pareja inscrita por su federación, con el código del email: lo que hay que mandar a Redsys.</summary>
    public async Task<RespuestaAltaInscripcion> PagarConCodigoAsync(int idTorneo, string? codigo, CancellationToken ct)
    {
        var escrito = codigo?.Trim();
        if (copa is null || idTorneo < 1 || string.IsNullOrEmpty(escrito) || escrito.Length > MaximoCodigoInscripcion
            || await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t || !Visible(t)
            || (await FederacionesCopaAsync(t, ct).ConfigureAwait(false)).Count == 0
            || await copa.PorCodigoAsync(idTorneo, escrito, ct).ConfigureAwait(false) is not { } pareja)
        {
            return SinPendiente();
        }

        if (pareja.Cuenta)
        {
            return new(EstadoAltaInscripcion.NoDisponible, Mensaje: "Esta inscripción ya está pagada.", Motivo: "pagada");
        }

        var desgloses = await DesglosesAsync(idTorneo, ct).ConfigureAwait(false);
        if (Motivo(t, desgloses) is { } motivo)
        {
            return new(EstadoAltaInscripcion.NoDisponible, Mensaje: motivo switch
            {
                TorneoCancelado.Motivo => TorneoCancelado.SinPagos,
                "cerrada" => "La inscripción de este torneo está cerrada: ya no se puede pagar por la web. Ponte en contacto con tu federación.",
                _ => "Ahora mismo no se puede pagar por la web. Ponte en contacto con la FEP.",
            }, Motivo: motivo);
        }

        // Si se inscribió dos veces a la pareja (o a uno con otro) y la otra ya cuenta, esta no se cobra.
        var genero = Texto.Requerido(pareja.Genero).ToUpperInvariant();
        foreach (var licencia in pareja.Licencias)
        {
            if (await repositorio.YaInscritoAsync(idTorneo, licencia, genero, ct).ConfigureAwait(false))
            {
                return new(EstadoAltaInscripcion.NoDisponible,
                    Mensaje: "Alguno de los dos ya está inscrito/a en este torneo con otra inscripción pagada. Ponte en contacto con tu federación.", Motivo: "ya-inscrito");
            }
        }

        var categoria = Texto.Limpio(pareja.Categoria) ?? Categoria;
        var cuota = desgloses.FirstOrDefault(d => string.Equals(Texto.Limpio(d.Tipo), categoria, StringComparison.OrdinalIgnoreCase)
            && Texto.Limpio(d.Genero)?.ToUpperInvariant() == genero)?.Cuota ?? 0;
        if (pareja.EnRevision || cuota <= 0 || pareja.Jugadores.Count == 0)
        {
            return new(EstadoAltaInscripcion.NoDisponible, Mensaje: "Esta inscripción no se puede pagar por la web. Ponte en contacto con la FEP.", Motivo: "revision");
        }

        if (await copa.PrepararPagoAsync(pareja.Id, ct).ConfigureAwait(false) is not { } guardada)
        {
            return SinPendiente();
        }

        var importe = cuota * pareja.Jugadores.Count;
        var torneo = Texto.Limpio(t.Torneo) ?? "Torneo";
        return new(EstadoAltaInscripcion.Creada, new InscripcionParejaCreadaDto(
            pareja.Id, idTorneo, torneo, NombreCategoria(categoria, genero), pareja.Jugadores, importe,
            Pago(guardada, importe, $"{torneo}-{pareja.Id.ToString(CultureInfo.InvariantCulture)}")));
    }

    private static RespuestaAltaInscripcion SinPendiente() =>
        new(EstadoAltaInscripcion.NoExiste, Mensaje: "No hay ninguna inscripción pendiente de pago con ese código en este torneo.");

    /// <summary>
    /// Avisa a los jugadores de que su federación los ha inscrito y de que falta el pago, con el enlace (el email de
    /// Camp_Parejas_Copa_intro.asp). <c>false</c> si no se ha podido mandar.
    /// </summary>
    private async Task<bool> AvisarPagoAsync(
        string federacion, TorneoAltaFila t, NuevaInscripcionPareja n, InscripcionGuardada g, decimal importe, CancellationToken ct)
    {
        var emails = new[] { n.Jugador1.Email, n.Jugador2?.Email }.OfType<string>().Where(EmailValido)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (emails.Count == 0 || !correo.Configurado)
        {
            return false;
        }

        var inv = CultureInfo.InvariantCulture;
        var torneo = Texto.Limpio(t.Torneo) ?? "Torneo";
        var web = pago.UrlWeb!.EndsWith('/') ? pago.UrlWeb : pago.UrlWeb + "/";
        var jugadores = new[] { n.Jugador1, n.Jugador2 }.OfType<JugadorNuevo>().Select(j => NombreCompleto(j.Ficha));
        var s = new StringBuilder()
            .AppendLine(inv, $"{federacion} os ha inscrito en el torneo {torneo}")
            .AppendLine()
            .AppendLine("PARA QUE LA INSCRIPCIÓN SEA VÁLIDA TENÉIS QUE PAGARLA. Se paga una vez por la pareja, con tarjeta:")
            .AppendLine(inv, $"{web}inscribirse?torneo={t.IdTorneo.ToString(inv)}&codigo={Uri.EscapeDataString(g.Codigo)}")
            .AppendLine()
            .AppendLine(inv, $"Importe: {importe.ToString("0.00", Es)} €");
        if (t.FinInscripcion is { } fin)
        {
            s.AppendLine(inv, $"Se puede pagar hasta el {fin.ToString("d 'de' MMMM 'de' yyyy 'a las' HH:mm", Es)} (hora peninsular).");
        }

        s.AppendLine()
            .AppendLine(inv, $"Número de inscripción de la pareja: {g.Codigo}")
            .AppendLine(inv, $"Jugadores/as: {string.Join(" y ", jugadores)}")
            .AppendLine(inv, $"Categoría: {NombreCategoria(n.Categoria, n.Genero)}")
            .AppendLine()
            .AppendLine("Al pagar recibiréis el resguardo.");
        return await correo.EnviarAsync(new CorreoSaliente(emails[0], null, $"Falta el pago: inscripción en {torneo}", s.ToString(),
            emails.Count > 1 ? emails[1] : null), ct).ConfigureAwait(false);
    }
}
