using System.Globalization;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Opción y categoría de juego de un jugador/a de una selección, para guardarlas (<c>ObsSelecciones</c> y <c>Categoria</c>).</summary>
public sealed record JugadorSeleccionFila(int Licencia, string Opcion, string? CategoriaJuego);

/// <summary>
/// Selecciones autonómicas (Camp_Equipos_Selecciones.asp, Camp_Equipos_Selecciones_Modificar.asp y datoobsSel.asp): cada
/// jugador/a va con su opción y, en menores, con la categoría en la que juega. Con «Licencia» tiene que haber tenido licencia de
/// jugador tramitada por la federación de la selección este año y los dos anteriores; con «Nacido» o «Residente» no se mira, pero
/// hay que mandar a la FEP una copia del DNI o el certificado de empadronamiento. El resto de reglas son las de cualquier equipo.
/// </summary>
public static class SeleccionEquipo
{
    /// <summary>Valores de <c>ObsSelecciones</c>, como los del ASP.</summary>
    public const string Licencia = "Licencia_36_meses", Nacido = "Nacido_Comunidad", Residente = "Residente";

    /// <summary>Correo al que se mandan los documentos.</summary>
    public const string CorreoDocumentos = "competicion@padelfederacion.es";

    private static readonly string[] Opciones = [Licencia, Nacido, Residente];

    /// <summary>Categorías de juego de las selecciones de menores (<c>catN</c> del ASP).</summary>
    public static IReadOnlyList<string> CategoriasJuego { get; } = ["JUN", "CAD", "INF", "ALE"];

    /// <summary>Es una selección si la modalidad es SEL_ABS, SEL_MEN o SEL_VET; <c>null</c> en el resto.</summary>
    public static SeleccionEquipoDto? De(string? modalidad, int anio)
    {
        var m = Texto.Limpio(modalidad)?.ToUpperInvariant();
        return m is "SEL_ABS" or "SEL_MEN" or "SEL_VET" ? new(Anios(anio), m == "SEL_MEN") : null;
    }

    /// <summary>Los tres años que se miran, como los escribe el ASP: «26-25-24».</summary>
    public static string Anios(int anio) => string.Join('-', AniosLicencia(anio).Select(a => (a % 100).ToString("00", CultureInfo.InvariantCulture)));

    /// <summary>Este año y los dos anteriores.</summary>
    public static IReadOnlyList<int> AniosLicencia(int anio) => [anio, anio - 1, anio - 2];

    /// <summary>La opción escrita, si es una de las tres.</summary>
    public static string? Opcion(string? valor) =>
        Opciones.FirstOrDefault(o => string.Equals(o, Texto.Limpio(valor), StringComparison.OrdinalIgnoreCase));

    /// <summary>La categoría de juego escrita, si es una de las de menores.</summary>
    public static string? CategoriaJuego(string? valor) =>
        CategoriasJuego.FirstOrDefault(c => string.Equals(c, Texto.Limpio(valor), StringComparison.OrdinalIgnoreCase));

    /// <summary>La opción y la categoría que se han mandado para cada licencia (la primera vez que sale).</summary>
    public static Dictionary<int, (string? Opcion, string? Categoria)> Elegidas(ModificarEquipoDto p)
    {
        var jugadores = p.Jugadores ?? [];
        Dictionary<int, (string?, string?)> elegidas = [];
        for (var i = 0; i < jugadores.Count; i++)
        {
            if (jugadores[i] > 0)
            {
                elegidas.TryAdd(jugadores[i], (Valor(p.Opciones, i), Valor(p.CategoriasJuego, i)));
            }
        }
        return elegidas;
    }

    /// <summary>El aviso del documento que hay que mandar con «Nacido» o «Residente»; <c>null</c> con «Licencia».</summary>
    public static string? Documento(string opcion, string? nombre) => opcion switch
    {
        Nacido => $"{nombre ?? "Jugador/a"} (nacido/a en la comunidad): manda a {CorreoDocumentos} una copia de su DNI por las dos caras.",
        Residente => $"{nombre ?? "Jugador/a"} (residente los últimos 12 meses): manda a {CorreoDocumentos} su certificado de empadronamiento actualizado.",
        _ => null,
    };

    private static string? Valor(IReadOnlyList<string?>? lista, int i) => lista is not null && i < lista.Count ? Texto.Limpio(lista[i]) : null;
}
