using System.Text;
using System.Text.RegularExpressions;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Qué ha pasado con una operación de «Busco pareja» (el controlador lo traduce a un código HTTP).</summary>
public enum EstadoBuscoPareja
{
    /// <summary>Hecho.</summary>
    Ok,

    /// <summary>El torneo o el alta no existen (404).</summary>
    NoExiste,

    /// <summary>Un dato no es válido (400, con el campo).</summary>
    Invalido,

    /// <summary>El torneo no es de menores o la inscripción está cerrada, o el alta ya no está en la lista (409).</summary>
    Cerrado,

    /// <summary>Esa licencia ya está en la lista de ese torneo (409).</summary>
    Duplicado,

    /// <summary>La clave personal no es la de esa licencia (403).</summary>
    ClaveIncorrecta,

    /// <summary>Esa licencia ya está inscrita en el torneo (409).</summary>
    YaInscrito,

    /// <summary>Demasiados contactos seguidos (429).</summary>
    Limite,

    /// <summary>Demasiadas claves equivocadas de esa licencia (429).</summary>
    Bloqueado,

    /// <summary>No se ha podido mandar el correo (503).</summary>
    CorreoNoDisponible,
}

/// <summary>Resultado de una operación de «Busco pareja»: el estado y, si es <see cref="EstadoBuscoPareja.Ok"/>, el valor.</summary>
public sealed record RespuestaBuscoPareja<T>(EstadoBuscoPareja Estado, T? Valor = default, ErrorValidacion? Error = null, string? Mensaje = null)
{
    public static RespuestaBuscoPareja<T> Ok(T valor) => new(EstadoBuscoPareja.Ok, valor);

    public static RespuestaBuscoPareja<T> Invalido(string campo, string mensaje) =>
        new(EstadoBuscoPareja.Invalido, Error: new ErrorValidacion(campo, mensaje), Mensaje: mensaje);

    public static RespuestaBuscoPareja<T> Con(EstadoBuscoPareja estado, string mensaje) => new(estado, Mensaje: mensaje);
}

