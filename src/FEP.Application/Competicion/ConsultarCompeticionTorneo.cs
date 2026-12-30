using System.Globalization;
using System.Text.RegularExpressions;
using FEP.Application.Comun;
using FEP.Application.Integraciones;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>
/// Inscritos y cuadros de un torneo para la cara nueva (<c>/api/v1/competicion/torneos/{id}/inscritos</c> y
/// <c>…/cuadros</c>). Origen: Inscritos, Cuadro y Enfrentamientos de la API antigua y las páginas públicas Camp_Parejas,
/// Camp_Parejas_Inscritos y Cuadro* de la web, con sus mismas reglas de visibilidad; sin <c>limpiar</c>, sin arrastres
/// entre filas, números como números, horarios con el desfase de Madrid y NUNCA DNI, teléfono, email ni nacimiento.
/// </summary>
public sealed partial class ConsultarCompeticionTorneo(ITorneoCompeticionRepository repositorio, IReloj? reloj = null)
{
    private static readonly StringComparer Igual = StringComparer.OrdinalIgnoreCase;

    // ------------------------------------------------------------------------------------------------ Inscritos

    /// <summary>
    /// Parejas inscritas (no borradas) de un torneo visible, por categoría y género; <c>null</c> si el torneo no existe,
    /// está borrado o no es visible. Como Camp_Parejas: solo los géneros con alguna fila visible del desglose y, en cada
    /// uno, las categorías del desglose no borradas (en torneos de modalidad ABSOLUTO, todas las inscripciones del
    /// género, como hace la web). Las inscripciones de una categoría de liga salen con el nombre de esa categoría (y el género, si no lo dice).
    /// </summary>
    public async Task<InscritosTorneoDto?> InscritosAsync(int idTorneo, CancellationToken ct)
    {
        if (idTorneo < 1 || await repositorio.InscritosAsync(idTorneo, ct).ConfigureAwait(false) is not { } datos
            || Texto.Limpio(datos.Torneo.Visible) != "S")
        {
            return null;
        }

        var generosVisibles = datos.Desgloses.Where(d => d.Texto("Visible") == "S")
            .Select(d => d.Texto("Genero")).OfType<string>().ToHashSet(Igual);
        var categoriasDesglose = datos.Desgloses.Where(d => d.Texto("Borrado") != "S")
            .Select(d => (Genero: d.Texto("Genero") ?? string.Empty, Tipo: d.Texto("Tipo") ?? string.Empty)).ToHashSet();
        var absoluto = Igual.Equals(Texto.Limpio(datos.Torneo.ModalidadTorneo), "ABSOLUTO");

        var grupos = new List<(int Orden, string Categoria, string Genero, string Nombre, List<InscritoPublicoFila> Filas)>();
        foreach (var fila in datos.Inscritos)
        {
            var genero = Texto.Requerido(fila.Genero);
            string categoria, nombre;
            int orden;
            if (fila.CatLiga is { } catLiga && Texto.Limpio(fila.CategoriaLiga) is { } nombreLiga)
            {
                // Categoría de liga: su lista no depende del desglose (la web la muestra en su propia página).
                (categoria, nombre, orden) = (catLiga.ToString(CultureInfo.InvariantCulture), NombreCategoriaLiga(nombreLiga, genero), 2);
            }
            else
            {
                categoria = Texto.Requerido(fila.Categoria);
                var enDesglose = categoriasDesglose.Any(c => Igual.Equals(c.Genero, genero) && Igual.Equals(c.Tipo, categoria));
                if (!generosVisibles.Contains(genero) || (!enDesglose && !absoluto))
                {
                    continue;
                }

                (nombre, orden) = (NombreCategoria(categoria, genero), Igual.Equals(categoria, "ABSOLUTO") ? 0 : 1);
            }

            var grupo = grupos.FindIndex(g => Igual.Equals(g.Categoria, categoria) && Igual.Equals(g.Genero, genero));
            if (grupo < 0)
            {
                grupos.Add((orden, categoria, genero, nombre, [fila]));
            }
            else
            {
                grupos[grupo].Filas.Add(fila);
            }
        }

        return new InscritosTorneoDto(datos.Torneo.IdPrueba, [.. grupos
            .OrderBy(g => g.Orden).ThenBy(g => g.Categoria, Igual).ThenBy(g => OrdenGenero(g.Genero))
            .Select(g => new CategoriaInscritosDto(g.Categoria, g.Genero, g.Nombre, [.. g.Filas
                // Con los mismos puntos, antes la última que se inscribió, como Camp_Parejas_Inscritos.asp (decidido el 29/12/2026).
                .OrderByDescending(f => f.PtPareja ?? decimal.MinValue).ThenByDescending(f => f.FechaInscripcion ?? DateTime.MinValue).ThenByDescending(f => f.IdInsc)
                .Select(Pareja)]))],
            [.. (datos.Coaches ?? [])
                .Select(c => (Nombre: Texto.Limpio(c.Nombre), c.IdLicencia, c.AceptaClausulas, c.IdInsc, c.Puesto)).Where(c => c.Nombre is not null)
                .DistinctBy(c => c.IdLicencia)
                .OrderBy(c => c.Nombre, StringComparer.Create(CultureInfo.GetCultureInfo("es-ES"), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace))
                .Select(c => new CoachInscritoDto(c.Nombre!, c.AceptaClausulas, c.IdInsc, c.Puesto))]);
    }

