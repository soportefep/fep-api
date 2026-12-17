using System.Globalization;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Application.MiPortal;
using FEP.Contracts.MiClub;
using FEP.Contracts.MiPortal;

namespace FEP.Application.MiClub;

/// <summary>Resultado del inicio de sesión de un club: el club si ha ido bien.</summary>
public sealed record ResultadoInicioSesionClub(EstadoInicioSesion Estado, ClubSesion? Club = null, string? Mensaje = null);

/// <summary>Intentos fallidos de entrar en Mi Club, por código de club (aparte de los de Mi Portal).</summary>
public sealed class IntentosSesionClub(IReloj reloj)
{
    /// <summary>Bloqueo tras <see cref="IntentosClave.Maximo"/> fallos: 1 hora, porque las claves de club antiguas son débiles.</summary>
    public static readonly TimeSpan Bloqueo = TimeSpan.FromHours(1);

    public IntentosClave Intentos { get; } = new(reloj, IntentosClave.Maximo, Bloqueo);
}

/// <summary>
/// Entrada en Mi Club: código del club y su clave (<c>SFEP_Clubes.ClaveMod</c>, la misma del censo electoral y la
/// asamblea). Como la web antigua, el código vale con o sin los ceros de delante. La clave se compara en la BD y nunca se
/// lee. Tras <see cref="IntentosClave.Maximo"/> fallos, ese club queda bloqueado <see cref="IntentosSesionClub.Bloqueo"/> (1 hora).
/// </summary>
public sealed class InicioSesionClub(IMiClubRepository repositorio, IntentosSesionClub intentos)
{
    public async Task<ResultadoInicioSesionClub> IniciarAsync(InicioSesionClubDto peticion, CancellationToken ct)
    {
        var codigo = peticion.Club?.Trim() ?? "";
        var clave = peticion.Clave?.Trim();
        if (codigo.Length is 0 or > 8 || !codigo.All(char.IsAsciiDigit) || string.IsNullOrEmpty(clave) || clave.Length > 50)
        {
            return new(EstadoInicioSesion.DatosIncorrectos, Mensaje: "Escribe el código del club y su clave.");
        }

        var numero = int.Parse(codigo, CultureInfo.InvariantCulture);
        if (numero == 0)
        {
            return new(EstadoInicioSesion.DatosIncorrectos, Mensaje: "Escribe el código del club y su clave.");
        }
        if (intentos.Intentos.Bloqueada(numero))
        {
            return new(EstadoInicioSesion.Bloqueado, Mensaje: "Demasiados intentos fallidos. Prueba de nuevo dentro de una hora.");
        }

        var codigos = new[] { codigo, codigo.PadLeft(7, '0'), "0" + codigo }.Distinct(StringComparer.Ordinal).ToList();
        if (await repositorio.AccesoAsync(codigos, ClaveWebAntigua.Candidatas(clave), ct).ConfigureAwait(false) is not { } club)
        {
            intentos.Intentos.Fallo(numero);
            return new(EstadoInicioSesion.NoCoincide, Mensaje: "El código del club o la clave no son correctos.");
        }

        intentos.Intentos.Acierto(numero);
        return new(EstadoInicioSesion.Correcto, club);
    }
}

/// <summary>
/// Mi Club: la ficha del club, los datos que cambia él mismo (cada cambio en <c>SFEP_Clubes_HistorialCambios</c>, como la
/// gestión), su clave y los torneos por equipos en los que tiene equipos, con su capitán, entrenadores, jugadores y la
/// clave de cada equipo. Banco, baja, renovación, asamblea, provincia y datos fiscales solo los cambia la federación.
/// El club sale siempre del token.
/// </summary>
public sealed class MiClub(IMiClubRepository repositorio, IReloj reloj)
{
    /// <summary>Quien firma los cambios hechos desde la web (como <c>ModQuien = 48</c> en la web antigua).</summary>
    public const int QuienWeb = 48;

