using System.Reflection;
using FEP.Api.Controllers;
using FEP.Api.Controllers.Gestion;
using FEP.Api.Controllers.Legacy;
using FEP.Api.Controllers.Me;
using FEP.Api.Controllers.Partners;
using FEP.Api.Controllers.Publico;
using FEP.Api.Controllers.Webhooks;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Tests.Arquitectura;

/// <summary>
/// Reglas de las superficies: todo controlador de la API hereda de la base de su superficie (que fija la seguridad)
/// y su ruta empieza por el prefijo de esa superficie. Evita, por ejemplo, un controlador de gestión publicado sin
/// autenticación o un controlador público colgado de <c>/api/v1/me</c>.
/// </summary>
public sealed class SuperficiesTests
{
    private static readonly (Type Base, string Prefijo)[] Superficies =
    [
        (typeof(PublicoControllerBase), RutasApi.Publico),
        (typeof(MeControllerBase), RutasApi.Me),
        (typeof(GestionControllerBase), RutasApi.Gestion),
        (typeof(PartnersControllerBase), RutasApi.Partners),
        (typeof(WebhooksControllerBase), RutasApi.Webhooks),
        (typeof(LegacyControllerBase), RutasApi.Legacy),
    ];

    /// <summary>Controladores de la API y, para comprobar que las reglas funcionan, los de prueba.</summary>
    public static TheoryData<string> Ensamblados => new() { "FEP.Api", "FEP.Api.Tests" };

    private static IEnumerable<Type> Controladores(string ensamblado) => Assembly.Load(ensamblado).GetTypes()
        .Where(t => t is { IsAbstract: false, IsClass: true } && typeof(ControllerBase).IsAssignableFrom(t));

    private static List<string> Rutas(Type t) =>
        t.GetCustomAttributes<RouteAttribute>(inherit: true).Select(r => r.Template).ToList();

    [Theory]
    [MemberData(nameof(Ensamblados))]
    public void Todo_controlador_hereda_de_una_superficie(string ensamblado)
    {
        var sueltos = Controladores(ensamblado)
            .Where(t => !Superficies.Any(s => s.Base.IsAssignableFrom(t)))
            .Select(t => t.FullName)
            .ToList();

        Assert.Empty(sueltos);
    }

    [Theory]
    [MemberData(nameof(Ensamblados))]
    public void La_ruta_empieza_por_el_prefijo_de_su_superficie(string ensamblado)
    {
        var mal = Controladores(ensamblado)
            .Where(t =>
            {
                var superficie = Superficies.First(s => s.Base.IsAssignableFrom(t));
                var rutas = Rutas(t);
                // La fachada Legacy usa el prefijo exacto en la clase y la operación en cada acción (/API/Produccion/paises).
                return rutas.Count == 0 ||
                       rutas.Any(r => !r.Equals(superficie.Prefijo, StringComparison.OrdinalIgnoreCase)
                                      && !r.StartsWith(superficie.Prefijo + "/", StringComparison.OrdinalIgnoreCase));
            })
            .Select(t => t.FullName)
            .ToList();

        Assert.Empty(mal);
    }

    [Theory]
    [MemberData(nameof(Ensamblados))]
    public void Un_controlador_publico_no_usa_prefijos_reservados(string ensamblado)
    {
        var mal = Controladores(ensamblado)
            .Where(t => typeof(PublicoControllerBase).IsAssignableFrom(t))
            .Where(t => Rutas(t).Any(r => RutasApi.Reservados.Any(p => r.StartsWith(p, StringComparison.OrdinalIgnoreCase))))
            .Select(t => t.FullName)
            .ToList();

        Assert.Empty(mal);
    }

    [Fact]
    public void Los_controladores_de_prueba_cubren_las_superficies_protegidas()
    {
        // Si alguien borra un controlador de prueba, el test de seguridad 401 dejaría de comprobar esa superficie.
        var bases = Controladores("FEP.Api.Tests").Select(t => t.BaseType).ToHashSet();

        Assert.Contains(typeof(MeControllerBase), bases);
        Assert.Contains(typeof(GestionControllerBase), bases);
        Assert.Contains(typeof(PartnersControllerBase), bases);
    }
}
