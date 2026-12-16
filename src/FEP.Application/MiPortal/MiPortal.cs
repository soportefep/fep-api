using System.Globalization;
using System.Net.Mail;
using FEP.Application.Comun;
using FEP.Application.Rankings;
using FEP.Contracts.MiPortal;

namespace FEP.Application.MiPortal;

/// <summary>Cómo ha ido un cambio.</summary>
public enum EstadoCambio
{
    Hecho,
    Invalido,
    NoPermitido,
    NoEncontrado,
}

/// <summary>Resultado de un cambio: si no se ha hecho, en qué campo y por qué.</summary>
public sealed record ResultadoCambio(EstadoCambio Estado, string? Campo = null, string? Mensaje = null)
{
    public static readonly ResultadoCambio Hecho = new(EstadoCambio.Hecho);

    public static ResultadoCambio Mal(string campo, string mensaje) => new(EstadoCambio.Invalido, campo, mensaje);
}

/// <summary>Carné en PDF.</summary>
public sealed record CarnetArchivo(byte[] Pdf, string Nombre);

/// <summary>
/// Mi Portal (antes Licencias_TuLicenciaOk.asp y Licencias_TuLicenciaAct.asp): la ficha, las licencias, el carné, la
/// competición y los cambios que la persona puede hacer ella misma (contacto, comunicaciones, clave y club nacional),
/// cada uno apuntado en <c>SFEP_HistorialCambios</c> como hacía la web antigua. La ficha sale siempre del token.
/// </summary>
public sealed class MiPortal(IMiPortalRepository repositorio, IFotosFicha fotos, IReloj reloj)
{
    private int Anio => reloj.AhoraMadrid.Year;

    public async Task<PerfilDto?> PerfilAsync(int idFicha, CancellationToken ct)
    {
        if (await repositorio.FichaAsync(idFicha, ct).ConfigureAwait(false) is not { } f)
        {
            return null;
        }

        var licencias = await repositorio.LicenciasAsync(f, Anio, ct).ConfigureAwait(false);
        var sanciones = await repositorio.SancionesAsync(idFicha, ct).ConfigureAwait(false);
        var gestora = Gestora(licencias);
        return new PerfilDto(
            Limpio(f.Nombre) ?? "", Limpio(f.Apellido1), Limpio(f.Apellido2), Limpio(f.Dni),
            f.FechaNac is { } n ? DateOnly.FromDateTime(n) : null, Limpio(f.Genero)?.ToUpperInvariant(),
            f.LicenciaJugador is > 0 ? FotosJugador.De(f.LicenciaJugador.Value, f.Foto) : null,
            new ContactoDto(Limpio(f.Domicilio), Limpio(f.Localidad), Limpio(f.CP), f.IdProvincia is > 0 ? f.IdProvincia : null,
                Limpio(f.Provincia), Limpio(f.Comunidad), Limpio(f.Telefono), Limpio(f.Movil), Limpio(f.Email)?.ToLowerInvariant(),
                !string.Equals(Limpio(f.EnvioEmail), "N", StringComparison.OrdinalIgnoreCase)),
            gestora is null, gestora,
            [.. Licencias(f, licencias)],
            [.. sanciones.Select(s => new SancionDto(s.Fecha, Limpio(s.Torneo), Limpio(s.Sancion), Si(s.InhabilitaNacional), Si(s.InhabilitaProvincial)))]);
    }

    public async Task<CompeticionPortalDto?> CompeticionAsync(int idFicha, CancellationToken ct)
    {
        if (await repositorio.FichaAsync(idFicha, ct).ConfigureAwait(false) is not { } f)
        {
            return null;
        }

        var licencia = f.LicenciaJugador is > 0 ? f.LicenciaJugador.Value : f.LicenciaSilla ?? 0;
        if (licencia <= 0)
        {
            return new CompeticionPortalDto([], [], [], []);
        }

        var (inscripciones, enJuego, abiertos, historial) = await repositorio.CompeticionAsync(
            licencia, f.FechaNac?.Year, Limpio(f.Genero)?.ToUpperInvariant(), reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false);
        return new CompeticionPortalDto(
            [.. inscripciones.Select(i => new InscripcionPortalDto(
                i.IdPrueba, Limpio(i.Torneo), Limpio(i.Club), i.FechaInicio, i.FechaFin, i.FechaInscripcion, Limpio(i.Categoria),
                Limpio(i.Genero), Limpio(i.Jug1Licencia == licencia ? i.Jugador2 : i.Jugador1), Limpio(i.Aleatorio)?.Replace(" ", "", StringComparison.Ordinal)))],
            [.. enJuego.Select(Torneo)],
            [.. abiertos.Select(Torneo)],
            [.. historial.Select(h => new HistorialPortalDto(Limpio(h.Torneo), h.FechaFin, h.IdFederacion == 0, Limpio(h.Categoria), Nivel(h.Nivel), Avance(h.Avance)))]);
    }

