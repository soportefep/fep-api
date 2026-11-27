using FEP.Application.Comun;
using FEP.Contracts.Formacion;

namespace FEP.Application.Formacion;

/// <summary>
/// Caso de uso: convocatorias de formación con la inscripción abierta, de un grupo (monitor, foco, juez) o de los tres.
/// </summary>
/// <remarks>
/// Cambio respecto a web-fep-002: el «ahora» es la hora de Madrid (<see cref="IReloj"/>) y no la hora local del
/// servidor, que en un servidor en UTC adelantaría o retrasaría el cierre de inscripciones una o dos horas.
/// </remarks>
public sealed class ObtenerConvocatoriasAbiertas(IConvocatoriasRepository repositorio, IReloj reloj)
{
    public async Task<Resultado<IReadOnlyList<ConvocatoriaDto>>> EjecutarAsync(string? categoria, CancellationToken ct)
    {
        IReadOnlyList<string> categoriasBd;
        if (string.IsNullOrWhiteSpace(categoria))
        {
            categoriasBd = CategoriasFormacion.TodosLosValoresBd();
        }
        else if (CategoriasFormacion.TryParse(categoria, out var grupo))
        {
            categoriasBd = CategoriasFormacion.ValoresBd(grupo);
        }
        else
        {
            return Resultado<IReadOnlyList<ConvocatoriaDto>>.Invalido(
                nameof(categoria), $"Valores admitidos: {CategoriasFormacion.ValoresAdmitidos}.");
        }

        var filas = await repositorio.ObtenerAbiertasAsync(categoriasBd, reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false);

        var convocatorias = new List<ConvocatoriaDto>(filas.Count);
        foreach (var f in filas)
        {
            // El SQL ya filtra; se comprueba por robustez (categoría desconocida o sin tope de inscripción).
            if (CategoriasFormacion.DesdeValorBd(f.Categoria) is not { } grupoFila || f.FechaInscripcion is not { } tope)
            {
                continue;
            }

            convocatorias.Add(new ConvocatoriaDto(
                CategoriasFormacion.Clave(grupoFila),
                Texto.Requerido(f.Categoria),
                Texto.Requerido(f.Titulo),
                f.FechaInicio is { } ini ? DateOnly.FromDateTime(ini) : null,
                f.FechaFin is { } fin ? DateOnly.FromDateTime(fin) : null,
                Texto.Limpio(f.Lugar),
                Texto.Limpio(f.Localidad),
                tope));
        }

        return Resultado<IReadOnlyList<ConvocatoriaDto>>.Ok(convocatorias);
    }
}
