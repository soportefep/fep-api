using FEP.Application.Clubes;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Infrastructure.Datos.Repositorios.Clubes;
using FEP.Infrastructure.Datos.Repositorios.Competicion;
using FEP.Application.Federacion;
using FEP.Application.Formacion;
using FEP.Application.Integraciones;
using FEP.Application.Rankings;
using FEP.Application.Territorios;
using FEP.Infrastructure.Datos.Repositorios.Federacion;
using FEP.Infrastructure.Datos.Repositorios.Formacion;
using FEP.Infrastructure.Datos.Repositorios.Integraciones;
using FEP.Infrastructure.Datos.Repositorios.Rankings;
using FEP.Infrastructure.Datos.Repositorios.Territorios;
using FEP.Infrastructure.Comun;
using FEP.Infrastructure.Datos;
using FEP.Infrastructure.Salud;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure;

/// <summary>Registro de los servicios de la capa de infraestructura.</summary>
public static class DependencyInjection
{
    /// <summary>Registra el reloj, el acceso a datos y (más adelante) los repositorios y servicios externos.</summary>
    public static IServiceCollection AddFepInfrastructure(this IServiceCollection services, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuracion);

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IReloj, RelojMadrid>();
        services.AddSingleton<IDbConnectionFactory>(new SqlConnectionFactory(configuracion));

        // Repositorios por módulo (Datos/Repositorios/<Modulo>)
        services.AddScoped<IConvocatoriasRepository, ConvocatoriasRepository>();
        services.AddScoped<ITerritoriosRepository, TerritoriosRepository>();
        services.AddScoped<IFederacionesRepository, FederacionesRepository>();
        services.AddScoped<IDatosFederacionRepository, DatosFederacionRepository>();
        services.AddScoped<ICredencialesLegacy, CredencialesLegacyRepository>();
        services.AddScoped<IClubesRepository, ClubesRepository>();
        services.AddScoped<IRankingsRepository, RankingsRepository>();
        services.AddScoped<IEstadisticasJugadorRepository, EstadisticasJugadorRepository>();
        services.AddScoped<FEP.Application.MiPortal.IMiPortalRepository, Datos.Repositorios.MiPortal.MiPortalRepository>();
        services.AddScoped<FEP.Application.MiClub.IMiClubRepository, Datos.Repositorios.MiClub.MiClubRepository>();
        services.AddHttpClient<FEP.Application.MiPortal.IFotosFicha, Datos.Repositorios.MiPortal.FotosFichaHttp>(c => c.Timeout = TimeSpan.FromSeconds(4));
        services.AddScoped<ICompeticionRepository, CompeticionRepository>();
        services.AddScoped<ICalendarioRepository, CalendarioRepository>();
        services.AddScoped<ICuadrosJugadorRepository, CuadrosJugadorRepository>();
        services.AddScoped<IDatosTorneoRepository, DatosTorneoRepository>();
        services.AddScoped<ITorneoCompeticionRepository, TorneoCompeticionRepository>();
        services.AddScoped<IInscritosRepository, InscritosRepository>();
        services.AddScoped<ICuadrosRepository, CuadrosRepository>();
        services.AddScoped<IPartidosJugadorRepository, PartidosJugadorRepository>();
        services.AddScoped<ILigasRepository, LigasRepository>();
        services.AddScoped<IEliminatoriasLigaRepository, EliminatoriasLigaRepository>();
        services.AddScoped<FEP.Application.Licencias.ILicenciasRepository, FEP.Infrastructure.Datos.Repositorios.Licencias.LicenciasRepository>();
        services.AddScoped<FEP.Application.Licencias.IBuscadorLicenciasRepository, FEP.Infrastructure.Datos.Repositorios.Licencias.BuscadorLicenciasRepository>();
        services.AddScoped<FEP.Application.Contenidos.IContenidosRepository, FEP.Infrastructure.Datos.Repositorios.Contenidos.ContenidosRepository>();
        services.AddScoped<FEP.Application.Contenidos.IDocumentosWebRepository, FEP.Infrastructure.Datos.Repositorios.Contenidos.DocumentosWebRepository>();
        services.AddScoped<FEP.Application.Contenidos.INoticiasRepository, FEP.Infrastructure.Datos.Repositorios.Contenidos.NoticiasRepository>();
        services.AddScoped<FEP.Application.Contenidos.IMultimediaRepository, FEP.Infrastructure.Datos.Repositorios.Contenidos.MultimediaRepository>();

