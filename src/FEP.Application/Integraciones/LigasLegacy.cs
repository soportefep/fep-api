using System.Globalization;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Legacy;

namespace FEP.Application.Integraciones;

/// <summary>
/// Fachada Legacy de ligas por equipos (lectura): Ligas_Listado, Ligas_Info, Ligas_Categorias, Ligas_Clasificacion,
/// Ligas_DetalleEquipo, Ligas_Documentos y Equipos_Listado, con la MISMA respuesta que la API antigua (ver
/// docs/api-antigua/ligas.md). Los parámetros ya llegan limpios (variante A) y comprobados por el controlador.
/// </summary>
public sealed class LigasLegacy(ILigasRepository repositorio)
{
    public const string Correcto = "OK";

    /// <summary>Estado que el ASP pretendía devolver con credenciales incorrectas en cuatro operaciones (hoy, error 500).</summary>
    public const string SeleccionadoLaLiga = "Seleccionado la liga";

    private const string UrlDocumentos = "https://padelfederacion.es/Paginas/Torneos/";
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Resultado<T> NoNumero<T>(string campo) => Resultado<T>.Invalido(campo, campo + " debe ser un número.");

    // ── Ligas_Listado ─────────────────────────────────────────────────────────────────────────────────

    public static EquiposGrupoLegacy EquiposGrupoError(string estado) => new(estado, []);

    /// <summary>Equipos de un grupo (por defecto, el primero de la liga por género y nombre).</summary>
    public async Task<Resultado<EquiposGrupoLegacy>> EquiposGrupoAsync(string liga, string grupo, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(liga, out var idPrueba))
        {
            return NoNumero<EquiposGrupoLegacy>("Liga");
        }

        if (await GrupoAsync(idPrueba, grupo, ct).ConfigureAwait(false) is not { } idGrupo)
        {
            // Liga sin grupos y sin grupo pedido (hoy, 500): sin equipos. Grupo en texto (hoy, 500): 400.
            return grupo.Length == 0 ? Resultado<EquiposGrupoLegacy>.Ok(new(Correcto, [])) : NoNumero<EquiposGrupoLegacy>("grupo");
        }

