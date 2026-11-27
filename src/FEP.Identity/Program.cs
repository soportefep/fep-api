// Servidor de identidad de la FEP. Por ahora solo arranca; OpenIddict, cuentas y 2FA llegan en el paso 15.
var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

app.Run();
