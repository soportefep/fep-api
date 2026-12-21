using FEP.Api.Infraestructura.Cabeceras;
using FEP.Api.Infraestructura.Cache;
using FEP.Api.Infraestructura.Cors;
using FEP.Api.Infraestructura.Documentacion;
using FEP.Api.Infraestructura.Errores;
using FEP.Api.Infraestructura.Limites;
using FEP.Api.Infraestructura.Proxies;
using FEP.Api.Infraestructura.Salud;
using FEP.Api.Infraestructura.Tareas;
using FEP.Api.Seguridad;
using FEP.Application;
using FEP.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// ── Servidor ───────────────────────────────────────────────────────────────
builder.WebHost.ConfigureKestrel(kestrel =>
{
    // Sin cabecera «Server: Kestrel»: no se anuncia la tecnología del servidor.
    kestrel.AddServerHeader = false;
    // Tamaño máximo del cuerpo de las peticiones (Limites:TamanoMaximoPeticionBytes; 1 MB por defecto).
    kestrel.Limits.MaxRequestBodySize =
        builder.Configuration.GetValue<long?>($"{LimitesOptions.Seccion}:{nameof(LimitesOptions.TamanoMaximoPeticionBytes)}")
        ?? new LimitesOptions().TamanoMaximoPeticionBytes;
});

// Fuera de desarrollo, logs estructurados en JSON (un objeto por línea, con hora UTC): se pueden filtrar y buscar.
if (!builder.Environment.IsDevelopment())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddJsonConsole(o =>
    {
        o.IncludeScopes = true;
        o.UseUtcTimestamp = true;
        o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ ";
    });
}

// ── Servicios ──────────────────────────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddFepErrores();
builder.Services.AddFepDocumentacion();

builder.Services.AddFepApplication();
builder.Services.AddFepInfrastructure(builder.Configuration);
builder.Services.AddFepSeguridad(builder.Configuration);
builder.Services.AddFepCors(builder.Configuration);
builder.Services.AddFepLimites(builder.Configuration);
builder.Services.AddFepProxies(builder.Configuration);
builder.Services.AddFepCache();
builder.Services.AddFepSalud();
builder.Services.AddFepTareas(builder.Configuration, builder.Environment);

var app = builder.Build();

// ── Canalización HTTP (el orden importa) ───────────────────────────────────
// Antes que nada: la IP real del visitante cuando llama un servidor propio (límites por IP, registros).
app.UseForwardedHeaders();
// Cualquier excepción no controlada se convierte en un 500 ProblemDetails, sin traza de pila.
app.UseExceptionHandler();
// Los códigos de error sin cuerpo (401, 404, 405…) también responden con ProblemDetails.
app.UseStatusCodePages();

if (!app.Environment.IsDevelopment())
{
    // HSTS: el navegador solo usará HTTPS con este dominio.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseFepCabecerasSeguridad();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseOutputCache();

app.MapControllers();
app.MapFepSalud();
app.MapFepDocumentacion();

app.Run();

/// <summary>Punto de entrada. Parcial y público para que los tests arranquen la API en memoria.</summary>
public partial class Program;
