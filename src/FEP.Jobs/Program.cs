using FEP.Application;
using FEP.Infrastructure;
using Microsoft.Extensions.Hosting;

// Servicio de tareas programadas. Cada tarea será un BackgroundService que llama a un caso de uso.
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddFepApplication();
builder.Services.AddFepInfrastructure(builder.Configuration);

builder.Build().Run();