        var filas = await repositorio.EquiposGrupoAsync(idPrueba, idGrupo, ct).ConfigureAwait(false);
        return Resultado<EquiposGrupoLegacy>.Ok(new(Correcto, [.. filas.Select(e => new EquipoGrupoLegacy(
            e.IdEquipo, LimpiarAsp.Rtrim(e.Equipo), LimpiarAsp.Rtrim(e.NombreEquipo), e.Aceptado == "S" ? "SI" : "NO"))]));
    }

    /// <summary>El grupo pedido o, si no se pide, el primero de la liga; <c>null</c> si no hay o no es un número.</summary>
    private async Task<int?> GrupoAsync(int idPrueba, string grupo, CancellationToken ct)
    {
        if (grupo.Length > 0)
        {
            return CompeticionLegacy.Numero(grupo, out var id) ? id : null;
        }

        var grupos = await repositorio.GruposAsync(idPrueba, ct).ConfigureAwait(false);
        return grupos.Count > 0 ? grupos[0].IdCat : null;
    }

    // ── Ligas_Info ────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Información de inscripción de la liga con <c>escape</c> y la <c>limpia2</c> de Ligas_Info (que borra todo «09» y
    /// deja las comillas como «22»). Liga inexistente o sin texto (hoy, 500): texto vacío.
    /// </summary>
    public async Task<Resultado<InfoLigaLegacy>> InfoAsync(string liga, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(liga, out var idPrueba))
        {
            return NoNumero<InfoLigaLegacy>("Liga");
        }

        var (_, _, _, info) = await repositorio.LigaAsync(idPrueba, ct).ConfigureAwait(false);
        return Resultado<InfoLigaLegacy>.Ok(new(Correcto, info is null ? string.Empty : Limpia2Info(DatosTorneoLegacy.Escape(info))));
    }

    /// <summary><c>limpia2()</c> de Ligas_Info: quita «0D0A09», «09» y «0D0A».</summary>
    public static string Limpia2Info(string valor) =>
        valor.Replace("0D0A09", "", StringComparison.Ordinal).Replace("09", "", StringComparison.Ordinal).Replace("0D0A", "", StringComparison.Ordinal);

    // ── Ligas_Categorias ──────────────────────────────────────────────────────────────────────────────

    public static GruposLigaErrorLegacy GruposError(string estado) => new(estado, []);

    /// <summary>
    /// Grupos visibles de la liga. <paramref name="conFase"/>: el integrador especial del ASP, que recibe también la
    /// fase y el tipo (solo los grupos con fase, por orden de fase). El género no se reinicia entre grupos: uno con un
    /// género desconocido repite el del anterior, como hoy.
    /// </summary>
    public async Task<Resultado<object>> GruposAsync(string liga, bool conFase, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(liga, out var idPrueba))
        {
            return NoNumero<object>("liga");
        }

        var grupos = conFase
            ? await repositorio.GruposConFaseAsync(idPrueba, ct).ConfigureAwait(false)
            : await repositorio.GruposAsync(idPrueba, ct).ConfigureAwait(false);
        var genero = string.Empty;
        var lista = new List<GrupoLigaLegacy>(grupos.Count);
        foreach (var g in grupos)
        {
            genero = g.Genero switch { "M" => "Masculino", "F" => "Femenino", "X" => "Mixto", _ => genero };
            lista.Add(new GrupoLigaLegacy(
                conFase ? g.Fase?.ToString(Inv) ?? string.Empty : null,
                conFase ? (LimpiarAsp.Rtrim(g.TipoCuadro) == "S" ? "Cuadro" : "Liga") : null,
                genero, g.IdCat, LimpiarAsp.Rtrim(g.Categoria)));
        }

        return Resultado<object>.Ok(new GruposLigaLegacy(Correcto, lista));
    }

    /// <summary>
    /// Si el <c>Org_id</c> (ya limpio) es el del integrador especial. El ASP lo comparaba con un número escrito en el
    /// código; aquí viene de la configuración (<c>Legacy:OrgIdGruposConFase</c>), que no está en el repositorio.
    /// </summary>
    public static bool EsIntegradorConFase(string orgId, string? configurado) =>
        !string.IsNullOrWhiteSpace(configurado)
        && (decimal.TryParse(orgId, NumberStyles.Float, Inv, out var a) && decimal.TryParse(configurado, NumberStyles.Float, Inv, out var b)
            ? a == b
            : string.Equals(orgId, configurado.Trim(), StringComparison.OrdinalIgnoreCase));

    // ── Ligas_Clasificacion ───────────────────────────────────────────────────────────────────────────

    public static ClasificacionLigaLegacy ClasificacionError(string estado) => new(estado, string.Empty, []);

    /// <summary>Clasificación de un grupo (por defecto, el primero). Liga inexistente o sin grupos (hoy, 500): vacía.</summary>
    public async Task<Resultado<ClasificacionLigaLegacy>> ClasificacionAsync(string liga, string grupo, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(liga, out var idPrueba))
        {
            return NoNumero<ClasificacionLigaLegacy>("Liga");
        }

        var (_, torneo, _, _) = await repositorio.LigaAsync(idPrueba, ct).ConfigureAwait(false);
        var nombre = LimpiarAsp.Rtrim(torneo);
        string? clave = grupo;   // el grupo va entre comillas en el SQL: un texto no falla, da la clasificación vacía
        if (grupo.Length == 0)
        {
            var grupos = await repositorio.GruposAsync(idPrueba, ct).ConfigureAwait(false);
            clave = grupos.Count > 0 ? grupos[0].IdCat.ToString(Inv) : null;
        }

        IReadOnlyList<ClasificacionLigaFila> filas = clave is null ? [] : await repositorio.ClasificacionAsync(idPrueba, clave, ct).ConfigureAwait(false);
        return Resultado<ClasificacionLigaLegacy>.Ok(new(Correcto, nombre, [.. filas.Select(f => new PuestoLigaLegacy(
            f.Posicion, f.NumPareja, LimpiarAsp.Rtrim(f.Pareja), FormatoVb.Json(f.EG + f.EP), FormatoVb.Json(f.Puntos),
            FormatoVb.Json(f.EG), FormatoVb.Json(f.EP), FormatoVb.Json(f.PG), FormatoVb.Json(f.PP), FormatoVb.Json(f.SetG),
            FormatoVb.Json(f.SetP), FormatoVb.Json(f.JG), FormatoVb.Json(f.JP)))]));
    }

    // ── Ligas_DetalleEquipo ───────────────────────────────────────────────────────────────────────────

    public static EquipoLigaErrorLegacy EquipoError(string estado) => new(estado, []);

    /// <summary>
    /// Ficha pública de un equipo (de cualquier liga, como hoy) y sus jugadores (también los borrados, como hoy). Equipo
    /// inexistente (hoy, 500): datos vacíos.
    /// </summary>
    public async Task<Resultado<object>> DetalleEquipoAsync(string liga, string idEquipo, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(liga, out _) || !CompeticionLegacy.Numero(idEquipo, out var equipo))
        {
            return Resultado<object>.Invalido("IdEquipo", "liga e IdEquipo deben ser números.");
        }

        var (datos, jugadores) = await repositorio.EquipoAsync(equipo, ct).ConfigureAwait(false);
        return Resultado<object>.Ok(new DetalleEquipoLegacy(
            Correcto,
            new DatosEquipoPublicoLegacy(LimpiarAsp.Rtrim(datos?.NombreEquipo), LimpiarAsp.Rtrim(datos?.Grupo), LimpiarAsp.Rtrim(datos?.Capitan)),
            [.. jugadores.Select((j, i) => new JugadorEquipoLegacy(
                i + 1, j.NumLicencia, LimpiarAsp.Rtrim(j.Nombre), LimpiarAsp.Rtrim(j.Apellido1), LimpiarAsp.Rtrim(j.Apellido2), FormatoVb.Numero(j.Puntos)))]));
    }

    // ── Ligas_DatosEquipo ─────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Ficha completa de un equipo (de cualquier liga, como hoy) CON el contacto del capitán y la CLAVE del equipo, como
    /// hoy (decisión del 30/11/2026). Los límites de jugadores salen de su grupo; los inscritos cuentan también los
    /// borrados. Equipo o grupo inexistente (hoy, 500): datos vacíos y límites <c>null</c>.
    /// </summary>
    public async Task<Resultado<object>> DatosEquipoAsync(string liga, string idEquipo, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(liga, out _) || !CompeticionLegacy.Numero(idEquipo, out var equipo))
        {
            return Resultado<object>.Invalido("IdEquipo", "liga e IdEquipo deben ser números.");
        }

        var (d, minimo, maximo, jugadores) = await repositorio.DatosEquipoAsync(equipo, ct).ConfigureAwait(false);
        return Resultado<object>.Ok(new DatosEquipoLegacy(
            Correcto,
            new DatosEquipoPrivadoLegacy(
                LimpiarAsp.Rtrim(d?.NombreEquipo), LimpiarAsp.Rtrim(d?.Grupo), LimpiarAsp.Rtrim(d?.Capitan), LimpiarAsp.Rtrim(d?.Telefono),
                LimpiarAsp.Rtrim(d?.Email), LimpiarAsp.Rtrim(d?.Clave), LimpiarAsp.Rtrim(d?.Observaciones), minimo, maximo, jugadores.Count),
            [.. jugadores.Select((j, i) => new JugadorEquipoCategoriaLegacy(
                i + 1, j.NumLicencia, LimpiarAsp.Rtrim(j.Nombre), LimpiarAsp.Rtrim(j.Apellido1), LimpiarAsp.Rtrim(j.Apellido2),
                LimpiarAsp.Rtrim(j.Categoria), FormatoVb.Numero(j.Puntos)))]));
    }

    // ── Ligas_Documentos ──────────────────────────────────────────────────────────────────────────────

    public static DocumentosLigaLegacy DocumentosError(string estado) => new(estado, []);

    /// <summary>Documentos de la liga con su enlace (sin codificar, como hoy). Liga inexistente con adjuntos (hoy, 500): año vacío.</summary>
    public async Task<Resultado<DocumentosLigaLegacy>> DocumentosAsync(string liga, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(liga, out var idPrueba))
        {
            return NoNumero<DocumentosLigaLegacy>("Liga");
        }

        var (_, _, anio, _) = await repositorio.LigaAsync(idPrueba, ct).ConfigureAwait(false);
        var documentos = await repositorio.DocumentosAsync(idPrueba, ct).ConfigureAwait(false);
        return Resultado<DocumentosLigaLegacy>.Ok(new(Correcto, [.. documentos.Select(d => new DocumentoLigaLegacy(
            d.Icono ?? string.Empty, UrlDocumentos + anio?.ToString(Inv) + "/" + d.Archivo, d.Link ?? string.Empty))]));
    }

    // ── Equipos_Listado ───────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Equipos de un torneo con el contacto del capitán y el DNI, teléfono y email de cada jugador, como hoy (decisión
    /// pendiente). <c>Fechainscripcion</c> reproduce el error del ASP: es el <c>IdEquipo</c> leído como fecha.
    /// </summary>
    public async Task<Resultado<object>> EquiposTorneoAsync(string idTorneo, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(idTorneo, out var idPrueba))
        {
            return NoNumero<object>("IdTorneo");
        }

        var (equipos, jugadores) = await repositorio.EquiposTorneoAsync(idPrueba, ct).ConfigureAwait(false);
        var porEquipo = jugadores.ToLookup(j => j.IdEquipo);
        return Resultado<object>.Ok(new EquiposTorneoLegacy(Correcto, [.. equipos.Select(e => new EquipoTorneoLegacy(
            e.Genero ?? string.Empty,
            FechaDeNumero(e.IdEquipo),
            e.IdEquipo,
            LimpiarAsp.Rtrim(e.NombreEquipo) is { Length: > 0 } nombre ? nombre : LimpiarAsp.Rtrim(e.Club),
            LimpiarAsp.Rtrim(e.Capitan), LimpiarAsp.Rtrim(e.Telefono), LimpiarAsp.Rtrim(e.Email), FormatoVb.Json(e.Puntos),
            [.. porEquipo[e.IdEquipo].Select((j, i) => new JugadorContactoLegacy(
                i + 1, j.NumLicencia, LimpiarAsp.Rtrim(j.Nombre), LimpiarAsp.Rtrim(j.Apellido1), LimpiarAsp.Rtrim(j.Apellido2),
                LimpiarAsp.Rtrim(j.Dni), LimpiarAsp.Rtrim(j.Telefono), LimpiarAsp.Rtrim(j.Email), FormatoVb.Json(j.Puntos)))]))]));
    }

    /// <summary>
    /// <c>FormatDateTime(n, 2) &amp; " " &amp; FormatDateTime(n, 4)</c> con un número: VBScript lo toma como días desde el
    /// 30/12/1899 (45000 → «15/03/2023 00:00»).
    /// </summary>
    public static string FechaDeNumero(int dias) => DateTime.FromOADate(dias).ToString("dd/MM/yyyy HH:mm", Es);
}
