using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Pareja inscrita con su código de inscripción (el código nunca sale de la API).</summary>
/// <param name="Codigo">Código de inscripción que se mandó por email (<c>SFEP_Inscripciones.Aleatorio</c>).</param>
/// <param name="FinInscripcion">Cierre de la inscripción del torneo (hora de Madrid).</param>
/// <param name="Modalidad"><c>ModalidadTorneo</c>: el coach solo se cambia en los de menores.</param>
/// <param name="Coach">Los coach de la pareja (hasta dos), con su licencia de técnico.</param>
/// <param name="Emails">Los de la pareja, para avisarla de la baja (no salen de la API).</param>
/// <param name="Cuota">La de su categoría, por jugador/a.</param>
/// <param name="Pagada">Consta el pago con tarjeta: la FEP tiene que devolverlo.</param>
/// <param name="Pedido">Número de pedido de Redsys, para localizar el pago.</param>
/// <param name="SinCodigo">Silla, inclusivo o torneo de 0 €: la pareja no recibe código y no se elimina desde la web, sino llamando a la FEP.</param>
public sealed record InscripcionParejaFila(
    int Id, int IdTorneo, string? Torneo, DateTime? FechaInicio, DateTime? FinInscripcion, string? Codigo, IReadOnlyList<string> Jugadores,
    string? Modalidad = null, IReadOnlyList<CoachParejaDto>? Coach = null,
    bool SinCodigo = false, IReadOnlyList<string>? Emails = null, string? Genero = null, string? Categoria = null,
    decimal? Cuota = null, bool Pagada = false, string? Pedido = null);

/// <summary>Inscripciones de parejas: leer una y darla de baja.</summary>
public interface IInscripcionesParejasRepository
{
    /// <summary>La pareja inscrita (no eliminada); <c>null</c> si no existe.</summary>
    Task<InscripcionParejaFila?> ParejaAsync(int id, CancellationToken ct);

    /// <summary>
    /// La da de baja como Camp_Parejas_ModInscripcionOK.asp (<c>Borrado = 'S'</c>, fecha y quién), con lo que en SFEP pasa a
    /// las parejas eliminadas para devolver la inscripción. <c>false</c> si ya no estaba.
    /// </summary>
    Task<bool> EliminarAsync(int id, DateTime ahora, CancellationToken ct);

    /// <summary>Si es una licencia de técnico tramitada de ese año.</summary>
    Task<bool> TecnicoAsync(int licencia, int anio, CancellationToken ct);

    /// <summary>
    /// Menores: cambia los dos coach de la pareja (0, ninguno), como Torneo_CambiarInscripcion.asp de la web del circuito, y
    /// apunta en la lista de coach del torneo a quien falte. <c>false</c> si la inscripción ya no estaba.
    /// </summary>
    Task<bool> CambiarCoachAsync(int id, int coach, int coach2, DateTime ahora, CancellationToken ct);
}

/// <summary>Qué ha pasado al eliminar (el controlador lo traduce a un código HTTP).</summary>
public enum EstadoEliminacion
{
    /// <summary>Eliminada (204).</summary>
    Eliminada,

    /// <summary>Coach cambiados (204).</summary>
    Cambiada,

    /// <summary>No existe esa pareja inscrita, o ya se eliminó (404).</summary>
    NoExiste,

    /// <summary>Ya ha cerrado la inscripción (409, <c>motivo</c> <c>inscripcion-cerrada</c>).</summary>
    Cerrada,

    /// <summary>Torneo gratuito, de silla o inclusivo: no hay código y se elimina llamando a la FEP (409, <c>motivo</c> <c>llamar-fep</c>).</summary>
    SinCodigo,

    /// <summary>Falta el código, o algún dato no vale (400).</summary>
    DatosIncorrectos,

    /// <summary>El código no es el de esta pareja (403).</summary>
    CodigoIncorrecto,

    /// <summary>Demasiados códigos equivocados para esta pareja (429).</summary>
    Bloqueado,
}

