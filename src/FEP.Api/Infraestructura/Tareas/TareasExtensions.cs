using FEP.Application.Competicion;

namespace FEP.Api.Infraestructura.Tareas;

/// <summary>
/// Tareas que la API hace sola, sin que nadie llame. Por ahora, cancelar los equipos que al cierre de la inscripción no llegan
/// al mínimo de jugadores/as (<see cref="CancelacionEquiposIncompletos"/>). Se apaga con <c>Tareas:CancelarEquiposIncompletos =
/// false</c>; en las pruebas (entorno «Testing») nunca arranca.
/// </summary>
internal static class TareasExtensions
{
    public static IServiceCollection AddFepTareas(this IServiceCollection services, IConfiguration configuracion, IHostEnvironment entorno)
    {
        if (!entorno.IsEnvironment("Testing") && configuracion.GetValue("Tareas:CancelarEquiposIncompletos", true))
        {
            services.AddHostedService<TareaCancelacionEquipos>();
        }

        return services;
    }
}

/// <summary>Cada 15 minutos (el primero, al minuto de arrancar) cancela los equipos incompletos de los torneos recién cerrados.</summary>
internal sealed partial class TareaCancelacionEquipos(IServiceScopeFactory ambitos, ILogger<TareaCancelacionEquipos> log) : BackgroundService
{
    internal static readonly TimeSpan Espera = TimeSpan.FromMinutes(1);
    internal static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(Espera, stoppingToken).ConfigureAwait(false);
            using var temporizador = new PeriodicTimer(Intervalo);
            do
            {
                await PasadaAsync(stoppingToken).ConfigureAwait(false);
            }
            while (await temporizador.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // La API se está parando.
        }
    }

    private async Task PasadaAsync(CancellationToken ct)
    {
        try
        {
            var ambito = ambitos.CreateAsyncScope();
            await using (ambito.ConfigureAwait(false))
            {
                var cancelados = await ambito.ServiceProvider.GetRequiredService<CancelacionEquiposIncompletos>()
                    .EjecutarAsync(ct).ConfigureAwait(false);
                if (cancelados.Count > 0)
                {
                    Cancelados(log, cancelados.Count, string.Join(", ", cancelados));
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            Fallo(log, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Equipos cancelados por no llegar al mínimo al cierre: {Numero} ({Ids})")]
    private static partial void Cancelados(ILogger logger, int numero, string ids);

    [LoggerMessage(Level = LogLevel.Error, Message = "No se han podido revisar los equipos incompletos de los torneos cerrados")]
    private static partial void Fallo(ILogger logger, Exception ex);
}
