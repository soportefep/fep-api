namespace FEP.Application.Comun;

/// <summary>Error de validación de un dato de entrada: qué campo y por qué (el controlador lo devuelve como 400).</summary>
public sealed record ErrorValidacion(string Campo, string Mensaje);

/// <summary>
/// Resultado de un caso de uso: o un valor, o un error de validación. Evita usar excepciones para algo esperado
/// (un parámetro mal escrito) y obliga al controlador a tratar los dos casos.
/// </summary>
public sealed class Resultado<T>
{
    private Resultado(T? valor, ErrorValidacion? error)
    {
        Valor = valor;
        Error = error;
    }

    public T? Valor { get; }

    public ErrorValidacion? Error { get; }

    public bool EsValido => Error is null;

    public static Resultado<T> Ok(T valor) => new(valor, null);

    public static Resultado<T> Invalido(string campo, string mensaje) => new(default, new ErrorValidacion(campo, mensaje));
}