        // Contenidos: carpetas de la web antigua (configurables) y saneado del HTML de la gestión.
        services.AddSingleton(configuracion.GetSection("Contenidos").Get<FEP.Application.Contenidos.OpcionesContenidos>() ?? new FEP.Application.Contenidos.OpcionesContenidos());
        services.AddSingleton<FEP.Application.Contenidos.IHtmlSeguro, FEP.Infrastructure.Contenidos.HtmlSeguro>();

        // Gestión (FEP.Gestion): usuarios del SFEP, noticias, carpeta de archivos y banner de la web nueva.
        services.AddScoped<FEP.Application.Gestion.IUsuariosGestionRepository, FEP.Infrastructure.Datos.Repositorios.Gestion.UsuariosGestionRepository>();
        services.AddScoped<FEP.Application.Gestion.INoticiasGestionRepository, FEP.Infrastructure.Datos.Repositorios.Gestion.NoticiasGestionRepository>();
        services.AddSingleton(sp => sp.GetRequiredService<IConfiguration>().GetSection(FEP.Application.Gestion.OpcionesGestionNoticias.Seccion)
            .Get<FEP.Application.Gestion.OpcionesGestionNoticias>() ?? new FEP.Application.Gestion.OpcionesGestionNoticias());
        services.AddSingleton<FEP.Application.Gestion.IArchivosNoticias, FEP.Infrastructure.Contenidos.ArchivosNoticias>();
        services.AddSingleton<FEP.Application.Gestion.IBannerNoticias, FEP.Infrastructure.Contenidos.BannerNoticiasArchivo>();

        // Asistente FEPi: corpus de documentos (en memoria) y cliente de Claude. La clave nunca va en appsettings. Las
        // opciones se leen al resolverlas (no al registrar), así los tests y la configuración final las ven.
        services.AddSingleton(sp => OpcionesAsistente(sp.GetRequiredService<IConfiguration>()));
        services.AddSingleton<FEP.Application.Asistente.ICorpusNormativa>(sp =>
        {
            var carpeta = sp.GetRequiredService<FEP.Application.Asistente.OpcionesAsistente>().CarpetaCorpus;
            return new FEP.Infrastructure.Asistente.CorpusNormativa(Path.IsPathRooted(carpeta) ? carpeta : Path.Combine(AppContext.BaseDirectory, carpeta));
        });
        services.AddSingleton<FEP.Infrastructure.Asistente.ClienteClaude>();
        services.AddScoped<FEP.Application.Asistente.IAsistente, FEP.Infrastructure.Asistente.AsistenteClaude>();

