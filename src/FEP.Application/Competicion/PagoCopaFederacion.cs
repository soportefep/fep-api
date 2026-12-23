using System.Globalization;
using System.Text;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Equipo de la Copa de un pedido con tarjeta, o eliminado porque ese pago no se completó.</summary>
/// <param name="Importe">Lo que se mandó a pagar por él (<c>importe</c>).</param>
/// <param name="FinInscripcion">Fin del plazo para crear equipos (<c>FechaInscripcion</c> del torneo).</param>
/// <param name="IdFederacion">Federación del equipo (<c>Grupo2</c>).</param>
/// <param name="Email">Email de contacto del equipo.</param>
public sealed record EquipoSinPagarFila(
    int IdEquipo, int IdTorneo, string? Torneo, DateTime? FinInscripcion, string? NombreEquipo, string? Genero, int? Categoria,
    decimal? Importe, int? IdFederacion, string? Federacion, string? Email);

/// <summary>Los equipos de la Copa que se quedan sin pagar con tarjeta.</summary>
public interface ICopaSinPagarRepository
{
    /// <summary>
    /// Los equipos de la Copa (<c>Grupo2</c>) de torneos de la FEP con ese pedido (<c>IdTPV</c>) que no constan pagados: los
    /// que siguen inscritos o, con <paramref name="eliminados"/>, los ya eliminados.
    /// </summary>
    Task<IReadOnlyList<EquipoSinPagarFila>> DelPedidoAsync(int pedido, bool eliminados, CancellationToken ct);

    /// <summary>
    /// Los equipos eliminados de la federación en el torneo con un pago con tarjeta rechazado (<c>ResultadoTPV</c> con un
    /// código que no es <c>0000</c>) y sin justificante de transferencia.
    /// </summary>
    Task<IReadOnlyList<EquipoSinPagarFila>> EliminadosAsync(int idTorneo, int idFederacion, CancellationToken ct);

    /// <summary>Fin del plazo para crear equipos del torneo (<c>FechaInscripcion</c>); <c>null</c> si no consta.</summary>
    Task<DateTime?> FinInscripcionAsync(int idTorneo, CancellationToken ct);
}

/// <summary>Cómo ha ido entrar con la clave de la federación en el pago de la Copa.</summary>
public sealed record RespuestaPagoCopa(EstadoPagoEquipos Estado, PagoCopaDto? Valor = null, string? Mensaje = null);

