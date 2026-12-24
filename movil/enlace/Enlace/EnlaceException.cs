namespace FactuDesk.Enlace;

/// <summary>Algo que el usuario tiene que saber o hacer. El mensaje se puede enseñar tal cual.</summary>
public class EnlaceException : Exception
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

/// <summary>El móvil tiene facturas que en FactuDesk ya no están. No se le quitan sin preguntar.</summary>
public sealed class FaltanFacturasException : EnlaceException
{
    public FaltanFacturasException()
    {
    }

    public FaltanFacturasException(string mensaje) : base(mensaje)
    {
    }

    public FaltanFacturasException(string mensaje, Exception interna) : base(mensaje, interna)
    {
    }

    public FaltanFacturasException(IReadOnlyList<string> numeros) : base($"En FactuDesk faltan facturas que el móvil tiene: {Lista(numeros)}. Pasa al restaurar una copia antigua. El móvil las conserva, con su PDF, hasta que digas que sigamos.")
    {
    }

    private static string Lista(IReadOnlyList<string> n) => n.Count <= 12 ? string.Join(", ", n) : $"{string.Join(", ", n.Take(12))} y {n.Count - 12} más";
}
