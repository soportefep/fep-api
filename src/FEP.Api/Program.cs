using FEP.Api.Infraestructura.Salud;
using FEP.Api.Seguridad;
using FEP.Application;
using FEP.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// ── Servicios ──────────────────────────────────────────────────────────────
builder.Services.AddControllers();

// Errores en formato estándar ProblemDetails (application/problem+json), sin detalles internos.
builder.Services.AddProblemDetails();

// Documento OpenAPI (/openapi/v1.json) con la descripción de todos los endpoints.
builder.Services.AddOpenApi();

builder.Services.AddFepApplication();
builder.Services.AddFepInfrastructure(builder.Configuration);
builder.Services.AddFepSeguridad();
builder.Services.AddFepSalud();

var app = builder.Build();

// ── Canalización HTTP (el orden importa) ───────────────────────────────────
// Cualquier excepción no controlada se convierte en un 500 ProblemDetails, sin traza de pila.
app.UseExceptionHandler();
// Los códigos de error sin cuerpo (404, 405…) también responden con ProblemDetails.
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    // HSTS: el navegador solo usará HTTPS con este dominio.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapFepSalud();

app.Run();

/// <summary>Punto de entrada. Parcial y público para que los tests arranquen la API en memoria.</summary>
public partial class Program;
