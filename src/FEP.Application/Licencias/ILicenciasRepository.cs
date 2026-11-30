namespace FEP.Application.Licencias;

/// <summary>
/// Ficha completa de una persona (<c>SFEP_Fichas</c>) tal como la entrega hoy Datos_Ficha: CON DNI, domicilio, móvil,
/// email, nacionalidad, discapacidad, tarjeta sanitaria y cuenta bancaria. Solo para la fachada Legacy, por decisión del
/// 30/11/2026 (igual que hoy, sin la escritura); la cara nueva no la devuelve nunca.
/// </summary>
public sealed record FichaCompletaFila(
    int LicenciaJugador, string? Nombre, string? Apellido1, string? Apellido2, string? Dni, DateTime? FechaNac, string? Genero,
    string? Domicilio, string? Localidad, string? CP, int? Provincia, int? Nacionalidad, int? SegundaNacionalidad,
    string? Discapacitado, string? Foto, string? NumSip, string? Iban, string? Banco, string? Oficina, string? DC, string? Cuenta,
    string? Movil, string? Email);

/// <summary>Licencia de jugador de un año con su club de licencia y su club nacional (si existe).</summary>
public sealed record LicenciaAnioFila(
    string? Tramitado, string? ClubLicencia, string? Club, string? ClubNacional, string? ClubNacionalNombre, bool ClubNacionalExiste,
    string? TorneoAut, int? Federacion, decimal? Precio, DateTime? FechaFinLicencia1);

/// <summary>Ranking visible (no de suma) en el que aparece una licencia.</summary>
public sealed record RankingFichaFila(string? Ranking, decimal? Posicion, decimal? Puntos);

/// <summary>Datos básicos de una licencia (Info_Jugador): CON DNI, fecha de nacimiento y email.</summary>
public sealed record JugadorBasicoFila(
    int LicenciaJugador, string? Nombre, string? Apellido1, string? Apellido2, string? Dni, DateTime? FechaNac, string? Email, string? Genero);

/// <summary>Filtros de Jugadores (ya comprobados). <c>null</c> = sin filtro.</summary>
public sealed record FiltroJugadores(
    string? Genero, IReadOnlyList<int>? Provincias, string? Renovado, int? AnioMin, int? AnioMax, bool FiltrarAnios,
    int? IdFederacion, string? Busqueda, string? OrdenarPor, bool Descendente, int Limite, int Pagina, int AnioActual);

/// <summary>Persona del listado de Jugadores: CON DNI, fecha de nacimiento, domicilio y email (como hoy).</summary>
public sealed record JugadorListadoFila(
    int LicenciaJugador, string? Nombre, string? Apellido1, string? Apellido2, string? Email, string? Tramitado, int? Ano,
    string? ClubLicencia, int? Federacion, string? Dni, DateTime? FechaNac, string? Genero, string? Domicilio, string? Localidad,
    string? CP, string? Provincia);

/// <summary>Tarifa de licencia (<c>SFEP_TarifasLicencia</c>).</summary>
public sealed record TarifaLicenciaFila(string? Texto, string? Tipo, int? AnoInicial, int? AnoFinal, decimal? Precio);

/// <summary>Número territorial de una ficha y su licencia FEP, con el nombre.</summary>
public sealed record NumeroTerritorialFila(string? NumTerritorial, int LicenciaJugador, string? Nombre, string? Apellido1, string? Apellido2);

/// <summary>
/// Lectura de fichas, licencias y tarifas. Origen: Ficha.asp (Datos_Ficha), Info_Jugador, Jugadores, Precios_Licencias,
/// tarifas.asp, API_NumFEP_Cat y usuarioRegistrado de la API antigua (docs/api-antigua/licencias.md).
/// </summary>
public interface ILicenciasRepository
{
    /// <summary>La ficha de una licencia (la de menor id si hay duplicadas), su licencia de jugador del año y sus rankings.</summary>
    Task<(FichaCompletaFila? Ficha, LicenciaAnioFila? Licencia, IReadOnlyList<RankingFichaFila> Rankings)> FichaAsync(int licencia, int anio, CancellationToken ct);

    /// <summary>Datos básicos de una licencia y la abreviatura de la federación de su última licencia (<c>null</c> si no tiene).</summary>
    Task<(JugadorBasicoFila? Jugador, bool TieneFederacion, string? Federacion)> JugadorAsync(int licencia, CancellationToken ct);

    /// <summary>Una página del listado de personas con licencia y el total sin paginar.</summary>
    Task<(int Total, IReadOnlyList<JugadorListadoFila> Pagina)> JugadoresAsync(FiltroJugadores filtro, CancellationToken ct);

    /// <summary>Tarifas de una federación y año de un tipo, por año inicial.</summary>
    Task<IReadOnlyList<TarifaLicenciaFila>> TarifasPorTipoAsync(int idFederacion, string anio, string tipo, CancellationToken ct);

    /// <summary>Todas las tarifas de una federación y año, en orden de alta.</summary>
    Task<IReadOnlyList<TarifaLicenciaFila>> TarifasAsync(int idFederacion, string anio, CancellationToken ct);

    /// <summary>Todas las fichas con número territorial (de todas las federaciones, como hoy), por licencia.</summary>
    Task<IReadOnlyList<NumeroTerritorialFila>> NumerosTerritorialesAsync(CancellationToken ct);

    /// <summary>Si hay alguna ficha con ese DNI y esa fecha de nacimiento.</summary>
    Task<bool> ExisteFichaAsync(string dni, DateTime fechaNacimiento, CancellationToken ct);
}