/// <summary>
/// Norma de la FEP (22/12/2026): en la Copa, si un equipo está pagado o no lo ve solo su federación, con su clave en el torneo
/// (la web actual, Copa_AbonoFed.asp, lo enseñaba a cualquiera que eligiera la federación). Sin la clave no se dan sus
/// equipos ni se puede preparar el pago con tarjeta. Con la clave, además, los equipos eliminados porque el pago con tarjeta
/// no se completó (<see cref="EliminacionCopaSinPagar"/>), que puede volver a inscribir mientras siga el plazo.
/// </summary>
public sealed class AccesoPagoCopa(
    PagoEquipos pagos, IPagosEquiposRepository repositorio, ICopaSinPagarRepository sinPagar, IntentosClaveClub intentos, IReloj reloj)
{
    /// <summary>Los equipos de la federación y si están pagados, con su clave.</summary>
    public async Task<RespuestaPagoCopa> FederacionAsync(int idTorneo, AccesoCopaDto? acceso, CancellationToken ct)
    {
        var copa = acceso is null ? null : await pagos.CopaConEquiposAsync(idTorneo, acceso.IdFederacion, ct).ConfigureAwait(false);
        if (copa is null)
        {
            return new(EstadoPagoEquipos.NoExiste, Mensaje: "Este torneo no tiene pago de equipos por federación.");
        }

        if (copa.Federacion is not { } fed)
        {
            return new(EstadoPagoEquipos.DatosIncorrectos, Mensaje: "Elige la federación.");
        }

        if (await ErrorClaveAsync(idTorneo, fed.Id, acceso!.Clave, ct).ConfigureAwait(false) is { } fallo)
        {
            return new(fallo.Estado, Mensaje: fallo.Mensaje);
        }

        var eliminados = await sinPagar.EliminadosAsync(idTorneo, fed.Id, ct).ConfigureAwait(false);
        var fin = await sinPagar.FinInscripcionAsync(idTorneo, ct).ConfigureAwait(false);
        return new(EstadoPagoEquipos.Listo, copa with
        {
            Eliminados = [.. eliminados.Select(e => new EquipoCopaDto(
                e.IdEquipo, EliminacionCopaSinPagar.Nombre(e), PagoEquipos.NombreGenero(e.Genero),
                e.Categoria is >= 1 and <= 6 ? EquipoCopa.Categorias[e.Categoria.Value - 1] : null, null, false, false))],
            InscripcionAbierta = !TorneoCancelado.Es(copa.Torneo) && fin is { } f && reloj.AhoraMadrid.DateTime < f,
        });
    }

    /// <summary>Prepara el pago con tarjeta de los equipos marcados, con la clave de la federación.</summary>
    public async Task<RespuestaPagoEquipos> PagarAsync(int idTorneo, PagarCopaDto? peticion, CancellationToken ct)
    {
        if (peticion is { IdFederacion: > 0 } && await ErrorClaveAsync(idTorneo, peticion.IdFederacion, peticion.Clave, ct).ConfigureAwait(false) is { } fallo)
        {
            return fallo;
        }

        return await pagos.PagarCopaAsync(idTorneo, peticion, ct).ConfigureAwait(false);
    }

    /// <summary>Qué le pasa a la clave escrita (con el límite de intentos por torneo); <c>null</c> si es buena.</summary>
    private async Task<RespuestaPagoEquipos?> ErrorClaveAsync(int idTorneo, int idFederacion, string? escrita, CancellationToken ct)
    {
        var clave = escrita?.Trim();
        if (string.IsNullOrEmpty(clave) || clave.Length > EliminacionEquipo.MaximoCodigo)
        {
            return new(EstadoPagoEquipos.DatosIncorrectos, Mensaje: "Escribe la clave de la federación en este torneo.");
        }

        if (intentos.Intentos.Bloqueada(idTorneo))
        {
            return new(EstadoPagoEquipos.DatosIncorrectos,
                Mensaje: $"Demasiados intentos equivocados. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos.");
        }

        var claves = await repositorio.ClavesFederacionAsync(idTorneo, idFederacion, ct).ConfigureAwait(false);
        if (claves.All(c => Texto.Limpio(c.Clave) is null))
        {
            return new(EstadoPagoEquipos.NoDisponible, Mensaje: "Esta federación no tiene clave en este torneo. Ponte en contacto con la FEP.");
        }

        if (!claves.Any(c => EliminacionEquipo.Igual(clave, c.Clave)))
        {
            intentos.Intentos.Fallo(idTorneo);
            return new(EstadoPagoEquipos.DatosIncorrectos, Mensaje: "La clave no es la de esta federación en este torneo.");
        }

        return null;
    }
}

