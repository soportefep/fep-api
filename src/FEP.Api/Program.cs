// Punto de entrada de la API. Por ahora solo arranca; el esqueleto (errores, OpenAPI, salud) llega en el paso 5.
var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

app.Run();
