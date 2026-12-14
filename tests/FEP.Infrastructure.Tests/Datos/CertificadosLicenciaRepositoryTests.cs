using FEP.Application.Licencias;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de la solicitud de certificados contra el SQL Server temporal (118-licencias-certificados.sql; licencias 9908xx).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class CertificadosLicenciaRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<ICertificadosLicenciaRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<ICertificadosLicenciaRepository>());
    }

    [FactConDocker]
    public async Task La_persona_sale_por_su_licencia_de_cada_tipo_y_si_esta_federada()
    {
        var jugadora = await Repo(r => r.PersonaAsync("J", 990801, 2026, default));
        var menor = await Repo(r => r.PersonaAsync("J", 990802, 2026, default));
        var silla = await Repo(r => r.PersonaAsync("S", 990804, 2026, default));
        var tecnico = await Repo(r => r.PersonaAsync("T", 990803, 2026, default));

        Assert.Equal(("CARLA CERTIFICADO PRUEBA", true), (jugadora!.Nombre, jugadora.Federado));
        Assert.Equal(new DateTime(1990, 2, 2), jugadora.FechaNacimiento);
        Assert.Equal(("Dani Certificado", false), (menor!.Nombre, menor.Federado));   // sin NombreCompleto; solo licencia del año pasado
        Assert.Equal("Dani Certificado", silla!.Nombre);
        Assert.False(tecnico!.Federado);   // técnico sin tramitar
        Assert.Null(await Repo(r => r.PersonaAsync("T", 990801, 2026, default)));
    }

    [FactConDocker]
    public async Task El_club_sale_por_su_codigo_y_si_ha_renovado()
    {
        var club = await Repo(r => r.ClubAsync("0280001", 2026, default));
        var noRenovado = await Repo(r => r.ClubAsync("0280003", 2026, default));

        Assert.Equal(("Club de Pádel Ejemplo", true), (club!.Nombre, club.Federado));
        Assert.False(noRenovado!.Federado);
        Assert.Null(await Repo(r => r.ClubAsync("9999999", 2026, default)));
        Assert.Null(await Repo(r => r.ClubAsync("0280004", 2026, default)));   // de baja
    }

    [FactConDocker]
    public async Task Se_guarda_con_un_pedido_nuevo_y_el_pago_se_anota_una_vez()
    {
        var ahora = new DateTime(2026, 12, 14, 12, 30, 0);
        var g1 = await Repo(r => r.GuardarAsync(new NuevoCertificado(ahora, "Ranking", "", "30/06/2026", "Para la beca", "Federado", 990801,
            "CARLA CERTIFICADO PRUEBA", "", "", "600111222", "carla@ejemplo.test", 5m, "", ""), default));
        var g2 = await Repo(r => r.GuardarAsync(new NuevoCertificado(ahora, "Licencia", "", "", "", "Club", 0,
            "", "", "", "600111222", "club@ejemplo.test", 15m, "0280003", "Club No Renovado"), default));

        Assert.Equal(g1.Pedido + 1, g2.Pedido);
        var fila = await Repo(r => r.PorPedidoAsync(g1.Pedido, default));
        Assert.Equal((g1.Id, "Ranking", "30/06/2026", 990801, "CARLA CERTIFICADO PRUEBA", 5m, false),
            (fila!.Id, fila.TipoCertificado, fila.FechaRanking, fila.Licencia, fila.Solicitante, fila.Importe, fila.Pagado));

        await Repo(async r => { await r.AnotarRechazoAsync(g1.Id, "0190", ahora, default); return 0; });
        Assert.False((await Repo(r => r.PorPedidoAsync(g1.Pedido, default)))!.Pagado);
        Assert.True(await Repo(r => r.MarcarPagadoAsync(g1.Id, ahora, default)));
        Assert.False(await Repo(r => r.MarcarPagadoAsync(g1.Id, ahora, default)));   // ya constaba: no se repite el aviso
        await Repo(async r => { await r.AnotarRechazoAsync(g1.Id, "0190", ahora, default); return 0; });
        Assert.True((await Repo(r => r.PorPedidoAsync(g1.Pedido, default)))!.Pagado);   // un rechazo posterior no pisa el pago

        var club = await Repo(r => r.PorPedidoAsync(g2.Pedido, default));
        Assert.Equal(("Club", "Club No Renovado", 15m), (club!.TipoSolicitante, club.Club, club.Importe));
    }
}
