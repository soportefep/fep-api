using System.Globalization;
using System.Text;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Licencias;

namespace FEP.Application.Licencias;

/// <summary>Club de la comunidad (sin las bajas ni los «independiente») y si ya está al día en la temporada.</summary>
public sealed record ClubAfiliadoFila(string IdClub, string? Club, string? Localidad, bool AlDia);

/// <summary>Club que se da de alta en <c>SFEP_Clubes</c>.</summary>
public sealed record NuevoClub(
    string Nombre, string Cif, string Presidente, string Contacto, string Direccion, string Localidad, string Cp, int Comunidad, int Provincia,
    string Telefono, string Email, string Web, int CristalCubiertas, int CristalDescubiertas, int MuroCubiertas, int MuroDescubiertas, int Individuales);

/// <summary>Cómo ha ido guardar el alta de un club.</summary>
public enum ResultadoAltaClub
{
    Guardado,

    /// <summary>Ya consta un club con ese CIF o ese nombre.</summary>
    Existe,

    /// <summary>Consta, pero de baja: lo reactiva la FEP.</summary>
    DeBaja,
}

/// <summary>Alta o renovación de club con ese pedido de Redsys; <see cref="Pagado"/> si ese mismo pedido ya consta pagado.</summary>
public sealed record PedidoClubFila(string IdClub, string Anio, string? Club, decimal? Importe, bool EsAlta, string? Contacto, bool Pagado);

/// <summary>Resultado de anotar el pago de un club.</summary>
public enum MarcaPagoClub
{
    /// <summary>Ese pedido ya estaba pagado (Redsys avisa dos veces).</summary>
    Repetida,
    Pagado,

    /// <summary>El club ya estaba al día por otro pago: hay que devolver este.</summary>
    Duplicado,
}

public sealed record RespuestaClub(EstadoAltaLicencia Estado, ClubPedidoDto? Valor = null, string? Mensaje = null);

/// <summary>
/// Alta y renovación anual de los clubes de La Rioja, con el mismo precio y solo con tarjeta. Antes las hacía a mano la gestión
/// (Clubes_Nuevo.asp y Clubes_LIcenciaNueva.asp). Al pagar quedan en <c>PA</c>, sin renovar: la FEP lo revisa y marca «Renovado»,
/// como «Tramitado» en las licencias.
/// </summary>
public sealed partial class AltaLicencias
{
    public const string Club = "club";

    private bool ClubesDisponibles => GestionAbierta && ConTarjeta && opciones.PrecioClub > 0;

    private static RespuestaClub SimulacroClub => new(Simulacro.Estado, Mensaje: Simulacro.Mensaje);

    /// <summary>Temporada, precio y clubes de La Rioja.</summary>
    public async Task<FormularioClubDto> FormularioClubAsync(CancellationToken ct) =>
        new(Temporada, ClubesDisponibles, opciones.PrecioClub,
            [.. (await repositorio.ClubesAfiliablesAsync(opciones.ComunidadGestionada, Anio, ct).ConfigureAwait(false))
                .Select(c => new ClubAfiliadoDto(c.IdClub, Texto.Limpio(c.Club) ?? c.IdClub, Texto.Limpio(c.Localidad), c.AlDia))]);

    /// <summary>Renueva un club que ya consta: no pide clave porque no enseña ni cambia sus datos, solo paga su cuota.</summary>
    public async Task<RespuestaClub> RenovarClubAsync(RenovarClubDto? d, CancellationToken ct)
    {
        if (NoSePuedeClub() is { } no)
        {
            return no;
        }

        if (d is null)
        {
            return MalClub("Faltan los datos.");
        }

        var clubes = await repositorio.ClubesAfiliablesAsync(opciones.ComunidadGestionada, Anio, ct).ConfigureAwait(false);
        var id = Texto.Limpio(d.IdClub);
        if (clubes.FirstOrDefault(c => string.Equals(c.IdClub, id, StringComparison.Ordinal)) is not { } club)
        {
            return MalClub("Elige el club de la lista.");
        }

        if (club.AlDia)
        {
            return YaRenovado;
        }

        if (ErrorContacto(d.Contacto, d.Telefono, d.Email, d.AceptaCondiciones) is { } mal)
        {
            return mal;
        }

        if (opciones.Simulacro)
        {
            return SimulacroClub;
        }

        var pedido = await repositorio.RenovarClubAsync(
            club.IdClub, Anio, opciones.PrecioClub, Contacto(d.Contacto, d.Telefono, d.Email), ct).ConfigureAwait(false);
        return pedido is { } p ? HechoClub(club.IdClub, Texto.Limpio(club.Club) ?? club.IdClub, p, false) : YaRenovado;
    }

