using FEP.Application.Comun;

namespace FEP.Application.Asistente;

/// <summary>
/// Red de seguridad del gasto: cuenta los tokens consumidos en el día (hora de Madrid) y, si se supera
/// <see cref="OpcionesAsistente.TokensDiarios"/>, el asistente deja de llamar al modelo hasta medianoche y el chat
/// ofrece el formulario de contacto. En memoria: con varias instancias de la API, cada una cuenta lo suyo.
/// </summary>
public sealed class PresupuestoAsistente(OpcionesAsistente opciones, IReloj reloj)
{
    private readonly Lock cerrojo = new();
    private DateOnly dia;
    private long consumidos;

    /// <summary><c>true</c> si aún queda presupuesto hoy.</summary>
    public bool HayPresupuesto()
    {
        if (opciones.TokensDiarios <= 0)
        {
            return true;
        }

        lock (cerrojo)
        {
            Renovar();
            return consumidos < opciones.TokensDiarios;
        }
    }

    /// <summary>Suma los tokens de una llamada al modelo.</summary>
    public void Registrar(long tokens)
    {
        lock (cerrojo)
        {
            Renovar();
            consumidos += Math.Max(0, tokens);
        }
    }

    /// <summary>Tokens consumidos hoy.</summary>
    public long ConsumidosHoy
    {
        get
        {
            lock (cerrojo)
            {
                Renovar();
                return consumidos;
            }
        }
    }

    private void Renovar()
    {
        var hoy = reloj.HoyMadrid;
        if (hoy != dia)
        {
            dia = hoy;
            consumidos = 0;
        }
    }
}