/// <summary>
/// Norma de la FEP (22/12/2026): en la Copa, si el pago con tarjeta de los equipos de una federación no se completa (Redsys lo
/// rechaza o se cancela), esos equipos pasan a eliminados (como si los eliminara la federación, y así los ve la FEP en su
/// gestión) y se avisa por email al equipo y a la federación, con copia a competición. La federación puede volver a
/// inscribirlos con una solicitud nueva hasta el cierre de la inscripción. Si el banco lo autoriza por otro importe (cobrado),
/// no se elimina nada.
/// </summary>
public sealed class EliminacionCopaSinPagar(
    ICopaSinPagarRepository repositorio, IPagosEquiposRepository pagos, IInscripcionesEquiposRepository equipos, IEnvioCorreo correo,
    OpcionesPreinscripcion opciones, IReloj reloj)
{
    /// <summary>Elimina los equipos de la Copa de ese pedido que no constan pagados y avisa; devuelve sus nombres.</summary>
    public async Task<IReadOnlyList<string>> EliminarAsync(int pedido, string? motivo, CancellationToken ct)
    {
        var ahora = reloj.AhoraMadrid.DateTime;
        List<EquipoSinPagarFila> eliminados = [];
        foreach (var e in await repositorio.DelPedidoAsync(pedido, false, ct).ConfigureAwait(false))
        {
            if (await equipos.EliminarAsync(e.IdEquipo, ahora, ct).ConfigureAwait(false))
            {
                eliminados.Add(e);
            }
        }

        if (eliminados.Count > 0)
        {
            await AvisarAsync(eliminados, motivo, ct).ConfigureAwait(false);
        }

        return [.. eliminados.Select(Nombre)];
    }

    /// <summary>Los equipos de ese pedido que ya se eliminaron porque el pago no se completó (para la vuelta de Redsys).</summary>
    public Task<IReadOnlyList<EquipoSinPagarFila>> YaEliminadosAsync(int pedido, CancellationToken ct) =>
        repositorio.DelPedidoAsync(pedido, true, ct);

    internal static string Nombre(EquipoSinPagarFila e) =>
        Texto.Limpio(e.NombreEquipo) ?? string.Create(CultureInfo.InvariantCulture, $"Equipo {e.IdEquipo}");

    private async Task AvisarAsync(IReadOnlyList<EquipoSinPagarFila> eliminados, string? motivo, CancellationToken ct)
    {
        if (!correo.Configurado)
        {
            return;
        }

        var competicion = Texto.Limpio(opciones.EmailCompeticion);
        foreach (var porFederacion in eliminados.GroupBy(e => (e.IdTorneo, e.IdFederacion)))
        {
            var primero = porFederacion.First();
            var federacion = Texto.Limpio(primero.Federacion) ?? "la federación";
            var torneo = Texto.Limpio(primero.Torneo) ?? $"Torneo {primero.IdTorneo}";
            var cierre = primero.FinInscripcion?.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
            var emailsFederacion = primero.IdFederacion is > 0 and var idFed
                ? (await pagos.ClavesFederacionAsync(primero.IdTorneo, idFed, ct).ConfigureAwait(false))
                    .Select(c => Texto.Limpio(c.Email)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                : [];
            var responsable = emailsFederacion.FirstOrDefault();

            foreach (var e in porFederacion)
            {
                var nombre = Nombre(e);
                var genero = EliminacionEquipo.Genero(e.Genero);
                var texto = new StringBuilder()
                    .AppendLine(CultureInfo.InvariantCulture, $"El pago con tarjeta de los equipos de {federacion} en {torneo} no se ha completado.")
                    .AppendLine(motivo ?? "")
                    .AppendLine(CultureInfo.InvariantCulture, $"Por eso el equipo {nombre}{(genero is null ? "" : $" ({genero.ToLowerInvariant()})")} pasa a la lista de equipos eliminados.")
                    .AppendLine()
                    .AppendLine(CultureInfo.InvariantCulture, $"Mientras siga abierto el plazo de inscripción{(cierre is null ? "" : $" (hasta el {cierre})")}, la federación puede volver a inscribirlo con una solicitud nueva desde la ficha del torneo, con su clave, y pagarlo después.")
                    .AppendLine()
                    .AppendLine("Federación Española de Pádel")
                    .ToString();
                var asunto = $"Equipo eliminado por no completarse el pago: {nombre} · {torneo}";
                var para = Texto.Limpio(e.Email) ?? responsable;
                if (para is not null)
                {
                    var copia = responsable is not null && !string.Equals(responsable, para, StringComparison.OrdinalIgnoreCase) ? responsable : null;
                    await correo.EnviarAsync(new CorreoSaliente(para, competicion, asunto, texto, copia), ct).ConfigureAwait(false);
                }

                if (competicion is not null)
                {
                    await correo.EnviarAsync(new CorreoSaliente(competicion, para, asunto, texto), ct).ConfigureAwait(false);
                }
            }
        }
    }
}
