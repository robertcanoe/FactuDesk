using System.Globalization;

namespace FactuDesk.Dominio.Impuestos;

public static class Porcentaje
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    /// <summary>«21 %», «5,2 %». Con espacio duro, para que no se parta de línea.</summary>
    public static string Texto(decimal valor) => valor.ToString("0.##", Es) + "\u00A0%";
}