    /// <summary>Carné de la licencia de ese tipo si está vigente (tramitada y de este año); si no, <c>null</c>.</summary>
    public async Task<CarnetArchivo?> CarnetAsync(int idFicha, string tipo, CancellationToken ct)
    {
        if (await repositorio.FichaAsync(idFicha, ct).ConfigureAwait(false) is not { } f)
        {
            return null;
        }

        var licencias = await repositorio.LicenciasAsync(f, Anio, ct).ConfigureAwait(false);
        var l = Licencias(f, licencias).FirstOrDefault(x => string.Equals(x.Tipo, tipo, StringComparison.OrdinalIgnoreCase));
        if (l is not { Carnet: true })
        {
            return null;
        }

        var fila = licencias.First(x => x.Tipo == l.Tipo);
        var foto = string.Equals(Limpio(f.Foto), "S", StringComparison.OrdinalIgnoreCase) && f.LicenciaJugador is > 0
            ? await fotos.FotoAsync(f.LicenciaJugador.Value, ct).ConfigureAwait(false)
            : null;
        var apellidos = string.Join(' ', new[] { Limpio(f.Apellido1), Limpio(f.Apellido2) }.Where(s => !string.IsNullOrEmpty(s)));
        var pdf = CarnetPdf.Generar(new CarnetDatos(
            Limpio(f.Nombre) ?? "", apellidos, Limpio(f.Dni), l.TipoNombre, l.Numero, Anio, l.ClubLicencia,
            fila.IdFederacion == 19 ? "Federación Española de Pádel" : l.Federacion, Validez(fila), f.FechaNac, foto));
        return new CarnetArchivo(pdf, string.Create(CultureInfo.InvariantCulture, $"carnet-fep-{l.Tipo}{l.Numero}-{Anio}.pdf"));
    }

    public async Task<ResultadoCambio> CambiarContactoAsync(int idFicha, CambioContactoDto d, CancellationToken ct)
    {
        if (await repositorio.FichaAsync(idFicha, ct).ConfigureAwait(false) is not { } f)
        {
            return new(EstadoCambio.NoEncontrado);
        }

        var cambios = new List<CambioHistorial>();
        var envioAntes = !string.Equals(Limpio(f.EnvioEmail), "N", StringComparison.OrdinalIgnoreCase);
        if (envioAntes != d.RecibirComunicaciones)
        {
            cambios.Add(new("Envio Mailing", envioAntes ? "SI" : "NO", d.RecibirComunicaciones ? "SI" : "NO"));
        }

        var licencias = await repositorio.LicenciasAsync(f, Anio, ct).ConfigureAwait(false);
        ContactoNuevo? contacto = null;
        if (Gestora(licencias) is null)
        {
            var domicilio = Mayus(d.Domicilio);
            var localidad = Mayus(d.Localidad);
            var cp = Cifras(d.CodigoPostal);
            var telefono = Cifras(d.Telefono);
            var movil = Cifras(d.Movil);
            var email = d.Email?.Trim().ToLowerInvariant() ?? "";
            if (domicilio.Length is 0 or > 100)
            {
                return ResultadoCambio.Mal("domicilio", "Escribe tu domicilio (como mucho 100 caracteres).");
            }
            if (localidad.Length is 0 or > 100)
            {
                return ResultadoCambio.Mal("localidad", "Escribe tu localidad (como mucho 100 caracteres).");
            }
            if (cp.Length != 5)
            {
                return ResultadoCambio.Mal("codigoPostal", "El código postal tiene 5 cifras.");
            }
            if (d.IdProvincia is not > 0 || await repositorio.ProvinciaAsync(d.IdProvincia.Value, ct).ConfigureAwait(false) is not { } provincia)
            {
                return ResultadoCambio.Mal("idProvincia", "Elige tu provincia.");
            }
            if (telefono.Length is > 0 and (< 9 or > 15))
            {
                return ResultadoCambio.Mal("telefono", "El teléfono tiene de 9 a 15 cifras.");
            }
            if (movil.Length is > 0 and (< 9 or > 15))
            {
                return ResultadoCambio.Mal("movil", "El móvil tiene de 9 a 15 cifras.");
            }
            if (telefono.Length == 0 && movil.Length == 0)
            {
                return ResultadoCambio.Mal("movil", "Escribe al menos un teléfono.");
            }
            if (!EmailValido(email))
            {
                return ResultadoCambio.Mal("email", "Escribe un email válido.");
            }

            contacto = new ContactoNuevo(domicilio, localidad, cp, provincia.IdProvincia, provincia.IdComunidad,
                telefono.Length == 0 ? null : telefono, movil.Length == 0 ? null : movil, email);
            void Comparar(string campo, string? antes, string? despues)
            {
                if (!string.Equals(antes ?? "", despues ?? "", StringComparison.OrdinalIgnoreCase))
                {
                    cambios.Add(new(campo, antes ?? "", despues ?? ""));
                }
            }
            Comparar("Domicilio", Limpio(f.Domicilio), domicilio);
            Comparar("Localidad", Limpio(f.Localidad), localidad);
            Comparar("Código Postal", Limpio(f.CP), cp);
            Comparar("Comunidad", Limpio(f.Comunidad), Limpio(provincia.Comunidad));
            Comparar("Provincia", Limpio(f.Provincia), Limpio(provincia.Provincia));
            Comparar("Teléfono", Limpio(f.Telefono), contacto.Telefono);
            Comparar("Móvil", Limpio(f.Movil), contacto.Movil);
            Comparar("Email", Limpio(f.Email), email);
        }

        if (cambios.Count > 0)
        {
            await repositorio.GuardarContactoAsync(idFicha, contacto, d.RecibirComunicaciones, cambios, reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false);
        }
        return ResultadoCambio.Hecho;
    }