    public async Task<FichaClubDto?> FichaAsync(string idClub, CancellationToken ct)
    {
        if (await repositorio.ClubAsync(idClub, reloj.AhoraMadrid.Year, ct).ConfigureAwait(false) is not { } c)
        {
            return null;
        }
        return new FichaClubDto(
            c.IdClub.Trim(), Limpio(c.Club) ?? c.IdClub.Trim(), Limpio(c.Provincia), Limpio(c.Comunidad), Si(c.Baja),
            c.Renovado is null ? null : Si(c.Renovado), Si(c.Asamblea), Datos(c),
            c.Responsable is { } r ? new ResponsableClubDto(Limpio(r.Nombre), Limpio(r.Apellidos), Limpio(r.Dni)?.ToUpperInvariant(), Limpio(r.Telefono), Limpio(r.Email)?.ToLowerInvariant()) : null,
            c.Responsable is not null);
    }

    /// <summary>Columnas del responsable en <c>SFEP_Clubes</c> (docs/sql/responsable-club.sql).</summary>
    public static readonly IReadOnlyList<string> ColumnasResponsable = ["RespNombre", "RespApellidos", "RespDni", "RespTelefono", "RespEmail"];

    /// <summary>
    /// Cambia el responsable del club para los torneos por equipos (rellena sus preinscripciones). Cada cambio queda en el
    /// historial del club, como los demás datos.
    /// </summary>
    public async Task<ResultadoCambio> CambiarResponsableAsync(string idClub, ResponsableClubDto d, CancellationToken ct)
    {
        if (await repositorio.ClubAsync(idClub, reloj.AhoraMadrid.Year, ct).ConfigureAwait(false) is not { } c)
        {
            return new(EstadoCambio.NoEncontrado);
        }
        if (c.Responsable is not { } antes)
        {
            return new(EstadoCambio.NoPermitido, null, "Todavía no se puede guardar el responsable: la federación está preparando este apartado.");
        }

        var nombre = Texto(d.Nombre);
        var apellidos = Texto(d.Apellidos);
        if (nombre.Length is < 2 or > 100)
        {
            return ResultadoCambio.Mal("nombre", "Escribe el nombre del responsable.");
        }
        if (apellidos.Length is < 2 or > 150)
        {
            return ResultadoCambio.Mal("apellidos", "Escribe los apellidos del responsable.");
        }
        var dni = string.Concat(Texto(d.Dni).Where(char.IsAsciiLetterOrDigit)).ToUpperInvariant();
        if (!DniONie(dni))
        {
            return ResultadoCambio.Mal("dni", "Escribe un DNI o NIE válido, con su letra (p. ej. 12345678Z).");
        }
        var telefono = Texto(d.Telefono);
        if (Cifras(telefono).Length is < 9 or > 15 || telefono.Length > 30)
        {
            return ResultadoCambio.Mal("telefono", "El teléfono tiene de 9 a 15 cifras.");
        }
        var email = Texto(d.Email).ToLowerInvariant();
        if (email.Length > 150 || !MiPortal.MiPortal.EmailValido(email))
        {
            return ResultadoCambio.Mal("email", "Escribe un email válido del responsable.");
        }

        var nuevo = new (string Columna, string Etiqueta, string Anterior, string Nuevo)[]
        {
            ("RespNombre", "Responsable equipos: nombre", Texto(antes.Nombre), nombre),
            ("RespApellidos", "Responsable equipos: apellidos", Texto(antes.Apellidos), apellidos),
            ("RespDni", "Responsable equipos: DNI", Texto(antes.Dni).ToUpperInvariant(), dni),
            ("RespTelefono", "Responsable equipos: teléfono", Texto(antes.Telefono), telefono),
            ("RespEmail", "Responsable equipos: email", Texto(antes.Email).ToLowerInvariant(), email),
        };
        var cambios = nuevo.Where(n => !string.Equals(n.Anterior, n.Nuevo, StringComparison.Ordinal)).ToList();
        if (cambios.Count == 0)
        {
            return ResultadoCambio.Hecho;
        }

        await repositorio.GuardarDatosAsync(
            idClub,
            new DatosClubNuevos(cambios.ToDictionary(n => n.Columna, n => (object?)n.Nuevo, StringComparer.Ordinal)),
            [.. cambios.Select(n => new CambioHistorial(n.Etiqueta, n.Anterior, n.Nuevo))],
            reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false);
        return ResultadoCambio.Hecho;
    }

