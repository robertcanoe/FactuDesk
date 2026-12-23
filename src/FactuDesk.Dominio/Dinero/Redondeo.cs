namespace FactuDesk.Dominio.Dinero;

/// <summary>Reglas de redondeo del dinero. Son las únicas del programa: pantalla, PDF, registro e informes las comparten.</summary>
public static class Redondeo
{
    /// <summary>Dos decimales, medio hacia arriba en valor absoluto. El redondeo por defecto de .NET es el bancario y daría otro resultado.</summary>
    public static decimal DosDecimales(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);

    /// <summary>Cuatro decimales, para precios unitarios y cantidades.</summary>
    public static decimal CuatroDecimales(decimal valor) => Math.Round(valor, 4, MidpointRounding.AwayFromZero);
}