/// <summary>Resultado de eliminar o de cambiar los coach.</summary>
public sealed record RespuestaEliminacion(EstadoEliminacion Estado, string? Mensaje = null, string? Motivo = null);

/// <summary>
/// Códigos de inscripción equivocados por pareja, aparte de las claves personales (<see cref="IntentosClave"/>, por
/// licencia): mismo máximo y misma ventana.
/// </summary>
public sealed class IntentosCodigoInscripcion(IReloj reloj)
{
    public IntentosClave Intentos { get; } = new(reloj);
}

/// <summary>
/// Eliminar la inscripción de una pareja (lesión, cambio de pareja…): sustituye a Camp_Parejas_ModInscripcion.asp +
/// Camp_Parejas_ModInscripcionOK.asp. Solo hasta el cierre de la inscripción y con el código de inscripción de esa
/// pareja. El ASP aceptaba el código de cualquier inscripción y además la página de eliminar no pedía nada; aquí el código
/// tiene que ser el de la pareja y hay un máximo de códigos equivocados por pareja. Para cambiar de pareja se elimina y se
/// vuelve a inscribir (pagando de nuevo); la devolución la gestiona la FEP en SFEP. En silla, en inclusivo y en los torneos de 0 € no hay
/// código: se elimina llamando a la FEP.
/// <para>En menores, con el mismo código y el mismo plazo, también se cambian los coach (antes Torneo_CambiarInscripcion.asp de
/// la web del circuito, que cambiaba o borraba cualquier inscripción con solo poner su número en la dirección).</para>
/// </summary>
public sealed class EliminacionInscripcion(
    IInscripcionesParejasRepository repositorio, IntentosCodigoInscripcion intentos, IReloj reloj, IEnvioCorreo correo,
    OpcionesPreinscripcion opciones)
{
    /// <summary>Longitud máxima del código.</summary>
    public const int MaximoCodigo = 50;

    /// <summary>La pareja inscrita; <c>null</c> si no existe o ya se eliminó.</summary>
    public async Task<InscripcionParejaDto?> ParejaAsync(int id, CancellationToken ct) =>
        id > 0 && await repositorio.ParejaAsync(id, ct).ConfigureAwait(false) is { } p ? Dto(p) : null;

    /// <summary>Elimina la inscripción con su código.</summary>
    public async Task<RespuestaEliminacion> EliminarAsync(int id, EliminarInscripcionDto? peticion, CancellationToken ct)
    {
        var p = id > 0 ? await repositorio.ParejaAsync(id, ct).ConfigureAwait(false) : null;
        if (p is null)
        {
            return new(EstadoEliminacion.NoExiste, "No hay ninguna pareja inscrita con ese número.");
        }

        if (Impide(id, p, peticion?.Codigo, "ya no se puede eliminar. Si es por una lesión, ponte en contacto con la federación.") is { } no)
        {
            return no;
        }

        if (!await repositorio.EliminarAsync(id, reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false))
        {
            return new(EstadoEliminacion.NoExiste, "Esta inscripción ya estaba eliminada.");
        }

        await AvisarAsync(p, ct).ConfigureAwait(false);
        return new(EstadoEliminacion.Eliminada);
    }

    /// <summary>
    /// Avisa de la baja a la pareja y, en otro correo con el número de pedido, a competición, que es quien tramita la
    /// devolución (la web actual no avisaba a nadie). Si el correo falla, la inscripción queda eliminada igual.
    /// </summary>
    private async Task AvisarAsync(InscripcionParejaFila p, CancellationToken ct)
    {
        if (!correo.Configurado)
        {
            return;
        }

        var emails = AltaInscripcionPareja.EmailsValidos(p.Emails ?? []);
        var competicion = Texto.Limpio(opciones.EmailCompeticion);
        var torneo = Texto.Limpio(p.Torneo) ?? $"Torneo {p.IdTorneo}";
        var jugadores = p.Jugadores.Where(j => !string.IsNullOrWhiteSpace(j)).Select(j => j.Trim()).ToList();
        var pareja = string.Join(" y ", jugadores);
        var importe = p.Pagada && p.Cuota is > 0 and var c ? $"{(c * jugadores.Count).ToString("0.00", CultureInfo.GetCultureInfo("es-ES"))} €" : null;
        var asunto = $"Inscripción eliminada: {pareja} · {torneo}";

        var datos = new StringBuilder()
            .AppendLine(CultureInfo.InvariantCulture, $"Se ha eliminado, con su código, la inscripción de una pareja en {torneo}.")
            .AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"Jugadores/as: {pareja}");
        if (Texto.Limpio(p.Genero) is { } genero && Texto.Limpio(p.Categoria) is { } categoria)
        {
            datos.AppendLine(CultureInfo.InvariantCulture, $"Categoría: {AltaInscripcionPareja.NombreCategoria(categoria, genero.ToUpperInvariant())}");
        }
        if (importe is not null)
        {
            datos.AppendLine(CultureInfo.InvariantCulture, $"Importe de la inscripción: {importe}");
        }

        var avisada = false;
        if (emails.Count > 0)
        {
            var texto = new StringBuilder(datos.ToString()).AppendLine();
            if (p.Pagada)
            {
                texto.AppendLine("La federación la tramita como pareja eliminada para devolver el importe.");
            }
            var cierre = p.FinInscripcion?.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
            texto.AppendLine(CultureInfo.InvariantCulture, $"Para volver a jugar hay que inscribirse de nuevo desde la ficha del torneo{(cierre is null ? "" : $", hasta el {cierre}")}{(p.Pagada ? ", y pagar otra vez la inscripción completa" : "")}.")
                .AppendLine("Si no habéis sido vosotros, escribid a la federación respondiendo a este correo.")
                .AppendLine()
                .AppendLine("Federación Española de Pádel");
            avisada = await correo.EnviarAsync(new CorreoSaliente(emails[0], competicion, asunto, texto.ToString(), emails.ElementAtOrDefault(1)), ct)
                .ConfigureAwait(false);
        }

        if (competicion is not null)
        {
            datos.AppendLine(CultureInfo.InvariantCulture, $"Número de inscripción: {p.Id}");
            if (p.Pagada && Texto.Limpio(p.Pedido) is { } pedido)
            {
                datos.AppendLine(CultureInfo.InvariantCulture, $"Pedido de Redsys: {pedido}");
            }
            datos.AppendLine()
                .AppendLine(p.Pagada
                    ? "Consta pagada con tarjeta: hay que tramitar la devolución. El importe sale de la cuota de su categoría; compruébalo con el pedido."
                    : "No consta un pago con tarjeta.")
                .AppendLine("En SFEP está en las parejas eliminadas.")
                .AppendLine(avisada ? "A la pareja se le ha mandado otro aviso." : "A la pareja no se le ha podido avisar por email.");
            await correo.EnviarAsync(new CorreoSaliente(competicion, emails.FirstOrDefault(), asunto, datos.ToString()), ct).ConfigureAwait(false);
        }
    }

    /// <summary>Menores: cambia los coach de la pareja con su código de inscripción.</summary>
    public async Task<RespuestaEliminacion> CambiarCoachAsync(int id, CambiarCoachDto? peticion, CancellationToken ct)
    {
        var p = id > 0 ? await repositorio.ParejaAsync(id, ct).ConfigureAwait(false) : null;
        if (p is null)
        {
            return new(EstadoEliminacion.NoExiste, "No hay ninguna pareja inscrita con ese número.");
        }

        if (!EsMenores(p))
        {
            return new(EstadoEliminacion.DatosIncorrectos, "El coach solo se cambia desde la web en los torneos de menores.");
        }

        if (Impide(id, p, peticion?.Codigo, "ya no se puede cambiar el coach.") is { } no)
        {
            return no;
        }

        int[] nuevos = [.. new[] { peticion!.Coach, peticion.Coach2 }.Where(c => c is > 0).Select(c => c!.Value)];
        if (nuevos.Length == 2 && nuevos[0] == nuevos[1])
        {
            return new(EstadoEliminacion.DatosIncorrectos, "Has puesto dos veces la misma licencia de coach.");
        }

        // Quien ya estaba no se vuelve a comprobar: así se puede añadir o quitar al otro.
        foreach (var licencia in nuevos.Where(n => p.Coach?.Any(c => c.Licencia == n) != true))
        {
            if (!await repositorio.TecnicoAsync(licencia, reloj.HoyMadrid.Year, ct).ConfigureAwait(false))
            {
                return new(EstadoEliminacion.DatosIncorrectos,
                    $"La licencia {licencia.ToString(CultureInfo.InvariantCulture)} no es de un técnico/a con la licencia renovada este año.");
            }
        }

        return await repositorio.CambiarCoachAsync(id, nuevos.ElementAtOrDefault(0), nuevos.ElementAtOrDefault(1), reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false)
            ? new(EstadoEliminacion.Cambiada)
            : new(EstadoEliminacion.NoExiste, "Esta inscripción ya está eliminada.");
    }

    /// <summary>Por qué no se puede tocar la inscripción (cerrada, sin código, bloqueada o código equivocado); <c>null</c> si se puede.</summary>
    private RespuestaEliminacion? Impide(int id, InscripcionParejaFila p, string? escrito, string cerrada)
    {
        if (!Abierta(p))
        {
            return new(EstadoEliminacion.Cerrada, "La inscripción del torneo ya está cerrada: " + cerrada, "inscripcion-cerrada");
        }

        if (p.SinCodigo)
        {
            return new(EstadoEliminacion.SinCodigo,
                "En este torneo la inscripción no se cambia ni se elimina desde la web: llama a la federación, 91 510 34 00.", "llamar-fep");
        }

        var codigo = escrito?.Trim();
        if (string.IsNullOrEmpty(codigo) || codigo.Length > MaximoCodigo)
        {
            return new(EstadoEliminacion.DatosIncorrectos, "Escribe el código de inscripción que te mandamos por email al inscribiros.");
        }

        if (intentos.Intentos.Bloqueada(id))
        {
            return new(EstadoEliminacion.Bloqueado,
                $"Demasiados intentos con un código equivocado. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos.");
        }

        if (!Igual(codigo, p.Codigo))
        {
            intentos.Intentos.Fallo(id);
            return new(EstadoEliminacion.CodigoIncorrecto, "El código no es el de la inscripción de esta pareja.");
        }

        intentos.Intentos.Acierto(id);
        return null;
    }

    private static bool EsMenores(InscripcionParejaFila p) => string.Equals(p.Modalidad?.Trim(), "MENORES", StringComparison.OrdinalIgnoreCase);

    private bool Abierta(InscripcionParejaFila p) => p.FinInscripcion is { } fin && reloj.AhoraMadrid.DateTime < fin;

    /// <summary>Mismo código, sin distinguir mayúsculas ni espacios a los lados, en tiempo constante.</summary>
    private static bool Igual(string escrito, string? guardado) =>
        !string.IsNullOrWhiteSpace(guardado) && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(escrito.ToUpperInvariant()), Encoding.UTF8.GetBytes(guardado.Trim().ToUpperInvariant()));

    private InscripcionParejaDto Dto(InscripcionParejaFila p) =>
        new(p.Id, p.IdTorneo, p.Torneo?.Trim() ?? "", p.FechaInicio is { } f ? DateOnly.FromDateTime(f) : null, p.FinInscripcion, Abierta(p),
            [.. p.Jugadores.Where(j => !string.IsNullOrWhiteSpace(j)).Select(j => j.Trim())],
            EsMenores(p), EsMenores(p) ? p.Coach ?? [] : null, p.SinCodigo);
}