    public async Task<ResultadoCambio> CambiarClaveAsync(int idFicha, CambioClaveDto d, CancellationToken ct)
    {
        var actual = d.Actual?.Trim() ?? "";
        var nueva = d.Nueva?.Trim() ?? "";
        if (actual.Length is 0 or > 50)
        {
            return ResultadoCambio.Mal("actual", "Escribe tu clave actual.");
        }
        if (!ClaveWebAntigua.Valida(nueva))
        {
            return ResultadoCambio.Mal("nueva", "La clave nueva tiene de 8 a 10 letras o cifras (también . _ ! * #).");
        }
        if (nueva == actual)
        {
            return ResultadoCambio.Mal("nueva", "La clave nueva es igual que la actual.");
        }

        return await repositorio.CambiarClaveAsync(idFicha, ClaveWebAntigua.Candidatas(actual), nueva, reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false)
            ? ResultadoCambio.Hecho
            : new(EstadoCambio.NoPermitido, "actual", "La clave actual no es correcta.");
    }

    public async Task<ResultadoCambio> CambiarClubNacionalAsync(int idFicha, CambioClubNacionalDto d, CancellationToken ct)
    {
        var idClub = d.IdClub?.Trim() ?? "";
        if (idClub.Length is 0 or > 20)
        {
            return ResultadoCambio.Mal("idClub", "Elige un club.");
        }
        if (await repositorio.FichaAsync(idFicha, ct).ConfigureAwait(false) is not { } f)
        {
            return new(EstadoCambio.NoEncontrado);
        }

        var licencias = await repositorio.LicenciasAsync(f, Anio, ct).ConfigureAwait(false);
        if (Licencias(f, licencias).FirstOrDefault(l => l.Tipo == "J") is not { PuedeCambiarClubNacional: true } jugador)
        {
            return new(EstadoCambio.NoPermitido, "idClub",
                "Solo puedes cambiar el club nacional con la licencia de jugador de este año tramitada y si aún no has jugado con otro equipo.");
        }
        if (await repositorio.ClubActivoAsync(idClub, ct).ConfigureAwait(false) is not { } nombre)
        {
            return ResultadoCambio.Mal("idClub", "Ese club no existe o está de baja.");
        }
        if (string.Equals(jugador.IdClubNacional, idClub, StringComparison.OrdinalIgnoreCase))
        {
            return ResultadoCambio.Hecho;
        }

        var cambio = new CambioHistorial("Club Nacional", jugador.ClubNacional ?? "", Limpio(nombre) ?? idClub);
        return await repositorio.CambiarClubNacionalAsync(idFicha, Anio, idClub, cambio, reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false)
            ? ResultadoCambio.Hecho
            : new(EstadoCambio.NoPermitido, "idClub", "Ya no se puede cambiar el club nacional de esta licencia.");
    }