    /// <summary>
    /// Torneos por equipos de clubes en los que el club puede participar y que tienen abierto el plazo de preinscripción o
    /// el de inscripción de equipos, con sus preinscripciones. El código de una preinscripción solo sale cuando la federación
    /// ya lo ha mandado (<c>MandadoMail</c>): antes revisa la autorización y el pago.
    /// </summary>
    public async Task<IReadOnlyList<PruebaAbiertaClubDto>> PruebasAbiertasAsync(string idClub, CancellationToken ct)
    {
        var ahora = reloj.AhoraMadrid.DateTime;
        var pruebas = (await repositorio.PruebasAbiertasAsync(idClub, ahora.Year, ahora, ct).ConfigureAwait(false))
            .Where(p => p.Participa)
            .Select(p => (Fila: p, FinPre: PreinscripcionClub.Plazo(p.Preinscripcion, p.FinPreinscripcion, p.FinInscripcion)))
            .Select(p => (p.Fila, p.FinPre, Pre: p.FinPre > ahora, Crear: p.Fila.FinInscripcion > ahora))
            .Where(p => p.Pre || p.Crear)
            .ToList();
        if (pruebas.Count == 0)
        {
            return [];
        }

        var preinscripciones = (await repositorio.PreinscripcionesAsync(idClub, [.. pruebas.Select(p => p.Fila.IdPrueba).Distinct()], ct).ConfigureAwait(false))
            .ToLookup(p => p.IdPrueba);
        return [.. pruebas
            .OrderBy(p => p.Fila.FechaInicio ?? DateTime.MaxValue).ThenBy(p => p.Fila.IdPrueba)
            .Select(p => new PruebaAbiertaClubDto(
                p.Fila.IdPrueba, Limpio(p.Fila.Torneo) ?? "Torneo " + p.Fila.IdPrueba.ToString(CultureInfo.InvariantCulture),
                Limpio(p.Fila.Sede), Limpio(p.Fila.Provincia), p.Fila.FechaInicio, p.Fila.FechaFin, p.FinPre, p.Fila.FinInscripcion,
                p.Pre, p.Crear,
                [.. preinscripciones[p.Fila.IdPrueba].OrderBy(x => x.IdAcceso).Select(x =>
                {
                    var estado = EstadoPreinscripcion(x);
                    return new PreinscripcionMiClubDto(x.IdAcceso, estado, estado == "validada" ? Limpio(x.Codigo) : null,
                        Math.Max(x.EquiposMasc ?? 0, 0), Math.Max(x.EquiposFem ?? 0, 0), Math.Max(x.EquiposMix ?? 0, 0), x.EquiposCreados);
                })]))];
    }

    /// <summary>Validada si la federación ya mandó el código; si no, en revisión si está pagada (o es gratis o por transferencia).</summary>
    internal static string EstadoPreinscripcion(PreinscripcionClubFila p) =>
        Limpio(p.MandadoMail) is not null && Limpio(p.Codigo) is not null ? "validada"
        : PagoEquipos.EsPagado(p.CodigoPasarela) || PagoEquipos.PorTransferencia(p.Fp) || p.Precio is not > 0 ? "en-revision"
        : "pendiente-pago";

    /// <summary>DNI (8 cifras y letra) o NIE (X, Y o Z, 7 cifras y letra), con la letra correcta.</summary>
    public static bool DniONie(string documento)
    {
        if (documento.Length != 9 || !char.IsAsciiLetterUpper(documento[8]))
        {
            return false;
        }
        var inicio = "XYZ".IndexOf(documento[0], StringComparison.Ordinal);
        var numero = inicio >= 0 ? inicio.ToString(CultureInfo.InvariantCulture) + documento[1..8] : documento[..8];
        return numero.All(char.IsAsciiDigit) && "TRWAGMYFPDXBNJZSQVHLCKE"[int.Parse(numero, CultureInfo.InvariantCulture) % 23] == documento[8];
    }

