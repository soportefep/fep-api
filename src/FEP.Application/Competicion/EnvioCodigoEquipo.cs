using System.Globalization;
using FEP.Application.Comun;
using FEP.Application.Licencias;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>
/// El email del capitán/a de un equipo: el de la ficha de su licencia. El del equipo no sirve, porque lo escribe quien hace
/// la inscripción y suele ser el del responsable del club.
/// </summary>
public sealed class EmailCapitan(ISolicitudClaveRepository fichas)
{
    private static readonly char[] Tipos = ['J', 'T', 'A'];

    /// <summary>
    /// El email y el nombre del capitán/a; <c>null</c> si no tiene email o no se puede saber quién es. Un mismo número puede
    /// ser de una persona como jugador y de otra como técnico: si el equipo no dice el tipo (Copa, selecciones y ligas), solo
    /// vale la ficha cuyo nombre está en el del capitán/a, y solo si todas las que coinciden llevan al mismo email.
    /// </summary>
    public async Task<(string Email, string? Nombre)?> BuscarAsync(string? tipo, int? licencia, string? capitan, CancellationToken ct)
    {
        if (licencia is not > 0)
        {
            return null;
        }

        if (Texto.Limpio(tipo)?.ToUpperInvariant() is { Length: 1 } t && t[0] is 'J' or 'S' or 'T' or 'A')
        {
            return Valido(await fichas.FichaAsync(Texto.Limpio(tipo)!.ToUpperInvariant()[0], licencia.Value, ct).ConfigureAwait(false));
        }

        List<(string Email, string? Nombre)> encontrados = [];
        foreach (var posible in Tipos)
        {
            var ficha = await fichas.FichaAsync(posible, licencia.Value, ct).ConfigureAwait(false);
            if (Texto.Limpio(ficha?.Nombre) is { } nombre && Contiene(capitan, nombre))
            {
                if (Valido(ficha) is not { } v)
                {
                    return null;
                }
                encontrados.Add(v);
            }
        }

        return encontrados.Count > 0 && encontrados.All(x => string.Equals(x.Email, encontrados[0].Email, StringComparison.OrdinalIgnoreCase))
            ? encontrados[0] : null;
    }

    private static (string Email, string? Nombre)? Valido(FichaClaveFila? ficha) =>
        Texto.Limpio(ficha?.Email) is { } email && System.Net.Mail.MailAddress.TryCreate(email, out var m) && m.Address == email
            ? (email, Texto.Limpio(ficha!.Nombre)) : null;

    private static bool Contiene(string? capitan, string nombre) =>
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(
            " " + Texto.Limpio(capitan) + " ", " " + nombre + " ", CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}

/// <summary>Envíos del código y licencias equivocadas, por equipo. En memoria (un solo servidor).</summary>
public sealed class LimiteEnviosCodigo(IReloj reloj)
{
    /// <summary>Licencias equivocadas permitidas por equipo en la ventana.</summary>
    public const int MaximoFallos = 30;

    public LimiteEnviosClave Envios { get; } = new(reloj);

    public IntentosClave Intentos { get; } = new(reloj, MaximoFallos);
}

/// <summary>
/// «No tengo el código»: manda el código del equipo al email de la licencia del capitán/a, sin depender de que se lo pase el
/// responsable del club. En la web anterior solo iba al email escrito en la inscripción y al responsable. Quien lo pide
/// escribe la licencia del capitán/a, pero el correo solo puede llegar al email de esa ficha, nunca a uno que se escriba.
/// </summary>
public sealed class EnvioCodigoEquipo(
    IAlineacionesEquiposRepository equipos, EmailCapitan capitanes, IEnvioCorreo correo, LimiteEnviosCodigo limite)
{
    public async Task<RespuestaAccesoEquipo<CodigoEquipoEnviadoDto>> EnviarAsync(int id, int? licencia, CancellationToken ct)
    {
        static RespuestaAccesoEquipo<CodigoEquipoEnviadoDto> No(EstadoAccesoEquipo estado, string mensaje, string? motivo = null) =>
            new(estado, Mensaje: mensaje, Motivo: motivo);

        var e = id > 0 ? await equipos.EquipoAsync(id, ct).ConfigureAwait(false) : null;
        if (e is null)
        {
            return No(EstadoAccesoEquipo.NoExiste, "No hay ningún equipo inscrito con ese número.");
        }

        if (licencia is not > 0)
        {
            return No(EstadoAccesoEquipo.DatosIncorrectos, "Escribe el número de licencia del capitán/a.");
        }

        if (limite.Intentos.Bloqueada(id))
        {
            return No(EstadoAccesoEquipo.Bloqueado,
                $"Demasiados intentos con una licencia equivocada. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos.");
        }

        if (e.LicenciaCapitan is not > 0 || Texto.Limpio(e.Codigo) is not { } codigo)
        {
            return No(EstadoAccesoEquipo.Cerrada,
                "En este equipo no consta la licencia del capitán/a y no podemos mandar el código. Ponte en contacto con la federación.", "sin-capitan");
        }

        if (e.LicenciaCapitan != licencia)
        {
            limite.Intentos.Fallo(id);
            return No(EstadoAccesoEquipo.CodigoIncorrecto,
                "Esa licencia no es la del capitán/a que consta en el equipo. Si ha cambiado, el responsable del club tiene que actualizarlo.");
        }

        if (await capitanes.BuscarAsync(e.TipoLicenciaCapitan, e.LicenciaCapitan, e.Capitan, ct).ConfigureAwait(false) is not { } destino)
        {
            return No(EstadoAccesoEquipo.Cerrada,
                "La licencia del capitán/a no tiene un email válido al que mandar el código. Pide a tu federación autonómica que lo añada, o ponte en contacto con la FEP.",
                "sin-email");
        }

        if (!limite.Envios.Permitido(id))
        {
            return No(EstadoAccesoEquipo.Bloqueado,
                $"Ya hemos mandado el código {LimiteEnviosClave.Maximo} veces hoy. Mira en tu correo, también en la carpeta de correo no deseado.");
        }

        var torneo = Linea(Texto.Limpio(e.Torneo) ?? "el torneo");
        var equipo = Linea(Texto.Limpio(e.NombreEquipo) ?? "nº " + e.Id.ToString(CultureInfo.InvariantCulture));
        var texto = $"""
            {(destino.Nombre is { } nombre ? $"Hola, {Linea(nombre)}:" : "Hola:")}

            Este es el código de tu equipo, del que constas como capitán/a:

                {Linea(codigo)}

            Equipo: {equipo}
            Torneo: {torneo}

            Con él puedes poner la alineación de cada partido en padelfederacion.es, hasta {ReglasAlineacion.MinutosAntes} minutos antes de la hora. También sirve para modificar o eliminar el equipo hasta el cierre de la inscripción: no lo compartas.

            Si no lo has pedido tú, no hagas nada: el código sigue siendo el mismo.

            Federación Española de Pádel
            """;
        if (!correo.Configurado
            || !await correo.EnviarAsync(new CorreoSaliente(destino.Email, null, "Código de tu equipo: " + torneo, texto), ct).ConfigureAwait(false))
        {
            return No(EstadoAccesoEquipo.NoEnviado, "Ahora mismo no podemos mandar el correo. Vuelve a probar en unos minutos.");
        }

        limite.Intentos.Acierto(id);
        limite.Envios.Enviado(id);
        return new(EstadoAccesoEquipo.Correcto, new CodigoEquipoEnviadoDto(SolicitudClave.Oculto(destino.Email)));
    }

    private static string Linea(string s) => s.Replace('\r', ' ').Replace('\n', ' ').Trim();
}
