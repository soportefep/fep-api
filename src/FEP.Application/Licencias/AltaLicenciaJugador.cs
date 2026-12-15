using System.Globalization;
using System.Net.Mail;
using System.Text;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Licencias;

namespace FEP.Application.Licencias;

/// <summary>Club en el que se puede sacar la licencia (<c>SFEP_Clubes</c>, renovados y sin las bajas).</summary>
public sealed record ClubAltaFila(string IdClub, string? Club, string? Localidad);

/// <summary>Ficha que coincide con el DNI o con el nombre y la fecha de nacimiento.</summary>
public sealed record FichaAltaFila(int IdFicha, string? Dni, string? Nombre, string? Apellido1, string? Apellido2, DateTime? FechaNac);

/// <summary>Licencia de jugador de una ficha en una temporada.</summary>
public sealed record LicenciaFichaFila(int Licencia, int? Anio, int? Federacion, string? Estado, string? Tramitado);

/// <summary>
/// Alta que se guarda: ficha nueva si <see cref="IdFicha"/> es <c>null</c>; número nuevo si <see cref="Licencia"/> lo es (con
/// número, es un alta de este año que se quedó sin pagar).
/// </summary>
public sealed record NuevaLicenciaJugador(
    int? IdFicha, int? Licencia, string Anio, decimal Precio, string Categoria, int Federacion, string IdClub, string FormaPago,
    string Dni, string Nombre, string Apellido1, string Apellido2, string Genero, DateOnly FechaNacimiento, bool Menor,
    int Nacionalidad, int SegundaNacionalidad, bool Espanol, bool Comunitario, bool Residente, bool ResidenciaPermanente,
    string Domicilio, int Comunidad, int Provincia, string Localidad, string Cp, string Telefono, string Email, string? Tutor);

/// <summary>
/// Alta de la licencia de jugador de La Rioja (antes Licencias_Nueva2.asp → Licencias_Intro.asp). El número sale como en la
/// gestión: el mayor de jugador + 1. Quien ya ha tenido licencia de La Rioja la renueva con su clave, y quien la tiene de otra
/// federación pide el cambio a la FEP: aquí solo se entra con datos que otra persona puede saber.
/// </summary>
public sealed partial class AltaLicencias
{
    /// <summary>Países comunitarios (además de España), como la lista de Licencias_Intro.asp.</summary>
    private static readonly HashSet<int> Comunitarios = [20, 26, 37, 48, 61, 192, 73, 76, 78, 4, 86, 98, 104, 124, 137, 142, 143, 151, 177, 186, 187, 196, 69, 70, 220, 190];
    private const int Espana = 71;
    private const int EdadDni = 14;
    private const string LetrasDni = "TRWAGMYFPDXBNJZSQVHLCKE";

    /// <summary>El formulario de alta: temporada, tarifas y clubes de La Rioja.</summary>
    public async Task<FormularioAltaLicenciaDto> FormularioAltaAsync(CancellationToken ct)
    {
        var tarifas = (await TarifasOficialesAsync(ct).ConfigureAwait(false))
            .Select(t => new TarifaAltaDto(Texto.Limpio(t.Texto) ?? "Licencia", t.AnoInicial, t.AnoFinal, t.Precio!.Value)).ToList();
        var clubes = (await repositorio.ClubesAsync(opciones.ComunidadGestionada, ct).ConfigureAwait(false))
            .Select(c => new ClubAltaDto(c.IdClub, Texto.Limpio(c.Club) ?? c.IdClub, Texto.Limpio(c.Localidad))).ToList();
        return new(Temporada, GestionAbierta && (ConTarjeta || ConTransferencia) && (tarifas.Count > 0 || opciones.Simulacro) && clubes.Count > 0,
            ConTarjeta, Texto.Limpio(opciones.Cuenta), tarifas, clubes, tarifas.Count == 0);
    }