    public async Task<IReadOnlyList<TorneoClubDto>?> TorneosAsync(string idClub, CancellationToken ct)
    {
        var equipos = await repositorio.EquiposAsync(idClub, ct).ConfigureAwait(false);
        if (equipos.Count == 0)
        {
            return [];
        }

        var jugadores = (await repositorio.JugadoresAsync([.. equipos.Select(e => e.IdEquipo).Distinct()], ct).ConfigureAwait(false))
            .ToLookup(j => j.IdEquipo);
        var licenciasTecnicos = equipos.SelectMany(e => e.Entrenadores).Distinct().ToList();
        var tecnicos = licenciasTecnicos.Count == 0
            ? new Dictionary<int, string>()
            : await repositorio.TecnicosAsync(licenciasTecnicos, ct).ConfigureAwait(false);

        return [.. equipos
            .GroupBy(e => e.IdPrueba)
            .Select(g =>
            {
                var t = g.First();
                return new TorneoClubDto(
                    t.IdPrueba, Limpio(t.Torneo) ?? "Torneo " + t.IdPrueba.ToString(CultureInfo.InvariantCulture), Limpio(t.Sede),
                    Limpio(t.Provincia), t.FechaInicio, t.FechaFin, t.FinInscripcion,
                    [.. g.OrderBy(e => Limpio(e.Genero)).ThenBy(e => e.NumEquipo ?? int.MaxValue).ThenBy(e => e.IdEquipo).Select(e => new EquipoClubDto(
                        e.IdEquipo, Limpio(e.NombreEquipo), e.NumEquipo, Limpio(e.Categoria), Limpio(e.Genero)?.ToUpperInvariant(), Limpio(e.Clave),
                        Limpio(e.Aceptado) is { } a ? Si(a) : null,
                        Limpio(e.Capitan) is null && e.LicenciaCapitan is null && Limpio(e.Telefono) is null && Limpio(e.Email) is null
                            ? null
                            : new CapitanEquipoDto(Limpio(e.Capitan), e.LicenciaCapitan, Limpio(e.Telefono), Limpio(e.Email)?.ToLowerInvariant()),
                        Limpio(e.Responsable),
                        [.. e.Entrenadores.Distinct().Select(l => new PersonaEquipoDto(l, tecnicos.TryGetValue(l, out var n) ? n : null))],
                        [.. jugadores[e.IdEquipo].Select(j => new JugadorEquipoDto(j.Licencia, Limpio(j.Nombre) ?? "", Limpio(j.Categoria), Limpio(j.Genero)?.ToUpperInvariant()))]))]);
            })
            .OrderByDescending(t => t.FechaInicio ?? DateTime.MinValue)
            .ThenByDescending(t => t.IdPrueba)];
    }