    private static int OrdenGenero(string genero) => genero.ToUpperInvariant() switch { "M" => 0, "F" => 1, "X" => 2, _ => 3 };

    /// <summary>Nombre para mostrar de una categoría y un género («Absoluta masculina», «Categoría +40 años femenina»…).</summary>
    public static string NombreCategoria(string categoria, string genero)
    {
        var nombre = categoria.ToUpperInvariant() switch
        {
            "ABSOLUTO" or "ABSOLUTA" => "Absoluta",
            "CAT35" => "Categoría +35 años",
            "CAT40" => "Categoría +40 años",
            "CAT45" => "Categoría +45 años",
            "CAT50" => "Categoría +50 años",
            "CAT55" => "Categoría +55 años",
            "CAT60" => "Categoría +60 años",
            _ => categoria,
        };
        return ConGenero(nombre, genero);
    }

    /// <summary>
    /// Nombre de una categoría de liga: el suyo y, si no lo dice ya («CADETE FEMENINO»), el género. Sin él, las dos
    /// «Primera categoría» de una liga salían iguales y no se sabía cuál era la masculina.
    /// </summary>
    public static string NombreCategoriaLiga(string nombre, string genero) =>
        DiceElGenero().IsMatch(nombre) ? nombre : ConGenero(nombre, genero);