    /// <summary>Da de alta la licencia: con tarjeta devuelve el formulario de Redsys; con transferencia guarda el justificante.</summary>
    public async Task<RespuestaAltaLicencia> AltaAsync(AltaLicenciaJugadorDto? d, byte[]? justificante, CancellationToken ct)
    {
        if (!GestionAbierta)
        {
            return new(EstadoAltaLicencia.NoDisponible, Mensaje: AvisoFederacion(true));
        }

        var conPrecio = (await TarifasOficialesAsync(ct).ConfigureAwait(false)).Count > 0;
        if (!conPrecio && !opciones.Simulacro)
        {
            return new(EstadoAltaLicencia.NoDisponible, Mensaje: AvisoPrecio);
        }

        if (d is null)
        {
            return Mal("Faltan los datos.");
        }

        var dni = Documento(d.Dni);
        var nombre = Campo(d.Nombre, 50)?.ToUpperInvariant();
        var ap1 = Campo(d.Apellido1, 50)?.ToUpperInvariant();
        var ap2 = Campo(d.Apellido2, 50)?.ToUpperInvariant() ?? "";
        if (nombre is null || ap1 is null)
        {
            return Mal("Escribe el nombre y los apellidos.");
        }

        var hoy = reloj.HoyMadrid;
        if (d.FechaNacimiento is not { } nacimiento || nacimiento > hoy || nacimiento.Year < hoy.Year - 110)
        {
            return Mal("La fecha de nacimiento no es válida.");
        }

        var edad = Edad(nacimiento, hoy);
        if (dni.Length == 0 && edad >= EdadDni)
        {
            return Mal($"Escribe el DNI o NIE. Solo puede faltar en menores de {EdadDni} años.");
        }

        if (d.Nacionalidad is not (> 0 and var nacionalidad))
        {
            return Mal("Indica la nacionalidad.");
        }

        var espanol = nacionalidad == Espana;
        if (dni.Length > 0 && !DocumentoValido(dni, espanol))
        {
            return Mal("El DNI o NIE no es correcto: revisa los números y la letra.");
        }

        var genero = Texto.Limpio(d.Genero)?.ToUpperInvariant();
        if (genero is not ("M" or "F"))
        {
            return Mal("Indica el género.");
        }

        string? tutor = null;
        if (edad < 18)
        {
            var dniTutor = Documento(d.DniTutor);
            if (Campo(d.Tutor, 80) is not { Length: >= 3 } nombreTutor || !DocumentoValido(dniTutor, false) || !d.AutorizaTutor)
            {
                return Mal("Es menor de edad: escribe el nombre y el DNI del padre, la madre o el tutor/a legal, y marca la autorización.");
            }

            tutor = $"{nombreTutor.ToUpperInvariant()} · {dniTutor}";
        }

        var domicilio = Campo(d.Domicilio, 150);
        var localidad = Campo(d.Localidad, 100);
        var cp = Campo(d.Cp, 10);
        if (domicilio is null || localidad is null || cp is null)
        {
            return Mal("Escribe el domicilio, la localidad y el código postal.");
        }

        var prefijo = opciones.ProvinciaGestionada.ToString("D2", CultureInfo.InvariantCulture);
        if (cp.Length != 5 || !cp.All(char.IsAsciiDigit) || !cp.StartsWith(prefijo, StringComparison.Ordinal))
        {
            return Mal($"El código postal tiene que ser de La Rioja (empieza por {prefijo}). Si vives en otra comunidad, pide la licencia en su federación.");
        }

        var telefono = Campo(d.Telefono, 15);
        var email = Campo(d.Email, 150);
        if (telefono is null || telefono.Count(char.IsDigit) < 9 || email is null || !EmailValido(email))
        {
            return Mal("Escribe un teléfono y un email válidos.");
        }

        if (!d.AceptaCondiciones)
        {
            return Mal("Tienes que aceptar las condiciones de la licencia y la política de privacidad.");
        }

        var idClub = Texto.Limpio(d.IdClub);
        var clubes = await repositorio.ClubesAsync(opciones.ComunidadGestionada, ct).ConfigureAwait(false);
        if (clubes.FirstOrDefault(c => string.Equals(c.IdClub, idClub, StringComparison.Ordinal)) is not { } club)
        {
            return Mal("Elige el club de la lista.");
        }

        var fp = Texto.Limpio(d.FormaPago)?.ToUpperInvariant();
        if (ErrorPago(fp, justificante, out var extension) is { } errorPago)
        {
            return errorPago;
        }

        var tarifa = await repositorio.TarifaAsync(opciones.FederacionGestionada, "J", nacimiento.Year, Anio, ct).ConfigureAwait(false);
        if (tarifa is not { Precio: > 0 } && conPrecio)
        {
            return new(EstadoAltaLicencia.NoRenovable, Mensaje: "No hay tarifa de licencia para tu edad esta temporada. Escribe a la FEP.");
        }

        var (ficha, licencia, fallo) = await QuienEsAsync(dni, nombre, ap1, ap2, nacimiento, ct).ConfigureAwait(false);
        if (fallo is not null)
        {
            return fallo;
        }

        if (opciones.Simulacro)
        {
            return Simulacro;
        }

        var segunda = d.SegundaNacionalidad is > 0 and var otra && otra != nacionalidad ? otra : 0;
        var nueva = new NuevaLicenciaJugador(
            ficha, licencia, Anio, tarifa!.Precio, Corto(Texto.Limpio(tarifa.Texto) ?? "", 50), opciones.FederacionGestionada, club.IdClub, fp!,
            dni, nombre, ap1, ap2, genero, nacimiento, edad < 18, nacionalidad, segunda,
            espanol, espanol || Comunitarios.Contains(nacionalidad), espanol || d.Residente, !espanol && d.ResidenciaPermanente,
            domicilio, opciones.ComunidadGestionada, opciones.ProvinciaGestionada, localidad, cp, telefono, email, tutor);
        Func<int, Task<string>>? guardar = fp != "T" ? null : async numero =>
        {
            var archivo = string.Create(CultureInfo.InvariantCulture, $"licencia-{numero}-{Anio}-justificante.{extension}");
            await documentos.GuardarAsync(archivo, justificante!, ct).ConfigureAwait(false);
            return archivo;
        };
        if (await repositorio.GuardarAltaAsync(nueva, guardar, ct).ConfigureAwait(false) is not { } hecha)
        {
            // Otra petición con los mismos datos ha entrado a la vez.
            return new(EstadoAltaLicencia.NoRenovable, Mensaje: "Esa persona se acaba de dar de alta. Espera un momento y vuelve a intentarlo.");
        }

        if (fp == "T")
        {
            // Con tarjeta se avisa cuando el pago está confirmado.
            await AvisarAsync(hecha.Licencia, Anio, NombreDe(nombre, ap1, ap2), email, tarifa.Precio, fp,
                new DatosAvisoLicencia(true, dni, nacimiento.ToDateTime(TimeOnly.MinValue), telefono, club.Club, nueva.Categoria, tutor), ct).ConfigureAwait(false);
        }

        var concepto = Corto($"Licencia de jugador {Anio} · {hecha.Licencia.ToString(CultureInfo.InvariantCulture)}", 125);
        return new(EstadoAltaLicencia.Hecha, new LicenciaPedidaDto(
            Jugador, hecha.Licencia, Temporada, NombreDe(nombre, ap1, ap2), concepto, tarifa.Precio, fp!,
            fp == "P" ? Formulario(hecha.Pedido, tarifa.Precio, concepto) : null, true));
    }

