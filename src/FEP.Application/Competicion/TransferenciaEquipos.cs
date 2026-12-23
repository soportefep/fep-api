using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>
/// Pago por transferencia de la cuota de un equipo y de los equipos de una federación en la Copa (antes
/// Copa_AbonoFed_Subir.asp): el justificante se guarda con los demás documentos de torneos, se anota en el equipo
/// (<c>ArchivoTransferencia</c>, que la gestión enseña y ya cuenta como pagado) y lo recibe competición por email. A diferencia
/// del ASP, hace falta el código del equipo o la clave de la federación: si no, cualquiera podría darlos por pagados; y en la
/// Copa solo se anotan los equipos marcados, no todos los de la federación.
/// </summary>
public sealed class TransferenciaEquipos(
    IPagosEquiposRepository repositorio, PagoEquipos pagos, IInscripcionesEquiposRepository inscripciones, IntentosCodigoEquipo intentosEquipo,
    IntentosClaveClub intentosClave, IDocumentosPreinscripcion documentos, IEnvioCorreo correo, OpcionesPreinscripcion opciones, IReloj reloj)
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    private static readonly RespuestaTransferencia YaPagado = new(EstadoPreinscripcion.Cerrada,
        Mensaje: "Ya está pagado o ya tenemos su justificante. No hace falta mandarlo otra vez.", Motivo: "ya-pagado");

    private static readonly RespuestaTransferencia Cancelado = new(EstadoPreinscripcion.Cerrada,
        Mensaje: TorneoCancelado.SinPagos, Motivo: TorneoCancelado.Motivo);

    private static readonly RespuestaTransferencia NoDisponible = new(EstadoPreinscripcion.Cerrada, Motivo: "no-disponible",
        Mensaje: "Este pago no se puede hacer por transferencia desde la web. Ponte en contacto con la FEP.");

    /// <summary>Cómo está la cuota de un equipo; <c>null</c> si no existe o no tiene cuota.</summary>
    public async Task<PagoPendienteDto?> EquipoPendienteAsync(int idEquipo, CancellationToken ct) =>
        idEquipo > 0 && await repositorio.EquipoAsync(idEquipo, ct).ConfigureAwait(false) is { Cuota: > 0 } e
            ? new(e.IdEquipo, e.IdTorneo, Torneo(e.Torneo), Nombre(e), e.Cuota.Value,
                PagoEquipos.EsPagado(e.ResultadoTpv) ? "pagada" : PagoEquipos.EquipoPagado(e.ResultadoTpv, e.Transferencia) ? "en-verificacion"
                    : TorneoCancelado.Es(e.Torneo) ? TorneoCancelado.Motivo : "pendiente",
                e.IdFederacion is 0 && !TorneoCancelado.Es(e.Torneo) ? pagos.Cuenta : null, pagos.SePuedePagar(e))
            : null;

    /// <summary>Paga por transferencia la cuota de un equipo, con su código y el justificante.</summary>
    public async Task<RespuestaTransferencia> EquipoAsync(int idEquipo, string? codigo, byte[]? justificante, CancellationToken ct)
    {
        if (idEquipo <= 0 || await repositorio.EquipoAsync(idEquipo, ct).ConfigureAwait(false) is not { Cuota: > 0 } e
            || await inscripciones.EquipoAsync(idEquipo, ct).ConfigureAwait(false) is not { } inscripcion)
        {
            return new(EstadoPreinscripcion.NoExiste, Mensaje: "No hay ningún equipo con una cuota que pagar con ese número.");
        }

        if (PagoEquipos.EquipoPagado(e.ResultadoTpv, e.Transferencia))
        {
            return YaPagado;
        }

        if (TorneoCancelado.Es(e.Torneo))
        {
            return Cancelado;
        }

        if (e.IdFederacion is not 0 || pagos.Cuenta is null)
        {
            return NoDisponible;
        }

        if (ErrorClave(intentosEquipo.Intentos, idEquipo, codigo, [inscripcion.Codigo], "el código del equipo", "El código no es el de este equipo.") is { } malCodigo)
        {
            return malCodigo;
        }

        var nombre = Nombre(e);
        return await GuardarAsync(e.IdTorneo, [(e.IdEquipo, e.Cuota.Value)], Id(idEquipo), justificante,
            new(e.IdEquipo, e.IdTorneo, Torneo(e.Torneo), nombre, e.Cuota.Value, false), $"Cuota del equipo {nombre}", [nombre], null, ct).ConfigureAwait(false);
    }

    /// <summary>Paga por transferencia los equipos marcados de una federación en la Copa, con la clave de la federación.</summary>
    public async Task<RespuestaTransferencia> CopaAsync(int idTorneo, PagarCopaDto? peticion, string? clave, byte[]? justificante, CancellationToken ct)
    {
        var (copa, marcados, fallo) = await pagos.MarcadosAsync(idTorneo, peticion, ct).ConfigureAwait(false);
        if (copa is null)
        {
            return fallo!.Estado switch
            {
                EstadoPagoEquipos.NoExiste => new(EstadoPreinscripcion.NoExiste, Mensaje: fallo.Mensaje),
                EstadoPagoEquipos.DatosIncorrectos => new(EstadoPreinscripcion.DatosIncorrectos, Mensaje: fallo.Mensaje),
                EstadoPagoEquipos.YaPagado => new(EstadoPreinscripcion.Cerrada, Mensaje: fallo.Mensaje, Motivo: "ya-pagado"),
                _ => fallo.Mensaje == TorneoCancelado.SinPagos ? Cancelado : NoDisponible,
            };
        }

        if (copa.Cuenta is null)
        {
            return NoDisponible;
        }

        var federacion = copa.Federacion!;
        var claves = await repositorio.ClavesFederacionAsync(idTorneo, federacion.Id, ct).ConfigureAwait(false);
        if (claves.All(c => Texto.Limpio(c.Clave) is null))
        {
            return new(EstadoPreinscripcion.Cerrada, Motivo: "no-disponible",
                Mensaje: "Esta federación no tiene clave en este torneo. Ponte en contacto con la FEP.");
        }

        if (ErrorClave(intentosClave.Intentos, idTorneo, clave, claves.Select(c => c.Clave), "la clave de la federación",
            "La clave no es la de esta federación en este torneo.") is { } malClave)
        {
            return malClave;
        }

        var email = Texto.Limpio(claves.First(c => EliminacionEquipo.Igual(clave!.Trim(), c.Clave)).Email);
        var concepto = PagoEquipos.ConceptoCopa(copa, marcados.Count);
        return await GuardarAsync(idTorneo, [.. marcados.Select(m => (m.Id, m.Cuota!.Value))], $"{Id(idTorneo)}-fed{Id(federacion.Id)}", justificante,
            new(federacion.Id, idTorneo, copa.Torneo, concepto, marcados.Sum(m => m.Cuota!.Value), false), concepto,
            [.. marcados.Select(m => $"{m.Nombre} ({m.Genero})")], email, ct).ConfigureAwait(false);
    }

    private async Task<RespuestaTransferencia> GuardarAsync(
        int idTorneo, IReadOnlyList<(int, decimal)> equipos, string prefijo, byte[]? justificante, TransferenciaHechaDto hecha, string concepto,
        IReadOnlyList<string> nombres, string? email, CancellationToken ct)
    {
        if (PreinscripcionClub.ErrorJustificante(justificante) is { } mal)
        {
            return new(EstadoPreinscripcion.DatosIncorrectos, Mensaje: mal);
        }

        // Con una parte aleatoria: la carpeta se ve desde internet y el nombre no se tiene que poder adivinar.
        var archivo = $"{prefijo}-transferencia-{RandomNumberGenerator.GetHexString(12, lowercase: true)}.{PreinscripcionClub.ExtensionJustificante(justificante!)}";
        if (!await repositorio.TransferenciaAsync(
            idTorneo, equipos, archivo, reloj.AhoraMadrid.DateTime, () => documentos.GuardarAsync(archivo, justificante!, ct), ct).ConfigureAwait(false))
        {
            return YaPagado;
        }

        // Ya está guardado: el email sale aunque el navegador haya cortado.
        var competicion = Texto.Limpio(opciones.EmailCompeticion);
        var aQuienPaga = email is not null && System.Net.Mail.MailAddress.TryCreate(email, out var m) && m.Address == email;
        var para = aQuienPaga ? email : competicion;
        var enviado = para is not null && correo.Configurado && await correo.EnviarAsync(new CorreoSaliente(
            para, competicion, $"Pago por transferencia: {concepto}", Cuerpo(hecha, concepto, nombres),
            aQuienPaga && competicion is not null && !string.Equals(competicion, email, StringComparison.OrdinalIgnoreCase) ? competicion : null,
            PreinscripcionClub.Adjunto(archivo, justificante!)), CancellationToken.None).ConfigureAwait(false);
        return new(EstadoPreinscripcion.Hecha, hecha with { EmailEnviado = enviado && aQuienPaga });
    }

    private static string Cuerpo(TransferenciaHechaDto h, string concepto, IReadOnlyList<string> nombres)
    {
        var inv = CultureInfo.InvariantCulture;
        var t = new StringBuilder()
            .AppendLine(inv, $"Pago por transferencia: {concepto}")
            .AppendLine(inv, $"Torneo: {h.Torneo}")
            .AppendLine(inv, $"Importe: {h.Importe.ToString("0.##", Es)} €")
            .AppendLine()
            .AppendLine("Equipos:");
        foreach (var n in nombres)
        {
            t.AppendLine(inv, $"  - {n}");
        }

        return t.AppendLine().AppendLine("El justificante va adjunto. La federación comprobará la transferencia.").ToString();
    }

    /// <summary>Qué le pasa al código o la clave escrita (con el límite de intentos); <c>null</c> si es buena.</summary>
    private static RespuestaTransferencia? ErrorClave(
        IntentosClave intentos, int id, string? escrita, IEnumerable<string?> guardadas, string que, string noEs)
    {
        static RespuestaTransferencia Mal(string mensaje) => new(EstadoPreinscripcion.DatosIncorrectos, Mensaje: mensaje);

        var clave = escrita?.Trim();
        if (string.IsNullOrEmpty(clave) || clave.Length > EliminacionEquipo.MaximoCodigo)
        {
            return Mal($"Escribe {que}.");
        }

        if (intentos.Bloqueada(id))
        {
            return Mal($"Demasiados intentos equivocados. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos.");
        }

        if (guardadas.Count(g => EliminacionEquipo.Igual(clave, g)) == 0)
        {
            intentos.Fallo(id);
            return Mal(noEs);
        }

        return null;
    }

    private static string Id(int id) => id.ToString(CultureInfo.InvariantCulture);

    private static string Torneo(string? torneo) => Texto.Limpio(torneo) ?? "Torneo por equipos";

    private static string Nombre(EquipoPagoFila e) => Texto.Limpio(e.NombreEquipo) ?? Id(e.IdEquipo);
}
