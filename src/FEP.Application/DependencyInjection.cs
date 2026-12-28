using FEP.Application.Clubes;
using FEP.Application.Competicion;
using FEP.Application.Federacion;
using FEP.Application.Formacion;
using FEP.Application.Integraciones;
using FEP.Application.Rankings;
using FEP.Application.Territorios;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Application;

/// <summary>Registro de los servicios de la capa de aplicación.</summary>
public static class DependencyInjection
{
    /// <summary>Registra los casos de uso de todos los módulos.</summary>
    public static IServiceCollection AddFepApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Formación
        services.AddScoped<ObtenerConvocatoriasAbiertas>();

        // Territorios y federaciones
        services.AddScoped<ConsultarTerritorios>();
        services.AddScoped<ConsultarFederaciones>();
        services.AddScoped<ConsultarDatosFederacion>();

        // Clubes
        services.AddScoped<ConsultarClubes>();

        // Rankings
        services.AddScoped<ConsultarRankings>();
        services.AddScoped<ConsultarEstadisticasJugador>();

        // Licencias (buscador público)
        services.AddScoped<FEP.Application.Licencias.BuscarLicencias>();

        // Competición
        services.AddScoped<ConsultarTorneos>();
        services.AddScoped<ConsultarFichaTorneo>();
        services.AddScoped<ConsultarCompeticionTorneo>();
        services.AddScoped<ConsultarCalendario>();
        services.AddScoped<BuscoPareja>();
        services.AddScoped<CertificadoParticipacion>();
        services.AddScoped<AutorizacionesInscripcion>();
        services.AddScoped<ResponsablesEquipo>();
        services.AddScoped<EliminacionInscripcion>();
        services.AddSingleton<IntentosCodigoInscripcion>();
        services.AddScoped<EliminacionEquipo>();
        services.AddScoped<CancelacionEquiposIncompletos>();
        services.AddSingleton<IntentosCodigoEquipo>();
        services.AddScoped<ModificacionEquipo>();
        services.AddScoped<AlineacionesEquipo>();
        services.AddScoped<PuntuaEquipo>();
        services.AddScoped<EmailCapitan>();
        services.AddSingleton<IntentosCodigoAlineacion>();
        services.AddScoped<AccesoClub>();
        services.AddScoped<CreacionEquipo>();
        services.AddScoped<PreinscripcionClub>();
        services.AddScoped<FEP.Application.Licencias.AltaLicencias>();
        services.AddScoped<PagoEquipos>();
        services.AddScoped<AccesoPagoCopa>();
        services.AddScoped<EliminacionCopaSinPagar>();
        services.AddScoped<TransferenciaEquipos>();
        services.AddScoped<ExcelCopa>();
        services.AddScoped<AltaInscripcionPareja>();
        services.AddScoped<InscripcionInclusiva>();
        services.AddSingleton<IntentosClaveClub>();
        services.AddScoped<FEP.Application.Licencias.SolicitudClave>();
        services.AddScoped<FEP.Application.Licencias.ConsultaLicencia>();
        services.AddScoped<FEP.Application.Licencias.SolicitudCertificado>();
        services.AddSingleton<FEP.Application.Licencias.LimiteEnviosClave>();
        services.AddSingleton<IntentosClave>();

        // Mi Portal
        services.AddScoped<FEP.Application.MiPortal.InicioSesion>();
        services.AddSingleton<FEP.Application.MiPortal.IntentosSesion>();
        services.AddScoped<FEP.Application.MiClub.InicioSesionClub>();
        services.AddSingleton<FEP.Application.MiClub.IntentosSesionClub>();
        services.AddScoped<FEP.Application.MiClub.MiClub>();
        services.AddScoped<FEP.Application.MiPortal.MiPortal>();

        // Federación: Portal de atención al federado/a
        services.AddScoped<FEP.Application.Federacion.ConsultaFederado>();
        services.AddSingleton<FEP.Application.Federacion.LimiteConsultasFederado>();

        // Fachada Legacy (API antigua)
        services.AddScoped<TerritoriosLegacy>();
        services.AddScoped<ClubesLegacy>();
        services.AddScoped<RankingsLegacy>();
        services.AddScoped<CompeticionLegacy>();
        services.AddScoped<CuadrosJugadorLegacy>();
        services.AddScoped<DatosTorneoLegacy>();
        services.AddScoped<InscritosLegacy>();
        services.AddScoped<CuadroLegacy>();
        services.AddScoped<ProximosPartidosLegacy>();
        services.AddScoped<LigasLegacy>();
        services.AddScoped<EliminatoriasLigaLegacy>();
        services.AddScoped<LicenciasLegacy>();
        services.AddScoped<ContenidosLegacy>();
        services.AddScoped<FEP.Application.Contenidos.ConsultarContenidos>();
        services.AddScoped<FEP.Application.Contenidos.ConsultarDocumentosWeb>();
        services.AddScoped<FEP.Application.Contenidos.ConsultarNoticias>();
        services.AddScoped<FEP.Application.Contenidos.ConsultarMultimedia>();
        services.AddSingleton<FEP.Application.Licencias.INivelJuego, FEP.Application.Licencias.SinNivelJuego>();

        // Asistente FEPi
        services.AddSingleton<FEP.Application.Asistente.PresupuestoAsistente>();
        services.AddScoped<FEP.Application.Asistente.HerramientasAsistente>();

        // Gestión (FEP.Gestion): sesión provisional con usuario del SFEP + código por correo, y noticias
        services.AddSingleton<FEP.Application.Gestion.RetosGestion>();
        services.AddScoped<FEP.Application.Gestion.SesionGestion>();
        services.AddScoped<FEP.Application.Gestion.NoticiasGestion>();

        return services;
    }
}