    /// <summary>Da de alta un club que no consta y deja su cuota pendiente de pago.</summary>
    public async Task<RespuestaClub> AltaClubAsync(AltaClubDto? d, CancellationToken ct)
    {
        if (NoSePuedeClub() is { } no)
        {
            return no;
        }

        if (d is null)
        {
            return MalClub("Faltan los datos.");
        }

        var nombre = Campo(d.Nombre, 100)?.ToUpperInvariant();
        var presidente = Campo(d.Presidente, 100)?.ToUpperInvariant();
        if (nombre is null || presidente is null)
        {
            return MalClub("Escribe el nombre del club y el de su presidente/a o responsable legal.");
        }

        var cif = Documento(d.Cif);
        if (!CifValido(cif) && !NifConLetra(cif))
        {
            return MalClub("El CIF o NIF no es correcto: revisa la letra y los números.");
        }

        var direccion = Campo(d.Direccion, 150)?.ToUpperInvariant();
        var localidad = Campo(d.Localidad, 100)?.ToUpperInvariant();
        var cp = Campo(d.Cp, 10);
        if (direccion is null || localidad is null || cp is null)
        {
            return MalClub("Escribe la dirección, la localidad y el código postal.");
        }

        var prefijo = opciones.ProvinciaGestionada.ToString("D2", CultureInfo.InvariantCulture);
        if (cp.Length != 5 || !cp.All(char.IsAsciiDigit) || !cp.StartsWith(prefijo, StringComparison.Ordinal))
        {
            return MalClub($"El código postal tiene que ser de La Rioja (empieza por {prefijo}). Los clubes de otras comunidades se dan de alta en su federación autonómica.");
        }

        int[] pistas = [d.CristalCubiertas ?? 0, d.CristalDescubiertas ?? 0, d.MuroCubiertas ?? 0, d.MuroDescubiertas ?? 0, d.Individuales ?? 0];
        if (pistas.Any(n => n is < 0 or > 99))
        {
            return MalClub("El número de pistas no es válido.");
        }

        if (ErrorContacto(d.Contacto, d.Telefono, d.Email, d.AceptaCondiciones) is { } mal)
        {
            return mal;
        }

        if (opciones.Simulacro)
        {
            return SimulacroClub;
        }

        var club = new NuevoClub(nombre, cif, presidente, Campo(d.Contacto, 80)!.ToUpperInvariant(), direccion, localidad, cp,
            opciones.ComunidadGestionada, opciones.ProvinciaGestionada, Campo(d.Telefono, 15)!, Campo(d.Email, 100)!, Campo(d.Web, 100) ?? "",
            pistas[0], pistas[1], pistas[2], pistas[3], pistas[4]);
        var (resultado, id, pedido) = await repositorio.GuardarClubAsync(
            club, Anio, opciones.PrecioClub, Contacto(d.Contacto, d.Telefono, d.Email), ct).ConfigureAwait(false);
        return resultado switch
        {
            ResultadoAltaClub.Existe => new(EstadoAltaLicencia.NoRenovable, Mensaje: "Ya consta un club de La Rioja con ese CIF o ese nombre. Elígelo en la lista de renovación."),
            ResultadoAltaClub.DeBaja => new(EstadoAltaLicencia.NoRenovable, Mensaje: "Ese club consta en la federación, pero de baja. Escribe a la FEP para volver a activarlo."),
            _ => HechoClub(id, nombre, pedido, true),
        };
    }

    /// <summary>El pago de un club, ya comprobada la firma; <c>null</c> si el pedido no es de un club.</summary>
    private async Task<RespuestaPagoLicencia?> ConfirmarPagoClubAsync(int pedido, string respuesta, string? centimos, CancellationToken ct)
    {
        if (await repositorio.PedidoClubAsync(pedido, ct).ConfigureAwait(false) is not { } p)
        {
            return null;
        }

        var pagado = p.Pagado;
        if (!pagado)
        {
            var importeOk = p.Importe is > 0 and var imp
                && long.TryParse(centimos, NumberStyles.None, CultureInfo.InvariantCulture, out var cent) && cent == Centimos(imp);
            if (FirmaRedsys.Autorizado(respuesta) && importeOk)
            {
                var marca = await repositorio.MarcarClubPagadoAsync(p, pedido, ct).ConfigureAwait(false);
                if (marca != MarcaPagoClub.Repetida)
                {
                    await AvisarClubAsync(p, pedido, marca == MarcaPagoClub.Duplicado, ct).ConfigureAwait(false);
                }

                pagado = true;
            }
            else
            {
                var anotar = FirmaRedsys.Autorizado(respuesta) ? "IMPORTE" : respuesta.Length is > 0 and <= 10 ? respuesta : "KO";
                await repositorio.AnotarRechazoClubAsync(p, pedido, anotar, ct).ConfigureAwait(false);
            }
        }

        var concepto = $"{(p.EsAlta ? "Alta" : "Renovación")} de club {p.Anio} · {Texto.Limpio(p.Club) ?? p.IdClub}";
        return new(EstadoPagoInscripcion.Valida,
            new PagoLicenciaHechoDto(Club, Entero(p.IdClub) ?? 0, Entero(p.Anio) ?? Temporada, concepto, p.Importe ?? 0, pagado));
    }

