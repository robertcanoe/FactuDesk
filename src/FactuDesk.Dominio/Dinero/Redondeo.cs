namespace FactuDesk.Dominio.Dinero;

/// <summary>Reglas de redondeo del dinero. Son las únicas del programa: pantalla, PDF, registro e informes las comparten.</summary>
public static class Redondeo
{
    /// <summary>Dos decimales, medio hacia arriba en valor absoluto. El redondeo por defecto de .NET es el bancario y daría otro resultado.</summary>
    public static decimal DosDecimales(decimal valor) => A(valor, 2);

    /// <summary>Cuatro decimales, para precios unitarios y cantidades.</summary>
    public static decimal CuatroDecimales(decimal valor) => A(valor, 4);

    public static decimal A(decimal valor, int decimales) => Math.Round(valor, decimales, MidpointRounding.AwayFromZero);
}
