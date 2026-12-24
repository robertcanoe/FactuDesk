namespace FactuDesk.Enlace;

/// <summary>Algo que el usuario tiene que saber o hacer. El mensaje se puede enseñar tal cual.</summary>
public sealed class EnlaceException : Exception
{
    public EnlaceException()
    {
    }

    public EnlaceException(string mensaje) : base(mensaje)
    {
    }

    public EnlaceException(string mensaje, Exception interna) : base(mensaje, interna)
    {
    }
}
