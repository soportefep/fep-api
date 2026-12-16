using System.Net;
using System.Net.Sockets;
using System.Text;
using FEP.Application.Comun;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Infrastructure.Tests.Correo;

/// <summary>El envío por SMTP contra un servidor de mentira en esta máquina: nada sale fuera.</summary>
public sealed class CorreoSmtpTests
{
    /// <summary>Atiende un correo y devuelve lo que ha llegado.</summary>
    private static async Task<string> RecibirAsync(TcpListener servidor, CancellationToken ct)
    {
        using var cliente = await servidor.AcceptTcpClientAsync(ct);
        await using var red = cliente.GetStream();
        using var lee = new StreamReader(red, Encoding.UTF8);
        await using var escribe = new StreamWriter(red, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\r\n" };
        var todo = new StringBuilder();
        var datos = false;
        await escribe.WriteLineAsync("220 prueba");
        while (await lee.ReadLineAsync(ct) is { } linea)
        {
            todo.AppendLine(linea);
            if (datos)
            {
                if (linea == ".")
                {
                    await escribe.WriteLineAsync("250 guardado");
                    return todo.ToString();
                }
            }
            else if (linea == "DATA")
            {
                datos = true;
                await escribe.WriteLineAsync("354 adelante");
            }
            else
            {
                await escribe.WriteLineAsync("250 ok");
            }
        }

        return todo.ToString();
    }

    [Fact]
    public async Task El_adjunto_llega_con_el_correo_al_destinatario_y_a_la_copia()
    {
        using var servidor = new TcpListener(IPAddress.Loopback, 0);
        servidor.Start();
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:FEP"] = "Server=no-se-usa",
            ["Correo:Servidor"] = "127.0.0.1",
            ["Correo:Puerto"] = ((IPEndPoint)servidor.LocalEndpoint).Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Correo:Ssl"] = "false",
            ["Correo:Remitente"] = "web@ejemplo.invalid",
        }).Build();
        await using var servicios = new ServiceCollection().AddLogging().AddSingleton<IConfiguration>(configuracion).AddFepInfrastructure(configuracion).BuildServiceProvider();
        await using var ambito = servicios.CreateAsyncScope();
        var correo = ambito.ServiceProvider.GetRequiredService<IEnvioCorreo>();
        var pdf = Encoding.ASCII.GetBytes("%PDF-1.7 prueba");
        using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var recibido = RecibirAsync(servidor, limite.Token);

        var enviado = await correo.EnviarAsync(new CorreoSaliente("ana@ejemplo.invalid", null, "Preinscripción", "Hola", "competicion@ejemplo.invalid",
            new AdjuntoCorreo("900-autorizacion.pdf", pdf, "application/pdf")), limite.Token);

        Assert.True(enviado);
        var texto = await recibido;
        Assert.Contains("RCPT TO:<ana@ejemplo.invalid>", texto, StringComparison.Ordinal);
        Assert.Contains("RCPT TO:<competicion@ejemplo.invalid>", texto, StringComparison.Ordinal);
        Assert.Contains("900-autorizacion.pdf", texto, StringComparison.Ordinal);
        Assert.Contains("application/pdf", texto, StringComparison.Ordinal);
        Assert.Contains(Convert.ToBase64String(pdf), texto, StringComparison.Ordinal);
    }
}
