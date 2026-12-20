using System.Globalization;
using System.Text.RegularExpressions;
using FEP.Application.Comun;
using FEP.Contracts.Clubes;
using FEP.Contracts.Comun;

namespace FEP.Application.Clubes;

/// <summary>
/// Casos de uso de clubes para la cara nueva. Origen: Clubes_Fed, Clubes_Listado, Clubes_Cercanos, Clubes_Localidades y
/// Datos_Club de la API antigua, con los datos sin alterar, coordenadas numéricas y solo clubes activos.
/// </summary>
public sealed partial class ConsultarClubes(IClubesRepository repositorio, IReloj reloj)
{
    private const string UrlFotos = "https://www.padelfederacion.es/refs/images/Clubes/";
    private const string UrlLogos = "https://padelfederacion.es/Paginas/images/";

    /// <summary>
    /// Búsqueda paginada de clubes activos. Con <paramref name="soloRenovados"/>, solo los que tienen renovada la afiliación
    /// del año en curso (como el buscador de Clubes.asp); el total y las páginas cuentan solo esos.
    /// </summary>
    public async Task<Resultado<PaginaDto<ClubResumenDto>>> BuscarAsync(
        int? federacion, int? provincia, string? localidad, string? texto, int pagina, int limite, CancellationToken ct,
        bool soloRenovados = false)
    {
        if (federacion is < 1 or > 99)
        {
            return Resultado<PaginaDto<ClubResumenDto>>.Invalido(nameof(federacion), "La federación debe estar entre 1 y 99.");
        }

        if (provincia is < 1 or > 99)
        {
            return Resultado<PaginaDto<ClubResumenDto>>.Invalido(nameof(provincia), "La provincia debe estar entre 1 y 99.");
        }

        if (pagina is < 1 or > 10_000)
        {
            return Resultado<PaginaDto<ClubResumenDto>>.Invalido(nameof(pagina), "La página debe estar entre 1 y 10000.");
        }

        if (limite is < 1 or > 100)
        {
            return Resultado<PaginaDto<ClubResumenDto>>.Invalido(nameof(limite), "El límite debe estar entre 1 y 100.");
        }

        if (texto?.Length > 100 || localidad?.Length > 100)
        {
            return Resultado<PaginaDto<ClubResumenDto>>.Invalido(nameof(texto), "Los textos de búsqueda no pueden superar 100 caracteres.");
        }

        var filtro = new FiltroClubes(
            federacion, provincia, Texto.Limpio(localidad), Texto.Limpio(texto), soloRenovados ? reloj.HoyMadrid.Year : null);
        var (total, filas) = await repositorio.BuscarAsync(filtro, (pagina - 1) * limite, limite, ct).ConfigureAwait(false);
        var renovados = await RenovadosAsync(filas.Select(f => f.IdClub), ct).ConfigureAwait(false);

        return Resultado<PaginaDto<ClubResumenDto>>.Ok(new PaginaDto<ClubResumenDto>(
            total, pagina, limite, [.. filas.Select(f => Resumen(f, renovados.Contains(f.IdClub.TrimEnd(' '))))]));
    }

    /// <summary>Clubes activos a menos de <paramref name="radioKm"/> km de un punto, por distancia.</summary>
    public async Task<Resultado<IReadOnlyList<ClubCercanoDto>>> CercanosAsync(decimal latitud, decimal longitud, decimal radioKm, CancellationToken ct)
    {
        if (latitud is < -90 or > 90 || longitud is < -180 or > 180)
        {
            return Resultado<IReadOnlyList<ClubCercanoDto>>.Invalido(nameof(latitud), "Coordenadas fuera de rango.");
        }

        if (radioKm is <= 0 or > 200)
        {
            return Resultado<IReadOnlyList<ClubCercanoDto>>.Invalido(nameof(radioKm), "El radio debe ser mayor que 0 y como mucho 200 km.");
        }

        var filas = await repositorio.CercanosAsync((double)latitud, (double)longitud, (double)radioKm, soloActivos: true, ct).ConfigureAwait(false);
        var renovados = await RenovadosAsync(filas.Select(f => f.IdClub), ct).ConfigureAwait(false);

        return Resultado<IReadOnlyList<ClubCercanoDto>>.Ok([.. filas.Select(f => new ClubCercanoDto(
            Resumen(new ClubFila(f.IdClub, f.Club, f.IdProvincia, f.Provincia, f.Localidad, f.Direccion, f.CP, f.Telefono, f.Email, f.Web, f.Latitud, f.Longitud),
                renovados.Contains(f.IdClub.TrimEnd(' '))),
            Math.Round((decimal)f.Distancia, 1, MidpointRounding.AwayFromZero)))]);
    }

