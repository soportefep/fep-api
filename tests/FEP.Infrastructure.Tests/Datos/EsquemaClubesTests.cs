using FEP.Infrastructure.Tests.Soporte;
using Microsoft.Data.SqlClient;

namespace FEP.Infrastructure.Tests.Datos;

/// <summary>
/// El esquema de pruebas de Clubes se carga y se comporta como suponen las consultas de la API: ceros a la izquierda
/// en IdClub, intercalación española (acentos), comparación sin acentos cuando la consulta la pide y fechas en texto.
/// Si el esquema real contradice algún supuesto, estos tests son los primeros que fallarán al sustituirlo.
/// </summary>
[Collection(ColeccionBaseDatos.Nombre)]
public sealed class EsquemaClubesTests(BaseDatosPruebas bd)
{
    [FactConDocker]
    public async Task Los_datos_de_prueba_se_cargan()
    {
        Assert.Equal(10, await bd.EscalarAsync("SELECT COUNT(*) FROM dbo.SFEP_Clubes"));
        // Las de 2031 son de las estadísticas de Federación (090-federacion.sql).
        Assert.Equal(7, await bd.EscalarAsync("SELECT COUNT(*) FROM dbo.SFEP_Clubes_Licencia WHERE [Año] <> 2031"));
    }

    [FactConDocker]
    public async Task IdClub_conserva_los_ceros_a_la_izquierda()
    {
        var club = await bd.EscalarAsync(
            "SELECT Club FROM dbo.SFEP_Clubes WHERE IdClub = @Id",
            new SqlParameter("@Id", System.Data.SqlDbType.VarChar, 20) { Value = "0280001" });

        Assert.Equal("Club de Pádel Ejemplo", club);
    }

    [FactConDocker]
    public async Task La_BD_no_distingue_mayusculas_pero_si_acentos()
    {
        // Modern_Spanish_CI_AS: «padel centro» encuentra «PADEL CENTRO», pero «padel» no encuentra «Pádel».
        Assert.Equal(1, await bd.EscalarAsync("SELECT COUNT(*) FROM dbo.SFEP_Clubes WHERE Club LIKE '%padel centro%'"));
        Assert.Equal(0, await bd.EscalarAsync("SELECT COUNT(*) FROM dbo.SFEP_Clubes WHERE Club LIKE '%pádel centro%'"));
    }

    [FactConDocker]
    public async Task Con_COLLATE_sin_acentos_padel_encuentra_Padel_como_hace_el_buscador()
    {
        var total = await bd.EscalarAsync(
            "SELECT COUNT(*) FROM dbo.SFEP_Clubes WHERE Club COLLATE Latin1_General_CI_AI LIKE @T",
            new SqlParameter("@T", "%padel%"));

        // «Club de Pádel Ejemplo», «PADEL CENTRO PRUEBA», «Pádel Sevilla Ñandú» y «Club Málaga 100% Pádel».
        Assert.Equal(4, total);
    }

    [FactConDocker]
    public async Task La_fecha_de_nacimiento_en_texto_se_convierte_y_las_invalidas_dan_null()
    {
        Assert.Equal(2010, await bd.EscalarAsync(
            "SELECT YEAR(TRY_CONVERT(date, FechaNac, 103)) FROM dbo.SFEP_Fichas WHERE LicenciaJugador = 900001"));
        Assert.Null(await bd.EscalarAsync(
            "SELECT YEAR(TRY_CONVERT(date, FechaNac, 103)) FROM dbo.SFEP_Fichas WHERE LicenciaJugador = 900004"));
    }

    [FactConDocker]
    public async Task El_esquema_de_pruebas_no_tiene_columnas_de_secretos_salvo_las_de_la_fachada_Legacy()
    {
        // Excepciones permitidas, y ninguna sale nunca en una respuesta de la API:
        // - SFEP_Federaciones.Secret_Key: solo la lee la comprobación de credenciales de la fachada Legacy.
        // - SFEP_Fichas.ClaveMod: la clave personal de cada licencia. «Busco pareja» y los certificados solo la COMPARAN en
        //   la BD (ClavePersonal.cs); «Solicita tu clave» la crea si falta y la envía por email al titular de la licencia.
        // - SFEP_Usuarios.clave: la clave de los usuarios de la gestión antigua. El inicio de sesión de la gestión nueva solo la
        //   COMPARA en la BD (UsuariosGestionRepository.cs, como ControlAcceso.asp); nunca la lee ni la escribe.
        // Una columna nueva de claves, tokens o contraseñas tiene que justificarse aquí.
        var secretas = await bd.EscalarAsync("""
            SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
            WHERE (COLUMN_NAME LIKE '%Clave%' OR COLUMN_NAME LIKE '%Secret%' OR COLUMN_NAME LIKE '%Token%'
                   OR COLUMN_NAME LIKE '%Password%' OR COLUMN_NAME LIKE '%apikey%')
              AND NOT (TABLE_NAME = 'SFEP_Federaciones' AND COLUMN_NAME = 'Secret_Key')
              AND NOT (TABLE_NAME = 'SFEP_Fichas' AND COLUMN_NAME = 'ClaveMod')
              AND NOT (TABLE_NAME = 'SFEP_Usuarios' AND COLUMN_NAME = 'clave')
            """);

        Assert.Equal(0, secretas);
    }
}