    private async Task AvisarClubAsync(PedidoClubFila p, int pedido, bool duplicado, CancellationToken ct)
    {
        if (Texto.Limpio(opciones.EmailAvisos) is not { } para || !correo.Configurado)
        {
            return;
        }

        var que = p.EsAlta ? "Alta" : "Renovación";
        var t = new StringBuilder()
            .AppendLine(CultureInfo.InvariantCulture, $"{que} de club de La Rioja {p.Anio}: {p.IdClub}")
            .AppendLine(CultureInfo.InvariantCulture, $"Club: {Texto.Limpio(p.Club)}")
            .AppendLine(CultureInfo.GetCultureInfo("es-ES"), $"Pago: confirmado con tarjeta, {p.Importe:0.00} € (pedido {pedido})");
        if (Texto.Limpio(p.Contacto) is { } contacto)
        {
            t.AppendLine(CultureInfo.InvariantCulture, $"Contacto: {contacto}");
        }

        t.AppendLine().AppendLine(duplicado
            ? "ATENCIÓN: el club ya estaba al día por otro pago. Hay que devolver este."
            : $"Falta revisarlo y marcar «Renovado: SÍ» en la temporada {p.Anio} del club.");
        try
        {
            await correo.EnviarAsync(new CorreoSaliente(
                para, null, $"{(duplicado ? "Pago repetido · " : "")}{que} de club {p.IdClub} (La Rioja)", t.ToString()), ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // El aviso es informativo: el pago ya está anotado.
        }
    }

    private RespuestaClub YaRenovado => new(EstadoAltaLicencia.NoRenovable, Mensaje: $"Ese club ya está renovado en {Anio}.");

    private RespuestaClub? NoSePuedeClub() =>
        !GestionAbierta ? new(EstadoAltaLicencia.NoDisponible,
            Mensaje: string.Create(CultureInfo.GetCultureInfo("es-ES"), $"La FEP tramitará los clubes de La Rioja a partir del {opciones.GestionDesde:d 'de' MMMM 'de' yyyy}."))
        : !ClubesDisponibles ? new(EstadoAltaLicencia.NoDisponible, Mensaje: "Ahora mismo no se puede pagar con tarjeta.")
        : null;

    private static RespuestaClub? ErrorContacto(string? contacto, string? telefono, string? email, bool acepta)
    {
        if (Campo(contacto, 80) is null)
        {
            return MalClub("Escribe el nombre de la persona de contacto.");
        }

        if (Campo(telefono, 15) is not { } t || t.Count(char.IsDigit) < 9 || Campo(email, 100) is not { } e || !EmailValido(e))
        {
            return MalClub("Escribe un teléfono y un email válidos.");
        }

        return acepta ? null : MalClub("Tienes que aceptar las condiciones y la política de privacidad.");
    }

    private static string Contacto(string? nombre, string? telefono, string? email) =>
        $"{Campo(nombre, 80)} · {Campo(telefono, 15)} · {Campo(email, 100)}";

    private RespuestaClub HechoClub(string id, string nombre, int pedido, bool nuevo) =>
        new(EstadoAltaLicencia.Hecha, new ClubPedidoDto(id, Temporada, nombre, opciones.PrecioClub, nuevo,
            Formulario(pedido, opciones.PrecioClub, Corto($"{(nuevo ? "Alta" : "Renovación")} de club {Anio} · {nombre}", 125))));

    private static RespuestaClub MalClub(string mensaje) => new(EstadoAltaLicencia.DatosIncorrectos, Mensaje: mensaje);

    /// <summary>DNI o NIE con su letra (clubes de un autónomo); aquí no vale un pasaporte.</summary>
    private static bool NifConLetra(string nif) =>
        nif.Length == 9 && nif[1..8].All(char.IsAsciiDigit) && char.IsAsciiLetter(nif[8])
        && (DocumentoValido(nif, true) || nif[0] is 'X' or 'Y' or 'Z' && LetrasDni[int.Parse($"{nif[0] - 'X'}{nif[1..8]}", CultureInfo.InvariantCulture) % 23] == nif[8]);

    /// <summary>NIF de una entidad: letra, siete cifras y control, que puede ser cifra o letra.</summary>
    public static bool CifValido(string cif)
    {
        ArgumentNullException.ThrowIfNull(cif);
        if (cif.Length != 9 || !"ABCDEFGHJNPQRSUVW".Contains(cif[0], StringComparison.Ordinal) || !cif[1..8].All(char.IsAsciiDigit))
        {
            return false;
        }

        var suma = 0;
        for (var i = 1; i <= 7; i++)
        {
            var n = cif[i] - '0';
            if (i % 2 == 1)
            {
                n *= 2;
                n = (n / 10) + (n % 10);
            }

            suma += n;
        }

        var control = (10 - (suma % 10)) % 10;
        return cif[8] == (char)('0' + control) || cif[8] == "JABCDEFGHI"[control];
    }
}