    public async Task<ResultadoCambio> CambiarDatosAsync(string idClub, DatosClubDto d, CancellationToken ct)
    {
        if (await repositorio.ClubAsync(idClub, reloj.AhoraMadrid.Year, ct).ConfigureAwait(false) is not { } c)
        {
            return new(EstadoCambio.NoEncontrado);
        }

        var nombre = Texto(d.Nombre);
        if (nombre.Length is < 3 or > 100)
        {
            return ResultadoCambio.Mal("nombre", "El nombre del club tiene de 3 a 100 caracteres.");
        }
        var email = Texto(d.Email).ToLowerInvariant();
        if (!MiPortal.MiPortal.EmailValido(email))
        {
            return ResultadoCambio.Mal("email", "Escribe un email válido: es al que la federación manda los avisos y la clave.");
        }
        var cp = Texto(d.CodigoPostal);
        if (cp.Length > 0 && (cp.Length != 5 || !cp.All(char.IsAsciiDigit)))
        {
            return ResultadoCambio.Mal("codigoPostal", "El código postal tiene 5 cifras.");
        }
        foreach (var (campo, valor) in new[] { ("telefono", d.Telefono), ("telefono2", d.Telefono2), ("fax", d.Fax) })
        {
            var cifras = Cifras(valor);
            if (Texto(valor).Length > 0 && cifras.Length is < 9 or > 15)
            {
                return ResultadoCambio.Mal(campo, "El teléfono tiene de 9 a 15 cifras.");
            }
        }
        if (Cifras(d.Telefono).Length == 0)
        {
            return ResultadoCambio.Mal("telefono", "Escribe al menos un teléfono de contacto.");
        }
        var web = Texto(d.Web);
        if (web.Length > 0 && (web.Length > 150 || web.Contains(' ', StringComparison.Ordinal) || !web.Contains('.', StringComparison.Ordinal)))
        {
            return ResultadoCambio.Mal("web", "Escribe la dirección de la web, p. ej. www.miclub.es.");
        }
        var cif = Texto(d.Cif).ToUpperInvariant().Replace("-", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal);
        if (cif.Length > 0 && (cif.Length is < 8 or > 12 || !cif.All(char.IsAsciiLetterOrDigit)))
        {
            return ResultadoCambio.Mal("cif", "El CIF tiene de 8 a 12 letras y cifras.");
        }
        foreach (var (campo, valor) in new[] { ("pistasCubiertasCristal", d.PistasCubiertasCristal), ("pistasCubiertasMuro", d.PistasCubiertasMuro),
                     ("pistasDescubiertasCristal", d.PistasDescubiertasCristal), ("pistasDescubiertasMuro", d.PistasDescubiertasMuro),
                     ("pistasIndividuales", d.PistasIndividuales) })
        {
            if (valor is < 0 or > 200)
            {
                return ResultadoCambio.Mal(campo, "El número de pistas va de 0 a 200.");
            }
        }
        if (Coordenada(d.Latitud, 90) is not { } latitud)
        {
            return ResultadoCambio.Mal("latitud", "La latitud es un número entre -90 y 90, con punto decimal (p. ej. 40.4168).");
        }
        if (Coordenada(d.Longitud, 180) is not { } longitud)
        {
            return ResultadoCambio.Mal("longitud", "La longitud es un número entre -180 y 180, con punto decimal (p. ej. -3.7038).");
        }
        foreach (var (campo, valor, maximo) in new[] { ("direccion", d.Direccion, 150), ("localidad", d.Localidad, 100), ("contacto", d.Contacto, 100),
                     ("presidente", d.Presidente, 100), ("numRegistro", d.NumRegistro, 50) })
        {
            if (Texto(valor).Length > maximo)
            {
                return ResultadoCambio.Mal(campo, $"Como mucho {maximo} caracteres.");
            }
        }

        var nuevo = new (string Columna, string Etiqueta, object? Valor, string Anterior, string Nuevo)[]
        {
            ("Club", "Nombre Club", nombre, Texto(c.Club), nombre),
            ("Direccion", "Dirección", Texto(d.Direccion), Texto(c.Direccion), Texto(d.Direccion)),
            ("Localidad", "Localidad", Texto(d.Localidad), Texto(c.Localidad), Texto(d.Localidad)),
            ("CP", "Código Postal", cp, Texto(c.CP), cp),
            ("Telefono", "Teléfono", Texto(d.Telefono), Texto(c.Telefono), Texto(d.Telefono)),
            ("Telefono2", "Teléfono2", Texto(d.Telefono2), Texto(c.Telefono2), Texto(d.Telefono2)),
            ("Fax", "Fax", Texto(d.Fax), Texto(c.Fax), Texto(d.Fax)),
            ("Email", "Email", email, Texto(c.Email).ToLowerInvariant(), email),
            ("Web", "Web", web, Texto(c.Web), web),
            ("Contacto", "Contacto", Texto(d.Contacto), Texto(c.Contacto), Texto(d.Contacto)),
            ("Presidente", "Presidente", Texto(d.Presidente), Texto(c.Presidente), Texto(d.Presidente)),
            ("CIF", "CIF", cif, Texto(c.Cif), cif),
            ("NumRegistro", "Número de Registro", Texto(d.NumRegistro), Texto(c.NumRegistro), Texto(d.NumRegistro)),
            ("PistasCubCristal", "Pistas Cubiertas Cristal", d.PistasCubiertasCristal ?? 0, Num(c.PistasCubCristal), Num(d.PistasCubiertasCristal)),
            ("PistasCubMuro", "Pistas Cubiertas Muro", d.PistasCubiertasMuro ?? 0, Num(c.PistasCubMuro), Num(d.PistasCubiertasMuro)),
            ("PistasDesCristal", "Pistas Descubiertas Cristal", d.PistasDescubiertasCristal ?? 0, Num(c.PistasDesCristal), Num(d.PistasDescubiertasCristal)),
            ("PistasDesMuro", "Pistas Descubiertas Muro", d.PistasDescubiertasMuro ?? 0, Num(c.PistasDesMuro), Num(d.PistasDescubiertasMuro)),
            ("PistasInd", "Pistas Individuales", d.PistasIndividuales ?? 0, Num(c.PistasInd), Num(d.PistasIndividuales)),
            ("ReservaWeb", "Reserva Web", SN(d.ReservaWeb), SN(Si(c.ReservaWeb)), SN(d.ReservaWeb)),
            ("ReservaSMS", "Reserva SMS", SN(d.ReservaSms), SN(Si(c.ReservaSms)), SN(d.ReservaSms)),
            ("ReservaTelf", "Reserva Teléfono", SN(d.ReservaTelefono), SN(Si(c.ReservaTelf)), SN(d.ReservaTelefono)),
            ("Clases", "Organiza Clases", SN(d.Clases), SN(Si(c.Clases)), SN(d.Clases)),
            ("OrganizaPartidos", "Organiza Partidos", SN(d.OrganizaPartidos), SN(Si(c.OrganizaPartidos)), SN(d.OrganizaPartidos)),
            ("Latitud", "Latitud", latitud, Texto(c.Latitud), latitud),
            ("Longitud", "Longitud", longitud, Texto(c.Longitud), longitud),
        };

        var cambios = nuevo.Where(n => !string.Equals(n.Anterior, n.Nuevo, StringComparison.Ordinal)).ToList();
        if (cambios.Count == 0)
        {
            return ResultadoCambio.Hecho;
        }

        await repositorio.GuardarDatosAsync(
            idClub,
            new DatosClubNuevos(cambios.ToDictionary(n => n.Columna, n => n.Valor, StringComparer.Ordinal)),
            [.. cambios.Select(n => new CambioHistorial(n.Etiqueta, n.Anterior, n.Nuevo))],
            reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false);
        return ResultadoCambio.Hecho;
    }