/// <summary>
/// «Busco pareja» de los torneos de menores, como la web de menores (Busco-Pareja, Contactar-BuscoPareja y
/// Acceso-BuscoPareja):
/// <list type="bullet">
/// <item>Lista pública de quien busca pareja en un torneo: género, categoría, licencia, nombre, lado, provincia y
/// observaciones (lo mismo que hoy). Nunca el email. Solo mientras la inscripción está abierta.</item>
/// <item>Alta con licencia, categoría, lado, provincia, email y observaciones, solo en torneos de menores con la
/// inscripción abierta. A diferencia del ASP, el alta pide la clave personal de la licencia: así nadie puede apuntar a
/// otro menor con un email ajeno. No admite a quien no tiene edad de menores ni a quien ya está inscrito.</item>
/// <item>Contactar: la FEP manda al jugador un correo con la licencia, el nombre, el email y el mensaje de quien contacta;
/// la respuesta va directa a quien contacta. A diferencia del ASP, pide la clave personal de quien contacta, para que nadie
/// escriba en nombre de otra persona. Con límite de envíos y campo trampa para robots.</item>
/// <item>Modificar o darse de baja con la clave personal de la licencia (la misma que pedía Acceso-BuscoPareja).</item>
/// <item>Con cinco claves equivocadas, esa licencia queda bloqueada 15 minutos (<see cref="IntentosClave"/>, el mismo
/// recuento que las firmas y los certificados).</item>
/// </list>
/// Al inscribirse en el torneo, Camp_Parejas_Menores_intro.asp pasa el alta a Estado V y sale de la lista.
/// </summary>
public sealed partial class BuscoPareja(
    IBuscoParejaRepository repositorio, IEnvioCorreo correo, IReloj reloj, IntentosClave intentos)
{
    /// <summary>Categorías de juego del formulario de la web de menores.</summary>
    public static readonly IReadOnlyList<string> Categorias = ["BENJAMIN", "ALEVIN", "INFANTIL", "CADETE", "JUNIOR"];

    /// <summary>Lados de juego del formulario de la web de menores.</summary>
    public static readonly IReadOnlyList<string> Lados = ["DRIVE", "REVES", "AMBOS"];

    /// <summary>Provincias del formulario de la web de menores (mismo texto, que es lo que se guarda).</summary>
    public static readonly IReadOnlyList<string> Provincias =
    [
        "ÁLAVA", "ALBACETE", "ALICANTE", "ALMERÍA", "ÁVILA", "BADAJOZ", "BALEARES", "BARCELONA", "BURGOS", "CACERES", "CÁDIZ",
        "CASTELLÓN", "CIUDAD REAL", "CÓRDOBA", "A CORUÑA", "CUENCA", "GIRONA", "GRANADA", "GUADALAJARA", "GIPUZKOA", "HUELVA",
        "HUESCA", "JAEN", "LEÓN", "LLEIDA", "LA RIOJA", "LUGO", "MADRID", "MÁLAGA", "MURCIA", "NAVARRA", "OURENSE", "ASTURIAS",
        "PALENCIA", "LAS PALMAS", "PONTEVEDRA", "SALAMANCA", "STA CRUZ DE TENERIFE", "CANTABRIA", "SEGOVIA", "SEVILLA", "SORIA",
        "TARRAGONA", "TERUEL", "TOLEDO", "VALENCIA", "VALLADOLID", "BIZKAIA", "ZAMORA", "ZARAGOZA", "CEUTA", "MELILLA",
    ];

    public const int MaximoEmail = 100;
    public const int MaximoObservaciones = 500;
    public const int MinimoMensaje = 10;
    public const int MaximoMensaje = 1500;
    public const int MaximoClave = 50;

    /// <summary>Enlaces que admite un mensaje de contacto (más suele ser spam).</summary>
    public const int MaximoEnlaces = 1;

    /// <summary>Años que cumple como mucho un jugador de menores en el año del torneo, si el torneo no dice sus años.</summary>
    public const int EdadMaxima = 18;

    /// <summary>Contactos en 24 horas: de una licencia a la misma persona.</summary>
    public const int ContactosMismoDestino = 1;

    /// <summary>Contactos en 24 horas desde una misma licencia o un mismo email.</summary>
    public const int ContactosPorRemitente = 10;

    /// <summary>Contactos en 24 horas que puede recibir un alta.</summary>
    public const int ContactosPorDestinatario = 30;

    /// <summary>Lista de un torneo con las opciones del formulario; <see cref="EstadoBuscoPareja.NoExiste"/> si no existe.</summary>
    public async Task<RespuestaBuscoPareja<BuscoParejaTorneoDto>> ListaAsync(int idTorneo, CancellationToken ct)
    {
        if (idTorneo <= 0 || await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } torneo)
        {
            return RespuestaBuscoPareja<BuscoParejaTorneoDto>.Con(EstadoBuscoPareja.NoExiste, "No existe ese torneo.");
        }

        // Con la inscripción cerrada ya no sirve de nada: no se siguen publicando los nombres de los menores.
        var abierto = Abierto(torneo);
        var filas = abierto ? await repositorio.DisponiblesAsync(idTorneo, ct).ConfigureAwait(false) : [];
        return RespuestaBuscoPareja<BuscoParejaTorneoDto>.Ok(new BuscoParejaTorneoDto(
            torneo.IdTorneo, Limpio(torneo.Nombre) ?? "", abierto,
            [.. filas.Select(f => new JugadorBuscoParejaDto(
                f.Id, Limpio(f.Genero), Limpio(f.Categoria), f.Licencia, Limpio(f.Jugador) ?? "", Limpio(f.Lado), Limpio(f.Provincia),
                Limpio(f.Observaciones), f.Fecha))],
            Categorias, Lados, Provincias));
    }

    /// <summary>Alta de una licencia en la lista de un torneo de menores con la inscripción abierta.</summary>
    public async Task<RespuestaBuscoPareja<JugadorBuscoParejaDto>> AltaAsync(int idTorneo, AltaBuscoParejaDto? alta, CancellationToken ct)
    {
        if (alta is null)
        {
            return RespuestaBuscoPareja<JugadorBuscoParejaDto>.Invalido("licencia", "Faltan los datos del alta.");
        }

        if (idTorneo <= 0 || await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } torneo)
        {
            return RespuestaBuscoPareja<JugadorBuscoParejaDto>.Con(EstadoBuscoPareja.NoExiste, "No existe ese torneo.");
        }

        if (!Abierto(torneo))
        {
            return RespuestaBuscoPareja<JugadorBuscoParejaDto>.Con(EstadoBuscoPareja.Cerrado,
                "«Busco pareja» solo está abierto en los torneos de menores mientras dura la inscripción.");
        }

        if (alta.Licencia <= 0)
        {
            return RespuestaBuscoPareja<JugadorBuscoParejaDto>.Invalido("licencia", "Escribe el número de licencia del jugador o la jugadora.");
        }

        if (Validar(alta.Categoria, alta.Lado, alta.Provincia, alta.Email, alta.Observaciones) is { } error)
        {
            return RespuestaBuscoPareja<JugadorBuscoParejaDto>.Invalido(error.Campo, error.Mensaje);
        }

        if (await repositorio.FichaAsync(alta.Licencia, ct).ConfigureAwait(false) is not { } ficha)
        {
            return RespuestaBuscoPareja<JugadorBuscoParejaDto>.Invalido("licencia", "No hay ningún jugador con esa licencia.");
        }

        if (await ClaveAsync<JugadorBuscoParejaDto>(alta.Licencia, alta.Clave, ct).ConfigureAwait(false) is { } claveMal)
        {
            return claveMal;
        }

        if (await repositorio.EnListaAsync(idTorneo, alta.Licencia, ct).ConfigureAwait(false))
        {
            return RespuestaBuscoPareja<JugadorBuscoParejaDto>.Con(EstadoBuscoPareja.Duplicado,
                "Esta licencia ya está en la lista de este torneo. Para cambiar sus datos, usa «Modificar».");
        }

        var situacion = await repositorio.SituacionAsync(idTorneo, alta.Licencia, Opcion(Categorias, alta.Categoria)!, ct).ConfigureAwait(false);
        if (situacion.AnioNacimiento is not { } nacimiento)
        {
            return RespuestaBuscoPareja<JugadorBuscoParejaDto>.Invalido("licencia",
                "En la FEP no tenemos la fecha de nacimiento de esta licencia. Pide a la FEP que la añada y vuelve a intentarlo.");
        }

        if (nacimiento < (situacion.AnioMinimo ?? torneo.FinInscripcion!.Value.Year - EdadMaxima))
        {
            return RespuestaBuscoPareja<JugadorBuscoParejaDto>.Invalido("licencia",
                "Esta lista es para jugadores y jugadoras de menores: por su año de nacimiento, esta licencia no puede jugar este torneo.");
        }

        if (situacion.YaInscrito)
        {
            return RespuestaBuscoPareja<JugadorBuscoParejaDto>.Con(EstadoBuscoPareja.YaInscrito,
                "Esta licencia ya está inscrita en este torneo, así que no puede apuntarse a «Busco pareja».");
        }

        var nombre = NombreDe(ficha);
        var nueva = new NuevaAltaBuscoPareja(
            idTorneo, alta.Licencia, nombre, Limpio(ficha.Genero)?.ToUpperInvariant(), Opcion(Categorias, alta.Categoria)!,
            Opcion(Lados, alta.Lado)!, Opcion(Provincias, alta.Provincia)!, alta.Email!.Trim(), TextoPlano(alta.Observaciones),
            reloj.AhoraMadrid.DateTime);
        var id = await repositorio.CrearAsync(nueva, ct).ConfigureAwait(false);
        return RespuestaBuscoPareja<JugadorBuscoParejaDto>.Ok(new JugadorBuscoParejaDto(
            id, nueva.Genero, nueva.Categoria, nueva.Licencia, nueva.Jugador, nueva.Lado, nueva.Provincia, nueva.Observaciones, nueva.Fecha));
    }

    /// <summary>Datos de un alta (con su email) si la clave es la de su licencia.</summary>
    public async Task<RespuestaBuscoPareja<AltaBuscoParejaDatosDto>> AccesoAsync(int idTorneo, int id, string? clave, CancellationToken ct)
    {
        var (alta, fallo) = await AltaConClaveAsync<AltaBuscoParejaDatosDto>(idTorneo, id, clave, ct).ConfigureAwait(false);
        return fallo ?? RespuestaBuscoPareja<AltaBuscoParejaDatosDto>.Ok(Datos(alta!));
    }

    /// <summary>Cambia categoría, lado, provincia, email y observaciones de un alta que sigue en la lista.</summary>
    public async Task<RespuestaBuscoPareja<AltaBuscoParejaDatosDto>> ModificarAsync(
        int idTorneo, int id, ModificarBuscoParejaDto? cambio, CancellationToken ct)
    {
        if (cambio is null)
        {
            return RespuestaBuscoPareja<AltaBuscoParejaDatosDto>.Invalido("clave", "Faltan los datos del cambio.");
        }

        if (Validar(cambio.Categoria, cambio.Lado, cambio.Provincia, cambio.Email, cambio.Observaciones) is { } error)
        {
            return RespuestaBuscoPareja<AltaBuscoParejaDatosDto>.Invalido(error.Campo, error.Mensaje);
        }

        var (alta, fallo) = await AltaConClaveAsync<AltaBuscoParejaDatosDto>(idTorneo, id, cambio.Clave, ct).ConfigureAwait(false);
        if (fallo is not null)
        {
            return fallo;
        }

        var nuevo = new CambioAltaBuscoPareja(
            id, Opcion(Categorias, cambio.Categoria)!, Opcion(Lados, cambio.Lado)!, Opcion(Provincias, cambio.Provincia)!,
            cambio.Email!.Trim(), TextoPlano(cambio.Observaciones));
        await repositorio.ModificarAsync(nuevo, ct).ConfigureAwait(false);
        return RespuestaBuscoPareja<AltaBuscoParejaDatosDto>.Ok(Datos(alta! with
        {
            Categoria = nuevo.Categoria, Lado = nuevo.Lado, Provincia = nuevo.Provincia, Email = nuevo.Email, Observaciones = nuevo.Observaciones,
        }));
    }

    /// <summary>Saca un alta de la lista (con la clave de su licencia).</summary>
    public async Task<RespuestaBuscoPareja<bool>> BajaAsync(int idTorneo, int id, string? clave, CancellationToken ct)
    {
        var (_, fallo) = await AltaConClaveAsync<bool>(idTorneo, id, clave, ct).ConfigureAwait(false);
        if (fallo is not null)
        {
            return fallo;
        }

        await repositorio.BajaAsync(id, reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false);
        return RespuestaBuscoPareja<bool>.Ok(true);
    }

    /// <summary>
    /// Manda al jugador del alta un correo con los datos de quien contacta (que no se publican) y lo guarda. Si el campo
    /// trampa viene relleno, responde como si se hubiera enviado y no hace nada.
    /// </summary>
    public async Task<RespuestaBuscoPareja<bool>> ContactarAsync(int idTorneo, int id, ContactoBuscoParejaDto? contacto, CancellationToken ct)
    {
        if (contacto is null)
        {
            return RespuestaBuscoPareja<bool>.Invalido("licencia", "Faltan los datos del contacto.");
        }

        if (!string.IsNullOrWhiteSpace(contacto.Web))
        {
            return RespuestaBuscoPareja<bool>.Ok(true);
        }

        if (contacto.Licencia <= 0)
        {
            return RespuestaBuscoPareja<bool>.Invalido("licencia", "Escribe tu número de licencia.");
        }

        if (ErrorEmail(contacto.Email) is { } errorEmail)
        {
            return RespuestaBuscoPareja<bool>.Invalido("email", errorEmail);
        }

        var mensaje = TextoPlano(contacto.Mensaje);
        if (mensaje is null || mensaje.Length < MinimoMensaje)
        {
            return RespuestaBuscoPareja<bool>.Invalido("mensaje", $"Escribe un mensaje de al menos {MinimoMensaje} caracteres.");
        }

        if (mensaje.Length > MaximoMensaje)
        {
            return RespuestaBuscoPareja<bool>.Invalido("mensaje", $"El mensaje no puede pasar de {MaximoMensaje} caracteres.");
        }

        if (Enlace().Count(mensaje) > MaximoEnlaces)
        {
            return RespuestaBuscoPareja<bool>.Invalido("mensaje", "El mensaje no puede llevar más de un enlace.");
        }

        if (await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } torneo
            || await repositorio.AltaAsync(id, ct).ConfigureAwait(false) is not { } alta || alta.IdTorneo != idTorneo)
        {
            return RespuestaBuscoPareja<bool>.Con(EstadoBuscoPareja.NoExiste, "Ese jugador no está en «Busco pareja» de este torneo.");
        }

        if (!Abierto(torneo) || !EnLista(alta))
        {
            return RespuestaBuscoPareja<bool>.Con(EstadoBuscoPareja.Cerrado, "Este jugador ya no está buscando pareja en este torneo.");
        }

        if (alta.Licencia == contacto.Licencia)
        {
            return RespuestaBuscoPareja<bool>.Invalido("licencia", "No puedes contactar contigo mismo.");
        }

        if (await repositorio.FichaAsync(contacto.Licencia, ct).ConfigureAwait(false) is not { } remitente)
        {
            return RespuestaBuscoPareja<bool>.Invalido("licencia", "No hay ningún jugador con esa licencia.");
        }

        if (await ClaveAsync<bool>(contacto.Licencia, contacto.Clave, ct).ConfigureAwait(false) is { } claveMal)
        {
            return claveMal;
        }

        var email = contacto.Email!.Trim();
        var ahora = reloj.AhoraMadrid.DateTime;
        var recientes = await repositorio.ContactosRecientesAsync(id, contacto.Licencia, email, ahora.AddDays(-1), ct).ConfigureAwait(false);
        if (recientes.MismoRemitenteYDestino >= ContactosMismoDestino)
        {
            return RespuestaBuscoPareja<bool>.Con(EstadoBuscoPareja.Limite,
                "Ya has contactado con este jugador hoy. Espera su respuesta en tu correo.");
        }

        if (recientes.DelRemitente >= ContactosPorRemitente || recientes.DelEmail >= ContactosPorRemitente
            || recientes.AlDestinatario >= ContactosPorDestinatario)
        {
            return RespuestaBuscoPareja<bool>.Con(EstadoBuscoPareja.Limite,
                "Se han enviado demasiados contactos en las últimas 24 horas. Vuelve a intentarlo mañana.");
        }

        if (string.IsNullOrWhiteSpace(alta.Email) || !correo.Configurado)
        {
            return RespuestaBuscoPareja<bool>.Con(EstadoBuscoPareja.CorreoNoDisponible,
                "Ahora mismo no se puede enviar el contacto. Vuelve a intentarlo más tarde.");
        }

        var quien = NombreDe(remitente);
        var enviado = await correo.EnviarAsync(Correo(torneo, alta, contacto.Licencia, quien, email, mensaje), ct).ConfigureAwait(false);
        if (!enviado)
        {
            return RespuestaBuscoPareja<bool>.Con(EstadoBuscoPareja.CorreoNoDisponible,
                "Ahora mismo no se puede enviar el contacto. Vuelve a intentarlo más tarde.");
        }

        await repositorio.GuardarContactoAsync(new NuevoContactoBuscoPareja(id, contacto.Licencia, quien, email, mensaje, ahora), ct).ConfigureAwait(false);
        return RespuestaBuscoPareja<bool>.Ok(true);
    }

    /// <summary>Torneo de menores con la inscripción abierta ahora (hora de Madrid).</summary>
    public bool Abierto(TorneoBuscoPareja torneo)
    {
        ArgumentNullException.ThrowIfNull(torneo);
        return GruposCompeticion.DeTorneo(torneo.Modalidad, torneo.Nombre, torneo.Circuito).Contains(GruposCompeticion.Menores)
            && torneo.FinInscripcion is { } fin && fin > reloj.AhoraMadrid.DateTime;
    }

    private static CorreoSaliente Correo(TorneoBuscoPareja torneo, AltaBuscoParejaFila alta, int licencia, string quien, string email, string mensaje)
    {
        var nombreTorneo = UnaLinea(Limpio(torneo.Nombre) ?? "el torneo");
        var texto = new StringBuilder()
            .Append("Hola, ").Append(UnaLinea(Limpio(alta.Jugador) ?? "")).AppendLine(":")
            .AppendLine()
            .Append("Alguien ha visto tu anuncio en «Busco pareja» del torneo ").Append(nombreTorneo).AppendLine(" y quiere contactar contigo.")
            .AppendLine()
            .Append("Nombre: ").AppendLine(UnaLinea(quien))
            .Append("Licencia: ").AppendLine(licencia.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Append("Email: ").AppendLine(email)
            .AppendLine()
            .AppendLine("Mensaje:")
            .AppendLine(mensaje)
            .AppendLine()
            .AppendLine("Para responder, contesta a este correo (la respuesta le llega directamente) o escríbele a su email.")
            .AppendLine("Si ya tienes pareja, date de baja de «Busco pareja» desde la ficha del torneo con tu clave personal.")
            .AppendLine()
            .AppendLine("Federación Española de Pádel")
            .ToString();
        return new CorreoSaliente(alta.Email!.Trim(), email, "Busco pareja · " + nombreTorneo, texto);
    }

    private async Task<(AltaBuscoParejaFila? Alta, RespuestaBuscoPareja<T>? Fallo)> AltaConClaveAsync<T>(
        int idTorneo, int id, string? clave, CancellationToken ct)
    {
        if (id <= 0 || await repositorio.AltaAsync(id, ct).ConfigureAwait(false) is not { } alta || alta.IdTorneo != idTorneo)
        {
            return (null, RespuestaBuscoPareja<T>.Con(EstadoBuscoPareja.NoExiste, "Ese jugador no está en «Busco pareja» de este torneo."));
        }

        if (await ClaveAsync<T>(alta.Licencia, clave, ct).ConfigureAwait(false) is { } claveMal)
        {
            return (null, claveMal);
        }

        if (!EnLista(alta))
        {
            return (null, RespuestaBuscoPareja<T>.Con(EstadoBuscoPareja.Cerrado,
                "Esta alta ya no está en la lista (el jugador se ha inscrito o se ha dado de baja)."));
        }

        return (alta, null);
    }

    /// <summary>Bloqueo y clave personal de una licencia; <c>null</c> si es la buena.</summary>
    private async Task<RespuestaBuscoPareja<T>?> ClaveAsync<T>(int licencia, string? clave, CancellationToken ct)
    {
        if (intentos.Bloqueada(licencia))
        {
            return RespuestaBuscoPareja<T>.Con(EstadoBuscoPareja.Bloqueado,
                $"Demasiados intentos con una clave equivocada. Vuelve a probar dentro de {IntentosClave.Ventana.TotalMinutes:0} minutos.");
        }

        if (!string.IsNullOrWhiteSpace(clave) && clave.Trim().Length <= MaximoClave
            && await repositorio.ClaveCorrectaAsync(licencia, clave.Trim(), ct).ConfigureAwait(false))
        {
            intentos.Acierto(licencia);
            return null;
        }

        intentos.Fallo(licencia);
        return RespuestaBuscoPareja<T>.Con(EstadoBuscoPareja.ClaveIncorrecta,
            "La clave personal no es correcta. Si no la recuerdas, pídela en «Solicita tu clave».");
    }

    private static bool EnLista(AltaBuscoParejaFila alta) => string.Equals(alta.Estado?.Trim(), "P", StringComparison.OrdinalIgnoreCase);

    private static AltaBuscoParejaDatosDto Datos(AltaBuscoParejaFila a) => new(
        a.Id, a.IdTorneo, a.Licencia, Limpio(a.Jugador) ?? "", Limpio(a.Categoria), Limpio(a.Lado), Limpio(a.Provincia), Limpio(a.Email),
        Limpio(a.Observaciones));

    private static ErrorValidacion? Validar(string? categoria, string? lado, string? provincia, string? email, string? observaciones)
    {
        if (Opcion(Categorias, categoria) is null)
        {
            return new("categoria", "Elige la categoría de juego en la que quieres participar.");
        }

        if (Opcion(Lados, lado) is null)
        {
            return new("lado", "Elige tu lado de juego.");
        }

        if (Opcion(Provincias, provincia) is null)
        {
            return new("provincia", "Elige tu provincia de residencia.");
        }

        if (ErrorEmail(email) is { } error)
        {
            return new("email", error);
        }

        return (observaciones?.Trim().Length ?? 0) > MaximoObservaciones
            ? new("observaciones", $"Las observaciones no pueden pasar de {MaximoObservaciones} caracteres.")
            : null;
    }

    private static string? ErrorEmail(string? email)
    {
        var e = email?.Trim() ?? "";
        return e.Length == 0 ? "Escribe un email de contacto."
            : e.Length > MaximoEmail || !EmailValido().IsMatch(e) ? "El email no es válido."
            : null;
    }

    /// <summary>La opción de la lista que coincide sin distinguir mayúsculas ni tildes; <c>null</c> si ninguna.</summary>
    private static string? Opcion(IReadOnlyList<string> opciones, string? valor)
    {
        var v = TextoBusqueda.Normalizar(valor).Trim();
        return v.Length == 0 ? null : opciones.FirstOrDefault(o => TextoBusqueda.Normalizar(o) == v);
    }

    private static string NombreDe(FichaBuscoPareja f) =>
        string.Join(' ', new[] { f.Nombre, f.Apellido1, f.Apellido2 }.Select(Limpio).OfType<string>()).ToUpperInvariant();

    /// <summary>Texto sin caracteres de control (salvo saltos de línea) ni espacios sobrantes; <c>null</c> si queda vacío.</summary>
    private static string? TextoPlano(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return null;
        }

        var limpio = new string([.. texto.Replace("\r\n", "\n", StringComparison.Ordinal).Where(c => c == '\n' || !char.IsControl(c))]).Trim();
        return limpio.Length == 0 ? null : limpio;
    }

    private static string UnaLinea(string texto) => texto.Replace('\r', ' ').Replace('\n', ' ');

    private static string? Limpio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    [GeneratedRegex(@"^[^@\s,;<>""]+@[^@\s,;<>""]+\.[^@\s,;<>""]{2,}$")]
    private static partial Regex EmailValido();

    [GeneratedRegex(@"https?://|www\.", RegexOptions.IgnoreCase)]
    private static partial Regex Enlace();
}
