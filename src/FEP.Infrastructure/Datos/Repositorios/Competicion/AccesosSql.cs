using FEP.Application.Competicion;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>Qué filas de <c>SFEP_TorneosEquipos_Acesso</c> cuentan al preinscribirse, pagar y enseñar la lista de clubes.</summary>
internal static class AccesosSql
{
    /// <summary>
    /// Hora de cierre del torneo (<c>t</c>) si la fila (<c>a</c>) está sin finalizar; si no, NULL. Necesita <c>SET DATEFORMAT dmy</c>.
    /// </summary>
    internal static readonly string CierreSinFinalizar = $"""
        (CASE WHEN a.Borrado = 'S' THEN
            CASE WHEN LTRIM(RTRIM(CAST(t.Preinscripcion AS nvarchar(10)))) = 'S' THEN {Fecha("t.FechaPreInscripcion")} ELSE {Fecha("t.FechaInscripcion")} END END)
        """;

    /// <summary>
    /// Las no borradas y las que el club dejó sin pagar en la web: <c>Borrado = 'S'</c>, pedido de la pasarela sin pagar y el
    /// usuario de la web en <c>QuienMod</c>. Las que borra la gestión llevan el usuario de quien las borra
    /// (Torneos_AccesoEquipos_Modificar.asp), así que no entran.
    /// </summary>
    /// <param name="a">Alias (o nombre) de la tabla.</param>
    internal static string Vigente(string a) => $"""
        ({a}.Borrado = 'N' OR ({a}.Borrado = 'S' AND {Entero(a + ".QuienMod")} = {PreinscripcionesRepository.QuienModWeb}
            AND LTRIM(RTRIM(CAST({a}.FP AS nvarchar(10)))) = 'P' AND {Entero(a + ".OrderPasarela")} > 0 AND {Decimal(a + ".Precio")} > 0
            AND COALESCE(LTRIM(RTRIM(CAST({a}.CodigoPasarela AS nvarchar(20)))), '') <> '{PagoEquipos.Pagado}'))
        """;
}