    /// <summary>Localidades con clubes activos en una provincia.</summary>
    public async Task<Resultado<IReadOnlyList<string>>> LocalidadesAsync(int provincia, CancellationToken ct)
    {
        if (provincia is < 1 or > 99)
        {
            return Resultado<IReadOnlyList<string>>.Invalido(nameof(provincia), "La provincia debe estar entre 1 y 99.");
        }

        var localidades = await repositorio.LocalidadesAsync(provincia, soloActivos: true, ct).ConfigureAwait(false);
        return Resultado<IReadOnlyList<string>>.Ok([.. localidades.Select(Texto.Requerido).Where(l => l.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)]);
    }

    /// <summary>Ficha de un club activo. Válido con <c>Valor = null</c> si no existe.</summary>
    public async Task<Resultado<ClubDetalleDto?>> DetalleAsync(string idClub, CancellationToken ct)
    {
        if (!IdClubValido().IsMatch(idClub))
        {
            return Resultado<ClubDetalleDto?>.Invalido("id", "El código de club solo admite letras y números (máximo 10).");
        }

        var (club, fotos) = await repositorio.DetalleAsync(idClub, ct).ConfigureAwait(false);
        if (club is null)
        {
            return Resultado<ClubDetalleDto?>.Ok(null);
        }

        var telefonos = new[] { club.Telefono, club.Telefono2 }.Select(Texto.Limpio).OfType<string>().Distinct().ToList();
        var emails = new[] { club.Email, club.EmailFiscal }.Select(Texto.Limpio).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var instalaciones = new (string Tipo, int? Pistas)[]
            {
                ("Cubiertas de muro", club.PistasCubMuro),
                ("Descubiertas de muro", club.PistasDesMuro),
                ("Cubiertas de cristal", club.PistasCubCristal),
                ("Descubiertas de cristal", club.PistasDesCristal),
                ("Individuales", club.PistasInd),
            }
            .Where(i => i.Pistas > 0)
            .Select(i => new InstalacionDto(i.Tipo, i.Pistas!.Value))
            .ToList();
        var logo = Texto.Limpio(club.Logo);

        return Resultado<ClubDetalleDto?>.Ok(new ClubDetalleDto(
            Texto.Requerido(club.IdClub),
            Texto.Requerido(club.Club),
            club.IdProvincia,
            Texto.Limpio(club.Provincia),
            Texto.Limpio(club.Localidad),
            Texto.Limpio(club.Direccion),
            Texto.Limpio(club.CP),
            telefonos,
            emails,
            Texto.Limpio(club.Web),
            Coordenada(club.Latitud),
            Coordenada(club.Longitud),
            instalaciones,
            new ServiciosClubDto(club.Clases == "S", club.TPV == "S", club.ReservaWeb == "S", club.ReservaSMS == "S", club.ReservaTelf == "S", club.OrganizaPartidos == "S"),
            [.. fotos.Select(Texto.Limpio).OfType<string>().Select(f => UrlFotos + f)],
            logo is null or "0" or "1" ? null : UrlLogos + logo));
    }

    private async Task<HashSet<string>> RenovadosAsync(IEnumerable<string> ids, CancellationToken ct)
    {
        var renovaciones = await repositorio.RenovacionesAsync([.. ids.Distinct()], reloj.HoyMadrid.Year, ct).ConfigureAwait(false);
        return [.. renovaciones.Where(r => r.Value?.Trim() == "S").Select(r => r.Key)];
    }

    private static ClubResumenDto Resumen(ClubFila f, bool renovado) => new(
        Texto.Requerido(f.IdClub),
        Texto.Requerido(f.Club),
        f.IdProvincia,
        Texto.Limpio(f.Provincia),
        Texto.Limpio(f.Localidad),
        Texto.Limpio(f.Direccion),
        Texto.Limpio(f.CP),
        Texto.Limpio(f.Telefono),
        Texto.Limpio(f.Email),
        Texto.Limpio(f.Web),
        Coordenada(f.Latitud),
        Coordenada(f.Longitud),
        renovado);

    private static decimal? Coordenada(string? texto) =>
        decimal.TryParse(Texto.Limpio(texto), NumberStyles.Float, CultureInfo.InvariantCulture, out var valor) && valor != 0 ? valor : null;

    [GeneratedRegex("^[0-9A-Za-z]{1,10}$")]
    private static partial Regex IdClubValido();
}