    public async Task<ResultadoCambio> CambiarClaveAsync(string idClub, CambioClaveDto d, CancellationToken ct)
    {
        var actual = d.Actual?.Trim() ?? "";
        var nueva = d.Nueva?.Trim() ?? "";
        if (actual.Length is 0 or > 50)
        {
            return ResultadoCambio.Mal("actual", "Escribe la clave actual del club.");
        }
        if (!ClaveWebAntigua.Valida(nueva))
        {
            return ResultadoCambio.Mal("nueva", "La clave nueva tiene de 8 a 10 letras o cifras (también . _ ! * #).");
        }
        if (nueva == actual)
        {
            return ResultadoCambio.Mal("nueva", "La clave nueva es igual que la actual.");
        }

        return await repositorio.CambiarClaveAsync(idClub, ClaveWebAntigua.Candidatas(actual), nueva, reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false)
            ? ResultadoCambio.Hecho
            : new(EstadoCambio.NoPermitido, "actual", "La clave actual no es correcta.");
    }

    private static DatosClubDto Datos(ClubFila c) => new(
        Limpio(c.Club), Limpio(c.Direccion), Limpio(c.Localidad), Limpio(c.CP), Limpio(c.Telefono), Limpio(c.Telefono2), Limpio(c.Fax),
        Limpio(c.Email)?.ToLowerInvariant(), Limpio(c.Web), Limpio(c.Contacto), Limpio(c.Presidente), Limpio(c.Cif), Limpio(c.NumRegistro),
        c.PistasCubCristal, c.PistasCubMuro, c.PistasDesCristal, c.PistasDesMuro, c.PistasInd,
        Si(c.ReservaWeb), Si(c.ReservaSms), Si(c.ReservaTelf), Si(c.Clases), Si(c.OrganizaPartidos), Limpio(c.Latitud), Limpio(c.Longitud));

    /// <summary>Coordenada vacía (""), o el número con punto decimal dentro de ±máximo; null si no es válida.</summary>
    internal static string? Coordenada(string? valor, int maximo)
    {
        var v = Texto(valor).Replace(',', '.');
        if (v.Length == 0)
        {
            return "";
        }
        return v.Length <= 20 && decimal.TryParse(v, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n)
               && Math.Abs(n) <= maximo
            ? n.ToString(CultureInfo.InvariantCulture)
            : null;
    }

    private static string Texto(string? s) => string.Join(' ', (s ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim();

    private static string Cifras(string? s) => string.Concat((s ?? "").Where(char.IsAsciiDigit));

    private static string Num(int? n) => (n ?? 0).ToString(CultureInfo.InvariantCulture);

    private static string SN(bool b) => b ? "S" : "N";

    private static bool Si(string? s) => string.Equals(s?.Trim(), "S", StringComparison.OrdinalIgnoreCase);

    private static string? Limpio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