    [GeneratedRegex(@"\b(masc|fem|mixt|mujer|hombre)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DiceElGenero();

    private static string ConGenero(string nombre, string genero) => genero.ToUpperInvariant() switch
    {
        "M" => nombre + " masculina",
        "F" => nombre + " femenina",
        "X" => nombre + " mixta",
        _ => nombre,
    };

    private static string NombreCompleto(params string?[] partes) =>
        string.Join(' ', partes.Select(Texto.Limpio).OfType<string>());

    private static ParejaInscritaDto Pareja(InscritoPublicoFila f)
    {
        // Si ha firmado las cláusulas de la inscripción: para los enlaces de firmar y del certificado de participación.
        List<JugadorPublicoDto> jugadores = [new(NombreCompleto(f.Jug1Nombre, f.Jug1Apellido1, f.Jug1Apellido2), Fed(f.Jug1Fed), null, f.PtJug1,
            Firmado: f.Jug1Firmado)];
        if (f.Jug2Licencia is { } licencia && licencia != 0)   // licencia 0 o NULL: «Busca Pareja» (solo un jugador)
        {
            jugadores.Add(new(NombreCompleto(f.Jug2Nombre, f.Jug2Apellido1, f.Jug2Apellido2), Fed(f.Jug2Fed), null, f.PtJug2,
                Firmado: f.Jug2Firmado));
        }

        return new ParejaInscritaDto(f.IdInsc, jugadores, f.PtPareja, f.FechaInscripcion);
    }

    private static string? Fed(string? abreviatura) => Texto.Limpio(abreviatura) is { } a && a != "-" ? a : null;

    // ------------------------------------------------------------------------------------------------ Equipos

    private static readonly string[] OrdenGeneros = ["M", "F", "X"];

    // Comunidad que representa cada equipo en las copas por comunidades (Grupo2), con los nombres de
    // Camp_Equipos_ModificarCOPA.asp (allí era un Select Case fijo).
    private static readonly Dictionary<int, string> ComunidadesCopa = new()
    {
        [1] = "MADRID", [2] = "CATALUÑA", [3] = "PAIS VASCO", [6] = "ANDALUCIA", [7] = "ASTURIAS", [8] = "GALICIA",
        [9] = "MELILLA", [10] = "NAVARRA", [11] = "ARAGÓN", [12] = "EXTREMADURA", [13] = "CANTABRIA", [14] = "COM. VALENCIANA",
        [15] = "MURCIA", [16] = "CEUTA", [17] = "BALEARES", [18] = "CANARIAS", [19] = "LA RIOJA", [21] = "CYL", [22] = "CLM",
    };

    private static readonly string[] CategoriasCopa =
        ["Primera categoría", "Segunda categoría", "Tercera categoría", "Cuarta categoría", "Quinta categoría", "Sexta categoría"];

    /// <summary>
    /// Equipos inscritos (no borrados) de un torneo visible, por género (masculino, femenino, mixto y, si hubiera, otros) y
    /// categoría; <c>null</c> si el torneo no existe, está borrado o no es visible. Un torneo sin equipos (por ejemplo, de
    /// parejas) da la lista vacía. Origen: Equipos_Listado de la API antigua y Camp_Equipos_Modificar(COPA).asp de la web,
    /// con el nombre del capitán/a pero sin ningún dato de contacto: nombre, club, comunidad, puntos y, de cada jugador, nombre, licencia, categoría, federación
    /// y puntos. Reglas de la web, sin sus listas fijas de torneos: si los equipos representan a comunidades (copas,
    /// <c>Grupo2</c>), van por categoría (<c>PuntosInicio</c> 1–6) y solo los aceptados (si ya hay alguno); los de menores, por
    /// grupo (infantil, cadete, junior); en ligas autonómicas o provinciales el equipo es su federación.
    /// Hasta que cierra la inscripción de equipos o empieza el torneo (<see cref="PublicacionInscritos"/>), solo qué equipos hay,
    /// sin sus jugadores ni sus puntos y con <c>Publicado = false</c>.
    /// </summary>
    public async Task<EquiposInscritosDto?> EquiposAsync(int idTorneo, CancellationToken ct)
    {
        if (idTorneo < 1 || await repositorio.EquiposAsync(idTorneo, ct).ConfigureAwait(false) is not { } datos
            || Texto.Limpio(datos.Torneo.Visible) != "S")
        {
            return null;
        }

        // Mientras la inscripción de equipos está abierta, de cada equipo solo se dice cuál es: ni jugadores ni puntos.
        var publicado = reloj is null || PublicacionInscritos.Publicados(
            datos.Torneo.FinInscripcion, datos.Torneo.FechaInicio is { } inicio ? DateOnly.FromDateTime(inicio) : null, reloj.AhoraMadrid.DateTime);
        if (!publicado)
        {
            datos = datos with { Equipos = [.. datos.Equipos.Select(e => e with { Puntos = null, Capitan = null })], Jugadores = [], Coaches = [] };
        }

        var copa = datos.Equipos.Any(e => e.Grupo2 is not null);
        var equipos = copa && datos.Equipos.Any(Aceptado) ? datos.Equipos.Where(Aceptado).ToList() : datos.Equipos;
        var porFederacion = Texto.Limpio(datos.ClaseEquipos)?.ToUpperInvariant() is "AUTONOMICA" or "PROVINCIAL" && !copa;
        var porEquipo = datos.Jugadores.ToLookup(j => j.IdEquipo);
        var coachesDe = (datos.Coaches ?? []).Where(c => Texto.Limpio(c.Nombre) is not null).ToLookup(c => c.IdEquipo);
        var grupos = equipos
            .Select(e => (Fila: e, Genero: Texto.Requerido(e.Genero).ToUpperInvariant(), Categoria: CategoriaEquipo(e, copa)))
            .GroupBy(x => (x.Genero, x.Categoria.Orden, x.Categoria.Nombre))
            .OrderBy(g => Array.IndexOf(OrdenGeneros, g.Key.Genero) is var i && i >= 0 ? i : OrdenGeneros.Length)
            .ThenBy(g => g.Key.Genero, StringComparer.Ordinal).ThenBy(g => g.Key.Orden)
            .Select(g => new GrupoEquiposDto(
                g.Key.Genero, g.Key.Nombre,
                g.Key.Nombre is { } cat ? $"{NombreGenero(g.Key.Genero)} · {cat}" : NombreGenero(g.Key.Genero),
                [.. g.Select(x => x.Fila)
                    .OrderBy(e => Texto.Limpio(porFederacion ? e.Federacion ?? e.Club : e.Club ?? e.Federacion) ?? Texto.Limpio(e.NombreEquipo), StringComparer.CurrentCulture)
                    .ThenBy(e => e.NumEquipo ?? 0).ThenBy(e => e.IdEquipo)
                    .Select(e => new EquipoInscritoDto(
                        e.IdEquipo,
                        NombreEquipo(e, porFederacion),
                        Texto.Limpio(e.Club),
                        (e.Grupo2 is { } g2 ? ComunidadesCopa.GetValueOrDefault(g2) : null) ?? Texto.Limpio(e.Comunidad),
                        e.Puntos,
                        [.. porEquipo[e.IdEquipo]
                            .Select(j => new JugadorPublicoDto(
                                NombreCompleto(j.Nombre, j.Apellido1, j.Apellido2), Fed(j.Federacion), null, j.Puntos, j.Licencia is > 0 ? j.Licencia : null,
                                Texto.Limpio(j.Categoria), j.IdTJ is > 0 ? j.IdTJ : null, j.IdTJ is > 0 ? j.Firmado : null))
                            .OrderByDescending(j => j.Puntos ?? decimal.MinValue).ThenBy(j => j.Nombre, StringComparer.CurrentCulture)],
                        Texto.Limpio(e.Capitan),
                        [.. coachesDe[e.IdEquipo].OrderBy(c => c.Orden)
                            .Select(c => new CoachEquipoDto(Texto.Requerido(c.Nombre), c.LicenciaAlDia, c.RegistroTecnicos, c.Firmado, c.Orden))],
                        e.FechaInsc, e.CapitanFirmado))],
                datos.MaxJugadores?.GetValueOrDefault(g.Key.Genero) is > 0 and var max ? max : null))
            .ToList();
        return new EquiposInscritosDto(idTorneo, grupos, publicado);

        static bool Aceptado(EquipoInscritoFila e) => Texto.Limpio(e.Aceptado)?.ToUpperInvariant() == "S";
    }

    /// <summary>Categoría de un equipo y su orden: la de la copa (1–6), la de menores (grupo) o ninguna.</summary>
    private static (int Orden, string? Nombre) CategoriaEquipo(EquipoInscritoFila e, bool copa) =>
        copa && e.PuntosInicio is >= 1 and <= 6 ? (e.PuntosInicio.Value, CategoriasCopa[e.PuntosInicio.Value - 1])
        : e.Grupo switch
        {
            1 or 10 => (11, "Infantil"),
            2 or 20 => (12, "Cadete"),
            3 or 30 => (13, "Junior"),
            _ => (0, null),
        };

    /// <summary>
    /// Nombre del equipo como Camp_Equipos_Modificar: el suyo; si no tiene, el de su club (o su federación, en ligas
    /// autonómicas o provinciales) con « - Equipo N» si el club lleva más de uno.
    /// </summary>
    private static string NombreEquipo(EquipoInscritoFila e, bool porFederacion)
    {
        if (Texto.Limpio(e.NombreEquipo) is { } nombre)
        {
            return nombre;
        }

        var baseNombre = Texto.Limpio(porFederacion ? e.Federacion ?? e.Club : e.Club ?? e.Federacion);
        if (baseNombre is null)
        {
            return string.Create(CultureInfo.InvariantCulture, $"Equipo {e.IdEquipo}");
        }

        return e.NumEquipo is > 0 ? string.Create(CultureInfo.InvariantCulture, $"{baseNombre} - Equipo {e.NumEquipo}") : baseNombre;
    }

    private static string NombreGenero(string genero) => genero switch
    {
        "M" => "Masculino",
        "F" => "Femenino",
        "X" => "Mixto",
        "" => "Sin género",
        _ => genero,
    };

    // ------------------------------------------------------------------------------------------------ Cuadros

    /// <summary>
    /// Todos los cuadros visibles de un torneo visible (todas las categorías, géneros, niveles y fases), en el orden de
    /// presentación; lista vacía si aún no tiene ninguno visible y <c>null</c> si el torneo no existe, está borrado o no es
    /// visible. Se ocultan (como Cuadro.asp y Cat_Visibles): todos si el torneo tiene <c>VerCuadros = 'N'</c>; los de una
    /// categoría si su desglose tiene <c>VerCuadros = 'N'</c>; un cuadro si su columna <c>Ver…</c> de nivel (o
    /// <c>Ver&lt;Grupo&gt;</c>) vale «N»; y las consolaciones «espejo» (<c>Consola…</c> = 1). Sin fila de desglose, se
    /// muestra. Los horarios no visibles no salen.
    /// </summary>
    public async Task<IReadOnlyList<CuadroDto>?> CuadrosAsync(int idTorneo, CancellationToken ct)
    {
        if (idTorneo < 1 || await repositorio.CuadrosAsync(idTorneo, ct).ConfigureAwait(false) is not { } datos
            || Texto.Limpio(datos.Torneo.Visible) != "S")
        {
            return null;
        }

        var minutosAlineacion = ReglasAlineacion.Minutos(datos.Torneo.MinutosTopeAlineaciones);
        var ahora = HoraMadrid.AhoraEn(datos.Torneo.Provincia, reloj?.AhoraMadrid ?? DateTimeOffset.Now);
        if (Texto.Limpio(datos.Torneo.VerCuadros) == "N")
        {
            return [];
        }

        var equipos = !Igual.Equals(Texto.Limpio(datos.Torneo.TipoTorneo), "PAREJAS");
        var lineas = datos.Lineas.ToLookup(l => Clave(l.Genero, l.Categoria, l.Cuadro, l.Nivel));
        var horarios = datos.Horarios.GroupBy(h => (Clave(h.Genero, h.Categoria, h.Cuadro, h.Nivel), h.Avance, h.Posicion))
            .ToDictionary(g => g.Key, g => g.First());
        var resultados = datos.Resultados.GroupBy(r => (Clave(r.Genero, r.Categoria, r.Cuadro, r.Nivel), r.Avance, r.Posicion))
            .ToDictionary(g => g.Key, g => g.First());
        var jugadores = datos.Jugadores.ToLookup(j => (Clave(j.Genero, j.Categoria, null, null), j.NumPareja));
        var partidosEquipos = equipos
            ? (datos.PartidosEquipos ?? []).Where(p => p.Partido is > 0)
                .ToLookup(p => (Clave(p.Genero, p.Categoria, p.Cuadro, p.Nivel), p.Avance, p.Posicion))
            : null;

        var cuadros = new List<CuadroDto>();
        foreach (var c in datos.Cuadros)
        {
            var genero = Texto.Requerido(c.Genero);
            var categoria = Texto.Requerido(c.Categoria);
            var fase = Texto.Requerido(c.Cuadro);
            var nivel = c.Nivel ?? 0;
            var desglose = datos.Desgloses.FirstOrDefault(d => Igual.Equals(d.Texto("Genero"), genero) && Igual.Equals(d.Texto("Tipo"), categoria));
            if (!Visible(desglose, fase, nivel, equipos))
            {
                continue;
            }

            var clave = Clave(genero, categoria, fase, nivel);
            if (ConsolacionPartidaVacia(fase, datos.Cuadros.Where(o => Clave(o.Genero, o.Categoria, fase, o.Nivel) == clave).Select(o => o.Cuadro),
                lineas[clave].Any(l => l.Pareja is > 0)))
            {
                continue;
            }

            var deCategoria = Clave(genero, categoria, null, null);
            ParejaCuadroDto? ParejaDe(LineaTorneoFila? l) => l is null ? null : ParejaLinea(l, equipos, datos.Equipos, jugadores[(deCategoria, l.Pareja ?? 0)]);

            var delCuadro = lineas[clave].Where(l => l.Avance is not null && l.Posicion is not null).ToList();
            var grupo = EsGrupo(fase);
            var parejasDistintas = delCuadro.Select(l => l.Pareja ?? 0).Distinct().Count();
            var triangulo = EsTriangulo(fase, delCuadro.Select(l => (l.Avance, l.Posicion, l.Pareja)));
            var rondas = new List<RondaDto>();
            foreach (var avance in (grupo ? delCuadro.Select(l => l.Avance!.Value).Where(a => a >= 1).Distinct().Order()
                                          : delCuadro.Select(l => l.Avance!.Value).Where(a => a >= 1).Distinct().OrderDescending()))
            {
                var enRonda = delCuadro.Where(l => l.Avance == avance).GroupBy(l => l.Posicion!.Value).ToDictionary(g => g.Key, g => g.First());
                var partidos = new List<PartidoDto>();
                for (var posicion = 1; posicion <= (enRonda.Keys.Max() + 1) / 2; posicion++)
                {
                    // El partido «posición p» de la ronda enfrenta las líneas 2p-1 y 2p (así los pinta Cuadro*.asp).
                    horarios.TryGetValue((clave, avance, posicion), out var h);
                    resultados.TryGetValue((clave, avance, posicion), out var r);
                    var idPartido = h?.IdPartido is > 0 ? h.IdPartido : r?.IdPartido is > 0 ? r.IdPartido : null;
                    var arriba = ParejaDe(enRonda.GetValueOrDefault(2 * posicion - 1));
                    var abajo = ParejaDe(enRonda.GetValueOrDefault(2 * posicion));
                    partidos.Add(new PartidoDto(
                        idPartido, posicion, arriba, abajo,
                        Ganador(r), Texto.Limpio(r?.Resultado), h?.Dia is { } dia ? HoraMadrid.ConDesfase(dia) : null,
                        Texto.Limpio(h?.Lugar), Texto.Limpio(h?.Pista), null, Texto.Limpio(h?.Vs) == "S", Incidencia(r),
                        partidosEquipos is null || !AlineacionesPublicas(r, partidosEquipos[(clave, avance, posicion)], h?.Dia, ahora, minutosAlineacion)
                            ? null : Enfrentamiento(partidosEquipos[(clave, avance, posicion)], abajo?.IdPareja)));
                }

                rondas.Add(new RondaDto(avance, grupo ? NombreJornada(avance, parejasDistintas)
                    : triangulo ? NombreTriangulo(avance, delCuadro.Max(l => l.Avance!.Value)) : NombreRonda(avance), partidos));
            }

            ParejaCuadroDto? campeon = null, finalista = null;
            if (!grupo && !triangulo && delCuadro.FirstOrDefault(l => l.Avance == 0 && l.Pareja is > 0) is { } ganadora)
            {
                campeon = ParejaDe(ganadora);
                finalista = ParejaDe(delCuadro.FirstOrDefault(l => l.Avance == 1 && l.Pareja is > 0 && l.Pareja != ganadora.Pareja));
            }

            cuadros.Add(new CuadroDto(
                categoria, genero, nivel, fase, Titulo(datos, desglose, c, categoria, genero, fase, nivel),
                desglose?.Texto("TextoCuadros"), rondas, campeon, finalista));
        }

        return cuadros;
    }

    internal static string Clave(string? genero, string? categoria, string? cuadro, int? nivel) =>
        string.Join('|', Texto.Requerido(genero).ToUpperInvariant(), Texto.Requerido(categoria).ToUpperInvariant(),
            Texto.Requerido(cuadro).ToUpperInvariant(), nivel?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);

    /// <summary>Liguilla o grupo: el nombre del cuadro empieza por «LIG» o «GRU» (sin distinguir mayúsculas).</summary>
    public static bool EsGrupo(string fase) =>
        fase.StartsWith("LIG", StringComparison.OrdinalIgnoreCase) || fase.StartsWith("GRU", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Descenso a tres equipos: todos contra todos, apuntado en las casillas de un cuadro (un solo partido en cuartos, otro en
    /// semifinales y otro en la final). No son rondas: se juegan en cualquier orden y alguno puede no jugarse.
    /// </summary>
    internal static bool EsTriangulo(string fase, IEnumerable<(int? Avance, int? Posicion, int? Pareja)> lineas)
    {
        if (!fase.StartsWith("DESC", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var lista = lineas.Where(l => l.Avance is >= 1).ToList();
        return lista.Any(l => l.Avance >= 3) && lista.Where(l => l.Pareja is > 0).All(l => l.Posicion <= 2);
    }

    /// <summary>«Partido 1», «Partido 2»… de un descenso a tres: el nombre de la ronda engañaría.</summary>
    internal static string NombreTriangulo(int avance, int primero) =>
        "Partido " + (primero - avance + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// La gestión deja un cuadro «Consola» sin parejas cuando la consolación va partida en «ConsolaA» y «ConsolaB» (menores,
    /// 28612). No se enseña, como en el circuito de menores, que solo enlaza las dos partes.
    /// </summary>
    internal static bool ConsolacionPartidaVacia(string fase, IEnumerable<string?> fasesDelNivel, bool conParejas) =>
        !conParejas && Igual.Equals(fase.Trim(), "Consola")
        && fasesDelNivel.Any(f => Texto.Requerido(f) is { Length: 8 } parte && parte.StartsWith("Consola", StringComparison.OrdinalIgnoreCase));

    /// <summary>Plaza libre apuntada como si fuera un equipo, con el nombre «EXENTO» o «BYE».</summary>
    internal static bool EsExento(string? equipo) => Texto.Limpio(equipo) is { } n && (Igual.Equals(n, "EXENTO") || Igual.Equals(n, "BYE"));

    /// <summary>
    /// Si un cuadro se publica según la fila del desglose de su categoría y género (sin fila, sí). En los torneos por
    /// equipos (<paramref name="equipos"/>) las consolaciones se publican con <c>Ver{Primera…Quinta}C</c>, como los
    /// enlaces de Camp_Equipos.asp. En los de parejas también (y con las de previa y pre-previa), pero solo si vale «S»,
    /// como en Camp_Parejas*.asp y Camp_Silla.asp: sin marcar, la gestión aún no la ha publicado.
    /// </summary>
    public static bool Visible(DesgloseFila? desglose, string fase, int nivel, bool equipos = false)
    {
        if (desglose is null)
        {
            return true;
        }

        if (desglose.Texto("VerCuadros") == "N")
        {
            return false;
        }

        // Por equipos, la consolación de cada nivel solo depende de su Ver…C (aunque el cuadro final esté oculto).
        var consolacion = fase.StartsWith('C') || fase.StartsWith('c');
        if (equipos && consolacion)
        {
            return nivel > 5 || ColumnaConsolacion(nivel) is not { } ver || desglose.Texto(ver) != "N";
        }

        // Por parejas, igual, pero hace falta la «S»; «Consola…» = 1 no la esconde (28412, 28518: publicada y con resultados).
        if (consolacion && ColumnaConsolacion(nivel) is { } verC)
        {
            return desglose.Texto(verC) == "S";
        }

        // Por equipos, un grupo solo depende de su VerGrupo… (aunque el cuadro final esté oculto o no exista).
        var liguilla = Igual.Equals(fase.Trim(), "LIGUILLA");
        var soloDelGrupo = equipos && EsGrupo(fase) && !liguilla;

        // Por parejas, un grupo del primer nivel (GrupoA, GrupoB…) también: sale con su VerGrupo… = «S», como en
        // Camp_Parejas*.asp y Camp_Silla.asp, aunque VerPrimera sea «N» (torneos que solo tienen grupos: 18500, 31270).
        if (!equipos && nivel == 1 && GrupoConLetra(fase))
        {
            return Igual.Equals(desglose.Texto("Ver" + fase.Trim()), "S");
        }

        // Columna Ver… de su nivel (Cuadro.asp: solo «LIGUILLA» usa las de liguilla) y la Ver<Grupo> de Datos_Torneo.
        if (!soloDelGrupo && CuadroLegacy.ColumnaVisible(nivel, fase.ToUpperInvariant()) is { } columna && desglose.Texto(columna) == "N")
        {
            return false;
        }

        // Ver<Grupo> (VerGrupoA…). «LIGUILLA» exacto ya va por nivel arriba (VerLiguilla, VerLiguilla2…): si no, la
        // VerLiguilla del nivel 1 escondía las liguillas de los demás niveles (Copa de Ligas de Veteranos, 28854).
        if (EsGrupo(fase) && !liguilla && desglose.Texto("Ver" + fase.Trim()) == "N")
        {
            return false;
        }

        // Consolación «espejo» (Cat_Visibles) de los niveles sin Ver…C: no se muestra.
        return !consolacion || desglose.Entero(ColumnaConsola(nivel) ?? string.Empty) != 1;
    }

    /// <summary>«GrupoA» a «GrupoZ»: los que tienen su columna VerGrupo… en el desglose.</summary>
    private static bool GrupoConLetra(string fase) =>
        fase.Trim() is { Length: 6 } f && f.StartsWith("Grupo", StringComparison.OrdinalIgnoreCase) && char.IsAsciiLetter(f[5]);

    /// <summary>Columna que publica la consolación de un nivel en Camp_*.asp (VerPrimeraC…VerQuintaC, previa y pre-previa).</summary>
    private static string? ColumnaConsolacion(int nivel) => nivel switch
    {
        1 => "VerPrimeraC",
        2 => "VerSegundaC",
        3 => "VerTerceraC",
        4 => "VerCuartaC",
        5 => "VerQuintaC",
        21 => "VerPreviaC",
        31 => "VerPrePreviaC",
        _ => null,
    };

    private static string? ColumnaConsola(int nivel) => nivel switch
    {
        >= 1 and <= 10 => "Consola" + nivel.ToString(CultureInfo.InvariantCulture),
        21 => "ConsolaPrevia",
        31 => "ConsolaPrePrevia",
        201 => "ConsolaPrevia2",
        301 => "ConsolaPrevia3",
        401 => "ConsolaPrevia4",
        501 => "ConsolaPrevia5",
        _ => null,
    };

    internal static string Titulo(CuadrosTorneoDatos datos, DesgloseFila? desglose, CuadroTorneoClaveFila c, string categoria, string genero, string fase, int nivel)
    {
        // Categoría de liga (por su id) si la categoría es un número que existe; si no, la categoría tal cual.
        var nombreCategoria = int.TryParse(categoria, NumberStyles.Integer, CultureInfo.InvariantCulture, out var idCat)
            && datos.CategoriasLiga.TryGetValue(idCat, out var liga) && Texto.Limpio(liga) is { } l ? l : categoria;
        var titulo = nombreCategoria + genero.ToUpperInvariant() switch { "M" => " - MASCULINO", "F" => " - FEMENINO", "X" => " - MIXTO", _ => string.Empty };

        var personalizado = datos.Nombres.FirstOrDefault(n =>
            Clave(n.Genero, n.Categoria, n.Cuadro, n.Nivel) == Clave(c.Genero, c.Categoria, c.Cuadro, c.Nivel));
        var descripcion = Texto.Limpio(personalizado?.Nombre)
            ?? ReglasCuadros.Descripcion(fase, nivel, desglose?.Entero("Cat2"), null).Texto
            ?? fase;
        return titulo + " - " + descripcion;
    }

    private static ParejaCuadroDto? ParejaLinea(LineaTorneoFila l, bool equipos, IReadOnlyList<EquipoFila> listaEquipos, IEnumerable<JugadorCuadroFila> jugadores)
    {
        var cabeza = int.TryParse(Texto.Limpio(l.Cds), NumberStyles.Integer, CultureInfo.InvariantCulture, out var cs) ? cs : (int?)null;
        if (l.Pareja is not > 0)
        {
            // Plaza libre: la letra de la previa gana al bye (como Cuadro.asp); vacía si no es ninguna de las dos.
            return Texto.Limpio(l.Letra) is { } letra ? new ParejaCuadroDto(null, ["PREVIA " + letra], cabeza)
                : Texto.Limpio(l.Exento) == "E" ? new ParejaCuadroDto(null, ["BYE"], cabeza)
                : null;
        }

        var nombres = equipos
            ? listaEquipos.Where(e => e.NumEquipo == l.Pareja).Select(e => Texto.Limpio(e.Equipo)).OfType<string>().Take(1).ToList()
            : jugadores.OrderBy(j => j.OrdenPareja == 1 ? 0 : 1).ThenBy(j => j.OrdenPareja).Select(j => Texto.Limpio(j.Jugador)).OfType<string>().ToList();
        if (equipos && EsExento(nombres.FirstOrDefault()))
        {
            return new ParejaCuadroDto(null, ["BYE"], cabeza);
        }

        return new ParejaCuadroDto(l.Pareja, nombres, cabeza);
    }

    /// <summary>
    /// Partidos de una eliminatoria por equipos, por número (si un número está repetido, el último). Si la columna Equipo1
    /// es el equipo de abajo del cuadro, se dan la vuelta para que la pareja 1 sea siempre la del equipo de arriba.
    /// </summary>
    internal static IReadOnlyList<PartidoEliminatoriaDto>? Enfrentamiento(IEnumerable<PartidoEquiposFila> filas, int? equipoDeAbajo)
    {
        var lista = new List<PartidoEliminatoriaDto>();
        foreach (var p in filas.GroupBy(f => f.Partido!.Value).OrderBy(g => g.Key).Select(g => g.Last()))
        {
            var alReves = equipoDeAbajo is > 0 && p.Equipo1 == equipoDeAbajo && p.Equipo2 != equipoDeAbajo;
            IReadOnlyList<string> Nombres(string? a, string? b) => [.. new[] { a, b }.Select(Texto.Limpio).OfType<string>()];
            var j1 = Nombres(p.Jugador1Equipo1, p.Jugador2Equipo1);
            var j2 = Nombres(p.Jugador1Equipo2, p.Jugador2Equipo2);
            var sets = new[] { (p.Set1Equipo1, p.Set1Equipo2), (p.Set2Equipo1, p.Set2Equipo2), (p.Set3Equipo1, p.Set3Equipo2) }
                .Where(s => s.Item1 is not null && s.Item2 is not null && (s.Item1 > 0 || s.Item2 > 0))
                .Select(s => alReves ? (s.Item2!.Value, s.Item1!.Value) : (s.Item1!.Value, s.Item2!.Value)).ToList();
            int? ganador = SiONo(p.GanaPareja1) ? 1 : SiONo(p.GanaPareja2) ? 2 : null;
            if (alReves && ganador is { } g)
            {
                ganador = 3 - g;
            }
            static string? Obs(string? valor) => Texto.Limpio(valor?.Replace("--", string.Empty, StringComparison.Ordinal));
            var (obs1, obs2) = (Obs(p.ObsEquipo1), Obs(p.ObsEquipo2));
            var obs = obs1 ?? obs2;
            if (j1.Count == 0 && j2.Count == 0 && sets.Count == 0 && obs is null)
            {
                continue;   // partido aún sin alinear ni jugar
            }
            lista.Add(new PartidoEliminatoriaDto(
                p.Partido!.Value, alReves ? j2 : j1, alReves ? j1 : j2, ganador,
                sets.Count == 0 ? null : string.Join('-', sets.Select(s => string.Create(CultureInfo.InvariantCulture, $"{s.Item1}/{s.Item2}"))),
                obs, alReves ? obs2 : obs1, alReves ? obs1 : obs2));
        }
        return lista.Count == 0 ? null : lista;
    }

    /// <summary>
    /// Si ya se pueden enseñar las parejas de una eliminatoria: cuando ningún capitán/a puede cambiar la suya (los minutos del torneo antes
    /// del partido) o ya se ha jugado. Antes no: el rival vería la alineación a tiempo de preparar la suya.
    /// </summary>
    private static bool AlineacionesPublicas(ResultadoTorneoFila? resultado, IEnumerable<PartidoEquiposFila> partidos, DateTime? horario, DateTime ahora, int minutos) =>
        Jugada(resultado, partidos)
        || (ReglasAlineacion.ConHora(horario) is { } dia && ReglasAlineacion.Cerrada(dia, ahora, minutos));

    /// <summary>Si una eliminatoria por equipos ya tiene algún resultado (global o de alguno de sus partidos).</summary>
    internal static bool Jugada(ResultadoTorneoFila? resultado, IEnumerable<PartidoEquiposFila> partidos) =>
        Ganador(resultado) is not null || Texto.Limpio(resultado?.Resultado) is not null || Incidencia(resultado) is not null
        || partidos.Any(p => SiONo(p.GanaPareja1) || SiONo(p.GanaPareja2)
            || new[] { p.Set1Equipo1, p.Set1Equipo2, p.Set2Equipo1, p.Set2Equipo2, p.Set3Equipo1, p.Set3Equipo2 }.Any(s => s is > 0));

    /// <summary>GanaPareja1/2 de ResultadosEquipos: 1 (la gestión) o «S».</summary>
    private static bool SiONo(string? valor) => Texto.Limpio(valor) is "1" or "S" or "s";

    private static int? Ganador(ResultadoTorneoFila? r) =>
        r is null ? null : Texto.Limpio(r.GanaPareja2) == "S" ? 2 : Texto.Limpio(r.GanaPareja1) == "S" ? 1 : null;

    private static string? Incidencia(ResultadoTorneoFila? r)
    {
        static string? Obs(string? valor) => Texto.Limpio(valor?.Replace("--", string.Empty, StringComparison.Ordinal));
        return r is null ? null : Obs(r.ObsEquipo2) ?? Obs(r.ObsEquipo1);
    }

    /// <summary>Nombre de una ronda de eliminatoria por su avance (1 final, 2 semifinales…).</summary>
    public static string NombreRonda(int avance) => avance switch
    {
        1 => "Final",
        2 => "Semifinales",
        3 => "Cuartos",
        4 => "Octavos",
        5 => "Dieciseisavos",
        6 => "Treintaidosavos",
        7 => "Sesentaicuatroavos",
        8 => "Ciento veintiochoavos",
        _ => "Ronda " + avance.ToString(CultureInfo.InvariantCulture),
    };

    /// <summary>
    /// Nombre de un partido de liguilla o grupo (regla de Cuadro.asp según las parejas distintas del grupo, contando la
    /// plaza vacía): 3 parejas, «Jornada n» = partido; 4 y 5, dos partidos por jornada; 6, tres; si no, «Partido n».
    /// </summary>
    public static string NombreJornada(int avance, int parejasDistintas)
    {
        int? jornada = parejasDistintas switch
        {
            3 => avance,
            4 when avance <= 12 => (avance + 1) / 2,
            5 when avance <= 20 => (avance + 1) / 2,
            6 when avance <= 15 => (avance + 2) / 3,
            _ => null,
        };
        return jornada is { } j ? "Jornada " + j.ToString(CultureInfo.InvariantCulture) : "Partido " + avance.ToString(CultureInfo.InvariantCulture);
    }
}