    /// <summary>
    /// La ficha de la persona (<c>null</c> si es nueva) y, si es un alta de este año sin pagar, su número. El mismo DNI con otros
    /// datos, o los mismos datos con otro DNI, no se resuelven aquí (Licencias_ErrorLicencia.asp).
    /// </summary>
    private async Task<(int? Ficha, int? Licencia, RespuestaAltaLicencia? Fallo)> QuienEsAsync(
        string dni, string nombre, string ap1, string ap2, DateOnly nacimiento, CancellationToken ct)
    {
        bool Misma(FichaAltaFila f) => Igual(f.Nombre, nombre) && Igual(f.Apellido1, ap1) && Igual(f.Apellido2, ap2)
            && f.FechaNac is { } fn && DateOnly.FromDateTime(fn) == nacimiento;

        var fichas = await repositorio.FichasAltaAsync(dni, nombre, ap1, ap2, nacimiento, ct).ConfigureAwait(false);
        if (fichas.Count == 0)
        {
            return (null, null, null);
        }

        var candidatas = dni.Length > 0 ? fichas.Where(f => Documento(f.Dni) == dni).ToList() : [.. fichas];
        if (candidatas.Count == 0)
        {
            return (null, null, Mal("Ya constas en la federación con otro DNI o sin él. Escribe a la FEP para corregirlo."));
        }

        var suyas = candidatas.Where(Misma).ToList();
        if (suyas.Count == 0)
        {
            return (null, null, Mal("Ese DNI ya consta en la federación con otro nombre o fecha de nacimiento. Escribe a la FEP para corregirlo."));
        }

        foreach (var f in suyas)
        {
            var licencias = await repositorio.LicenciasFichaAsync(f.IdFicha, ct).ConfigureAwait(false);
            if (licencias.Count == 0)
            {
                continue;
            }

            var ultima = licencias.OrderByDescending(l => l.Anio ?? 0).First();
            if (ultima.Federacion != opciones.FederacionGestionada)
            {
                return (null, null, new(EstadoAltaLicencia.NoRenovable, Mensaje: "Ya has tenido licencia de otra federación autonómica. Escribe a la FEP para pedir el cambio a La Rioja."));
            }

            var sinPagar = licencias.Count == 1 && ultima.Anio == Temporada && Texto.Limpio(ultima.Tramitado)?.ToUpperInvariant() != "S"
                && Texto.Limpio(ultima.Estado)?.ToUpperInvariant() == "PE";
            return sinPagar
                ? (f.IdFicha, ultima.Licencia, null)
                : (null, null, new(EstadoAltaLicencia.NoRenovable, Mensaje: "Ya has tenido licencia de La Rioja: renuévala con tu número de licencia y tu clave personal."));
        }

        return (suyas[0].IdFicha, null, null);
    }

