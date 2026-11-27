using Microsoft.Extensions.Hosting;

// Servicio de tareas programadas. Cada tarea será un BackgroundService que llama a un caso de uso.
var builder = Host.CreateApplicationBuilder(args);

builder.Build().Run();
