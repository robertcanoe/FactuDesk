namespace FactuDesk.Dominio;

/// <summary>Un dato que hay que corregir: qué campo y cómo se le explica a una persona.</summary>
public sealed record ErrorDato(string Campo, string Mensaje);

/// <summary>Una regla del negocio impide la operación. El mensaje se puede enseñar tal cual.</summary>
public sealed class ReglaNegocioException : Exception
{
    public ReglaNegocioException(string mensaje) : base(mensaje) => Errores = [];

    public ReglaNegocioException(IReadOnlyList<ErrorDato> errores)
        : base(string.Join(Environment.NewLine, errores.Select(e => e.Mensaje))) => Errores = errores;

    public ReglaNegocioException() => Errores = [];

    public ReglaNegocioException(string mensaje, Exception interna) : base(mensaje, interna) => Errores = [];

    public IReadOnlyList<ErrorDato> Errores { get; }

    public static void SiHay(IReadOnlyList<ErrorDato> errores)
    {
        if (errores.Count > 0) throw new ReglaNegocioException(errores);
    }
}