    /// <summary>Aviso de la licencia de jugador recién pagada con tarjeta. Si falla, el pago sigue siendo bueno.</summary>
    private async Task AvisarPagoAsync(PedidoLicenciaFila p, CancellationToken ct)
    {
        if (Texto.Limpio(p.Tipo)?.ToUpperInvariant() != "J")
        {
            return;
        }

        DatosAvisoLicencia? datos;
        try
        {
            datos = await repositorio.DatosAvisoAsync(p, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            datos = null;
        }

        await AvisarAsync(p.Licencia, p.Anio, Texto.Limpio(p.Nombre), p.Email, p.Precio ?? 0, "P", datos, ct).ConfigureAwait(false);
    }

    /// <summary>Aviso a la FEP de un alta o una renovación: una vez, con el pago confirmado o el justificante recibido.</summary>
    private async Task AvisarAsync(
        int licencia, string anio, string? nombre, string? email, decimal precio, string formaPago, DatosAvisoLicencia? d, CancellationToken ct)
    {
        if (Texto.Limpio(opciones.EmailAvisos) is not { } para || !correo.Configurado)
        {
            return;
        }

        var inv = CultureInfo.InvariantCulture;
        var que = d switch { null => "Alta o renovación", { EsAlta: true } => "Alta", _ => "Renovación" };
        var t = new StringBuilder()
            .AppendLine(inv, $"{que} de licencia de jugador de La Rioja {anio}: {licencia}")
            .AppendLine(formaPago == "T" ? "Pago: por transferencia, pendiente de comprobar el justificante" : "Pago: confirmado con tarjeta");
        void Linea(string campo, string? valor)
        {
            if (Texto.Limpio(valor) is { } v)
            {
                t.AppendLine(inv, $"{campo}: {v}");
            }
        }

        Linea("Nombre", nombre);
        Linea("DNI", d?.Dni);
        Linea("Fecha de nacimiento", d?.FechaNac?.ToString("dd/MM/yyyy", inv));
        Linea("Club", d?.Club);
        Linea("Categoría", d?.Categoria);
        t.AppendLine(CultureInfo.GetCultureInfo("es-ES"), $"Precio: {precio:0.00} €");
        Linea("Teléfono", d?.Telefono);
        Linea("Email", email);
        Linea("Padre, madre o tutor/a", d?.Tutor);

        try
        {
            await correo.EnviarAsync(new CorreoSaliente(para, Texto.Limpio(email), string.Create(inv, $"{que} de licencia {licencia} (La Rioja)"), t.ToString()), ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // El aviso es informativo: la licencia ya está guardada.
        }
    }

    /// <summary>DNI o NIE con su letra; a quien no es español también se le admite otro documento (pasaporte).</summary>
    private static bool DocumentoValido(string documento, bool espanol)
    {
        if (documento.Length == 9 && char.IsAsciiLetter(documento[8]))
        {
            var nie = "XYZ".IndexOf(documento[0], StringComparison.Ordinal);
            var numero = nie >= 0 && !espanol ? nie.ToString(CultureInfo.InvariantCulture) + documento[1..8] : documento[..8];
            if (int.TryParse(numero, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
            {
                return LetrasDni[n % 23] == documento[8];
            }
        }

        return !espanol && documento.Length is >= 5 and <= 15;
    }

    private static string? Campo(string? valor, int maximo) =>
        Texto.Limpio(valor) is { } v ? (v.Length > maximo ? v[..maximo] : v).Replace('\r', ' ').Replace('\n', ' ') : null;

    private static string Documento(string? valor) => new string((valor ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

    private static bool EmailValido(string email) =>
        MailAddress.TryCreate(email, out var m) && m.Address == email && email.Contains('.', StringComparison.Ordinal);

    private static bool Igual(string? a, string? b) =>
        string.Compare(Texto.Limpio(a) ?? "", Texto.Limpio(b) ?? "", CultureInfo.GetCultureInfo("es-ES"),
            CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) == 0;

    private static int Edad(DateOnly nacimiento, DateOnly hoy) => hoy.Year - nacimiento.Year - (hoy < nacimiento.AddYears(hoy.Year - nacimiento.Year) ? 1 : 0);
}