    private IEnumerable<LicenciaPortalDto> Licencias(FichaPortalFila f, IReadOnlyList<LicenciaPortalFila> filas)
    {
        foreach (var (tipo, numero) in new[] { ("J", f.LicenciaJugador), ("S", f.LicenciaSilla), ("T", f.LicenciaTecnico), ("A", f.LicenciaArbitro) })
        {
            if (numero is not > 0)
            {
                continue;
            }

            var l = filas.FirstOrDefault(x => x.Tipo == tipo);
            var tramitada = Si(l?.Tramitado);
            var vigente = tramitada && l?.Anio == Anio;
            var idClubNacional = Limpio(l?.IdClubNacional);
            if (idClubNacional is "--" or "0")
            {
                idClubNacional = null;
            }
            var nombre = tipo switch
            {
                "J" => "Jugador",
                "S" => "Jugador en silla",
                "T" => string.Equals(Limpio(l?.TipoTecnico), "MON", StringComparison.OrdinalIgnoreCase) ? "Técnico (monitor)" : "Técnico (entrenador)",
                _ => "Árbitro",
            };
            var torneoNac = Limpio(l?.TorneoNac);
            yield return new LicenciaPortalDto(
                tipo, nombre, numero.Value, l?.Anio, tramitada, vigente, Limpio(l?.Federacion), Limpio(l?.Categoria),
                tipo is "J" or "S" ? Limpio(l?.ClubLicencia) : null,
                tipo == "J" && idClubNacional is not null ? Limpio(l?.ClubNacional) ?? idClubNacional : null,
                tipo == "J" ? idClubNacional : null,
                tipo == "J" && vigente && torneoNac is null or "0",
                Si(l?.Prelicencia), vigente);
        }
    }

    /// <summary>Federación territorial que gestiona la ficha (la de la última licencia de jugador, si tiene <c>GestInd</c>).</summary>
    private static string? Gestora(IReadOnlyList<LicenciaPortalFila> licencias) =>
        licencias.FirstOrDefault(l => l.Tipo == "J") is { } j && Si(j.GestInd) ? Limpio(j.Federacion) ?? "tu federación territorial" : null;

    private DateTime Validez(LicenciaPortalFila l)
    {
        if (l.FechaFinLicencia is { } fin && fin.Year == Anio)
        {
            return fin;
        }
        var categoria = l.Categoria?.ToUpperInvariant() ?? "";
        return categoria.Contains("TRIMESTRAL", StringComparison.Ordinal) ? new DateTime(Anio, 3, 31)
            : categoria.Contains("SEMESTRAL", StringComparison.Ordinal) ? new DateTime(Anio, 6, 30)
            : new DateTime(Anio, 12, 31);
    }

    private static TorneoPortalDto Torneo(TorneoPortalFila t) =>
        new(t.IdPrueba, Limpio(t.Torneo), Limpio(t.Club), Limpio(t.Provincia), t.FechaInicio, t.FechaFin, t.FechaInscripcion);

    /// <summary>Cuadro según el nivel, como la web antigua.</summary>
    internal static string? Nivel(int? n) => n switch
    {
        1 => "Primera", 2 => "Segunda", 3 => "Tercera", 4 => "Cuarta", 5 => "Quinta", 6 => "Sexta", 7 => "Séptima", 8 => "Octava",
        9 => "Novena", 10 => "Décima", 11 => "Undécima", 21 => "Previa", 31 => "Pre-previa", 201 => "Previa 2ª", 301 => "Previa 3ª",
        401 => "Previa 4ª", 501 => "Previa 5ª", _ => null,
    };

    /// <summary>Ronda alcanzada según el avance, como la web antigua.</summary>
    internal static string? Avance(int? a) => a switch
    {
        0 => "Campeón", 1 => "Finalista", 2 => "Semifinales", 3 => "Cuartos de final", 4 => "Octavos de final", 5 => "Dieciseisavos",
        6 => "Treintaidosavos", 7 => "Ronda de 64", 8 => "Ronda de 128", _ => null,
    };

    internal static bool EmailValido(string email)
    {
        if (email.Length is < 6 or > 100 || email.Contains(' ', StringComparison.Ordinal) || !email.Contains('.', StringComparison.Ordinal))
        {
            return false;
        }
        try
        {
            var m = new MailAddress(email);
            return m.Address == email && m.Host.Contains('.', StringComparison.Ordinal);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string Mayus(string? s) => string.Join(' ', (s ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    private static string Cifras(string? s) => string.Concat((s ?? "").Where(char.IsAsciiDigit));

    private static bool Si(string? s) => string.Equals(s?.Trim(), "S", StringComparison.OrdinalIgnoreCase);

    private static string? Limpio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