        // «Busco pareja» de menores y correo saliente (relé SMTP de la sección Correo; las credenciales, solo en el servidor).
        services.AddScoped<IBuscoParejaRepository, BuscoParejaRepository>();
        services.AddScoped<ICertificadosRepository, CertificadosRepository>();
        services.AddScoped<IInscripcionesParejasRepository, InscripcionesParejasRepository>();
        services.AddScoped<IAltaInscripcionesRepository, AltaInscripcionesRepository>();
        // Pasarela Redsys de las inscripciones: la clave del comercio, solo en la configuración del servidor. Se lee al resolverla.
        services.AddSingleton(sp => sp.GetRequiredService<IConfiguration>().GetSection(OpcionesPagoInscripcion.Seccion).Get<OpcionesPagoInscripcion>() ?? new OpcionesPagoInscripcion());
        services.AddScoped<IInscripcionesEquiposRepository, InscripcionesEquiposRepository>();
        services.AddScoped<IEquiposIncompletosRepository, EquiposIncompletosRepository>();
        services.AddScoped<IAccesoClubRepository, AccesoClubRepository>();
        services.AddScoped<IExcelCopaRepository, ExcelCopaRepository>();
        services.AddScoped<IPreinscripcionesRepository, PreinscripcionesRepository>();
        services.AddScoped<IInscripcionesEmpresaRepository, InscripcionesEmpresaRepository>();
        services.AddScoped<FEP.Application.Licencias.IAltaLicenciasRepository, FEP.Infrastructure.Datos.Repositorios.Licencias.AltaLicenciasRepository>();
        services.AddSingleton(configuracion.GetSection(FEP.Application.Licencias.OpcionesAltaLicencias.Seccion).Get<FEP.Application.Licencias.OpcionesAltaLicencias>() ?? new FEP.Application.Licencias.OpcionesAltaLicencias());
        services.AddSingleton(configuracion.GetSection(OpcionesInscripcionEmpresas.Seccion).Get<OpcionesInscripcionEmpresas>() ?? new OpcionesInscripcionEmpresas());
        services.AddSingleton(configuracion.GetSection(OpcionesPreinscripcion.Seccion).Get<OpcionesPreinscripcion>() ?? new OpcionesPreinscripcion());
        services.AddSingleton<IDocumentosPreinscripcion, FEP.Infrastructure.Documentos.DocumentosPreinscripcionDisco>();
        services.AddSingleton<FEP.Application.Licencias.IDocumentosLicencias, FEP.Infrastructure.Documentos.DocumentosLicenciasDisco>();
        services.AddScoped<IModificacionEquiposRepository, ModificacionEquiposRepository>();
        services.AddScoped<ICreacionEquiposRepository, ModificacionEquiposRepository>();
        services.AddScoped<IAlineacionesEquiposRepository, AlineacionesEquiposRepository>();
        services.AddScoped<IPuntuaEquiposRepository, PuntuaEquiposRepository>();
        services.AddScoped<IResponsablesEquipoRepository, ResponsablesEquipoRepository>();
        // Pago con tarjeta de la preinscripción y de la cuota de los equipos: misma pasarela que las inscripciones; su notificación, en PagoEquipos.
        services.AddScoped<IPagosEquiposRepository, PagosEquiposRepository>();
        services.AddScoped<ICopaSinPagarRepository, CopaSinPagarRepository>();
        services.AddSingleton(sp => sp.GetRequiredService<IConfiguration>().GetSection(OpcionesPagoEquipos.Seccion).Get<OpcionesPagoEquipos>() ?? new OpcionesPagoEquipos());
        services.AddScoped<FEP.Application.Licencias.ISolicitudClaveRepository, FEP.Infrastructure.Datos.Repositorios.Licencias.SolicitudClaveRepository>();
        services.AddScoped<FEP.Application.Licencias.IConsultaLicenciaRepository, FEP.Infrastructure.Datos.Repositorios.Licencias.ConsultaLicenciaRepository>();
        // Certificados (Certificados.asp): misma pasarela que las inscripciones; su notificación y su aviso, en PagoCertificados.
        services.AddScoped<FEP.Application.Licencias.ICertificadosLicenciaRepository, FEP.Infrastructure.Datos.Repositorios.Licencias.CertificadosLicenciaRepository>();
        services.AddSingleton(sp => sp.GetRequiredService<IConfiguration>().GetSection(FEP.Application.Licencias.OpcionesPagoCertificados.Seccion).Get<FEP.Application.Licencias.OpcionesPagoCertificados>() ?? new FEP.Application.Licencias.OpcionesPagoCertificados());
        services.AddSingleton(sp => sp.GetRequiredService<IConfiguration>().GetSection(FEP.Application.Federacion.OpcionesPortalFederado.Seccion).Get<FEP.Application.Federacion.OpcionesPortalFederado>() ?? new FEP.Application.Federacion.OpcionesPortalFederado());
        services.AddSingleton(sp => sp.GetRequiredService<IConfiguration>().GetSection(FEP.Infrastructure.Correo.OpcionesCorreo.Seccion)
            .Get<FEP.Infrastructure.Correo.OpcionesCorreo>() ?? new FEP.Infrastructure.Correo.OpcionesCorreo());
        services.AddSingleton<IEnvioCorreo, FEP.Infrastructure.Correo.CorreoSmtp>();

        return services;
    }

    private static FEP.Application.Asistente.OpcionesAsistente OpcionesAsistente(IConfiguration configuracion)
    {
        var o = configuracion.GetSection("Asistente").Get<FEP.Application.Asistente.OpcionesAsistente>() ?? new FEP.Application.Asistente.OpcionesAsistente();
        return o.PreguntasPorMinuto < 1 || o.PreguntasPorHora < 1 || o.IteracionesMaximas < 1 || o.MaxTokens < 1
            || !Uri.TryCreate(o.UrlContacto, UriKind.Absolute, out _)
            ? throw new InvalidOperationException("Asistente: los límites deben ser positivos y UrlContacto una URL absoluta.")
            : o;
    }

    /// <summary>Añade la comprobación de la base de datos a los health checks, con un límite de 5 segundos.</summary>
    public static IHealthChecksBuilder AddFepBaseDatos(this IHealthChecksBuilder builder, params string[] etiquetas)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddCheck<BaseDatosHealthCheck>("base-datos", tags: etiquetas, timeout: TimeSpan.FromSeconds(5));
    }
}
