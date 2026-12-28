using FEP.Application.Competicion;
using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>SQL de los certificados de participación contra el SQL Server temporal (110-competicion-certificados.sql; torneo 7201).</summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class CertificadosRepositoryTests(BaseDatosPruebas bd)
{
    private async Task<T> Repo<T>(Func<ICertificadosRepository, Task<T>> accion)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FEP"] = bd.CadenaConexion })
            .Build();
        await using var servicios = new ServiceCollection().AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        return await accion(ambito.ServiceProvider.GetRequiredService<ICertificadosRepository>());
    }

    private static async Task<int> IdTj(BaseDatosPruebas bd, int licencia)
    {
        await using var conexion = new Microsoft.Data.SqlClient.SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        await using var cmd = new Microsoft.Data.SqlClient.SqlCommand("SELECT IdTJ FROM dbo.SFEP_Inscripciones_Equipos_Jugadores WHERE NumLicencia = @L", conexion);
        cmd.Parameters.AddWithValue("@L", licencia);
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    [FactConDocker]
    public async Task El_jugador_trae_dni_torneo_fechas_club_y_si_ha_firmado()
    {
        var id = await IdTj(bd, 990201);
        var j = await Repo(r => r.JugadorAsync(id, default));

        Assert.NotNull(j);
        Assert.Equal((990201, "Rosa", "Firmada", "00000001R", true), (j.Licencia, j.Nombre, j.Apellido1, j.Dni, j.Aceptado));
        Assert.True(j.Sorteado);   // tiene cuadro (datos-prueba/110)
        Assert.Equal((7201, "Cto. Equipos Certificado Prueba", 2031), (j.IdTorneo, j.Torneo, j.Anio));
        Assert.Equal((new DateTime(2031, 5, 8), new DateTime(2031, 5, 10), new DateTime(2031, 4, 20, 12, 0, 0)), (j.FechaInicio, j.FechaFin, j.FinInscripcion));
        Assert.Equal(("Club de Pádel Ejemplo", "Madrid"), (j.Club, j.Localidad));

        var idSinFirmar = await IdTj(bd, 990202);
        var sinFirmar = await Repo(r => r.JugadorAsync(idSinFirmar, default));
        Assert.False(sinFirmar!.Aceptado);
    }

    [FactConDocker]
    public async Task Un_jugador_o_un_equipo_borrado_no_existe()
    {
        var (borrado, deEquipoBorrado) = (await IdTj(bd, 990203), await IdTj(bd, 990204));
        Assert.Null(await Repo(r => r.JugadorAsync(borrado, default)));
        Assert.Null(await Repo(r => r.JugadorAsync(deEquipoBorrado, default)));
        Assert.Null(await Repo(r => r.JugadorAsync(-1, default)));
    }

    private static async Task<int> IdInsc(BaseDatosPruebas bd, string borrado)
    {
        await using var conexion = new Microsoft.Data.SqlClient.SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        await using var cmd = new Microsoft.Data.SqlClient.SqlCommand("SELECT IdInsc FROM dbo.SFEP_Inscripciones WHERE IdPrueba = 7211 AND Borrado = @B", conexion);
        cmd.Parameters.AddWithValue("@B", borrado);
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    [FactConDocker]
    public async Task La_pareja_trae_sus_dos_jugadores_con_su_dni_y_si_han_firmado_las_clausulas()
    {
        var id = await IdInsc(bd, "N");
        var jugadores = await Repo(r => r.ParejaAsync(id, default));

        Assert.Equal([(990201, "00000001R", true), (990202, "00000002W", false)], jugadores.Select(j => (j.Licencia ?? 0, j.Dni, j.Aceptado)));
        Assert.All(jugadores, j => Assert.Equal((id, 7211, "Cto. Parejas Certificado Prueba", "Club de Pádel Ejemplo"), (j.Id, j.IdTorneo, j.Torneo, j.Club)));
        var borrada = await IdInsc(bd, "S");
        Assert.Empty(await Repo(r => r.ParejaAsync(borrada, default)));
    }

    [FactConDocker]
    public async Task En_una_pareja_de_menores_el_tutor_se_guarda_en_las_columnas_de_su_jugador()
    {
        var id = await IdInsc(bd, "N");
        await using var conexion = new Microsoft.Data.SqlClient.SqlConnection(bd.CadenaConexion);
        await conexion.OpenAsync();
        async Task<string> Tutores()
        {
            await using var cmd = new Microsoft.Data.SqlClient.SqlCommand("SELECT CONCAT(AceptaTutor, '|', AceptaDNITutor, '|', AceptaTutor2, '|', AceptaDNITutor2, '|', AceptaFotosJug2) FROM dbo.SFEP_Inscripciones WHERE IdInsc = @Id", conexion);
            cmd.Parameters.AddWithValue("@Id", id);
            return (string)(await cmd.ExecuteScalarAsync())!;
        }

        try
        {
            await Repo(async r => { await r.FirmarParejaAsync(id, 2, false, "Ana Tutora", "00000009X", default); return true; });
            Assert.Equal("||Ana Tutora|00000009X|N", await Tutores());
            await Repo(async r => { await r.FirmarParejaAsync(id, 2, true, null, null, default); return true; });   // sin tutor no se toca
            Assert.Equal("||Ana Tutora|00000009X|S", await Tutores());
        }
        finally
        {
            // Como estaba: las demás pruebas cuentan con que el jugador 2 no ha firmado.
            await using var cmd = new Microsoft.Data.SqlClient.SqlCommand("UPDATE dbo.SFEP_Inscripciones SET AceptaLOPDJug2 = NULL, AceptaFotosJug2 = NULL, AceptaTutor2 = NULL, AceptaDNITutor2 = NULL WHERE IdInsc = @Id", conexion);
            cmd.Parameters.AddWithValue("@Id", id);
            await cmd.ExecuteNonQueryAsync();
        }
    }

    [FactConDocker]
    public async Task La_clave_es_la_de_la_ficha_de_su_licencia()
    {
        Assert.True(await Repo(r => r.ClaveCorrectaAsync(990201, "ClaveR1", default)));
        Assert.False(await Repo(r => r.ClaveCorrectaAsync(990201, "claver1", default)));
        Assert.False(await Repo(r => r.ClaveCorrectaAsync(990201, "ClaveT2", default)));
    }
}
