using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.MiPortal;

namespace FEP.Application.MiPortal;

/// <summary>Cómo ha ido un intento de inicio de sesión.</summary>
public enum EstadoInicioSesion
{
    Correcto,
    DatosIncorrectos,
    NoCoincide,
    Bloqueado,
}

/// <summary>Resultado del inicio de sesión: la persona si ha ido bien.</summary>
public sealed record ResultadoInicioSesion(EstadoInicioSesion Estado, FederadoSesion? Federado = null, string? Mensaje = null);

/// <summary>
/// La persona que entra en Mi Portal: su ficha (<c>IdFicha</c>, que identifica la sesión), la licencia con la que ha
/// entrado y todas sus licencias (dan los roles jugador, técnico y árbitro).
/// </summary>
public sealed record FederadoSesion(
    int IdFicha, string Nombre, int Licencia, char Tipo, int? LicenciaJugador, int? LicenciaSilla, int? LicenciaTecnico, int? LicenciaArbitro);

/// <summary>
/// Entrada en Mi Portal (antes Licencias_TuLicencia.asp): número de licencia de jugador, silla, técnico o árbitro y la
/// clave personal de la ficha (<c>SFEP_Fichas.ClaveMod</c>). La clave se compara en la BD y nunca se lee. Tras
/// <see cref="IntentosClave.Maximo"/> fallos, esa licencia queda bloqueada <see cref="IntentosClave.Ventana"/> aunque los
/// intentos lleguen desde IP distintas.
/// </summary>
public sealed class InicioSesion(IMiPortalRepository repositorio, IntentosSesion intentos)
{
    public async Task<ResultadoInicioSesion> IniciarAsync(InicioSesionDto peticion, CancellationToken ct)
    {
        var clave = peticion.Clave?.Trim();
        var textoTipo = peticion.Tipo?.Trim();
        char? tipo = string.IsNullOrEmpty(textoTipo) ? null : char.ToUpperInvariant(textoTipo[0]);
        if (peticion.Licencia is <= 0 or > 99_999_999 || string.IsNullOrEmpty(clave) || clave.Length > 50
            || textoTipo is { Length: > 1 } || tipo is not (null or 'J' or 'S' or 'T' or 'A'))
        {
            return new(EstadoInicioSesion.DatosIncorrectos, Mensaje: "Escribe tu número de licencia y tu clave.");
        }

        if (intentos.Bloqueada(peticion.Licencia))
        {
            return new(EstadoInicioSesion.Bloqueado, Mensaje: "Demasiados intentos fallidos. Prueba de nuevo dentro de 15 minutos.");
        }

        if (await repositorio.AccesoAsync(tipo, peticion.Licencia, ClaveWebAntigua.Candidatas(clave), ct).ConfigureAwait(false) is not { } federado)
        {
            intentos.Fallo(peticion.Licencia);
            return new(EstadoInicioSesion.NoCoincide, Mensaje: "El número de licencia o la clave no son correctos.");
        }

        intentos.Acierto(peticion.Licencia);
        return new(EstadoInicioSesion.Correcto, federado);
    }
}

/// <summary>Intentos fallidos de inicio de sesión por licencia (aparte de los de «Busco pareja» y certificados).</summary>
public sealed class IntentosSesion(IReloj reloj)
{
    private readonly IntentosClave intentos = new(reloj);

    public bool Bloqueada(int licencia) => intentos.Bloqueada(licencia);

    public void Fallo(int licencia) => intentos.Fallo(licencia);

    public void Acierto(int licencia) => intentos.Acierto(licencia);
}

/// <summary>
/// La web antigua pasaba la clave por <c>limpiar()</c> al guardarla y al entrar (quitaba <c>, = / ? $ + --</c>, cambiaba
/// <c>'</c> por <c>´</c> y <c>;</c> por <c>,</c>). Una clave puesta allí con esos caracteres está guardada «limpia»: se
/// prueba tal cual y, si cambia, también limpia. Las claves nuevas solo admiten caracteres que no toca.
/// </summary>
public static class ClaveWebAntigua
{
    public static IReadOnlyList<string> Candidatas(string clave)
    {
        var limpia = Limpiar(clave);
        return limpia == clave || limpia.Length == 0 ? [clave] : [clave, limpia];
    }

    internal static string Limpiar(string s)
    {
        // Primero lo que quitaba y después lo que cambiaba (en ese orden, «;» acaba como «,»).
        foreach (var c in new[] { ",", "=", "/", "?", "$", "--", "+" })
        {
            s = s.Replace(c, "", StringComparison.Ordinal);
        }
        return s.Replace('\'', '´').Replace(';', ',').Trim();
    }

    /// <summary>Clave nueva válida: 8 a 10 letras (con ñ), cifras o <c>. _ ! * #</c>.</summary>
    public static bool Valida(string clave) =>
        clave.Length is >= 8 and <= 10 && clave.All(c => char.IsAsciiLetterOrDigit(c) || c is 'ñ' or 'Ñ' or '.' or '_' or '!' or '*' or '#');
}
