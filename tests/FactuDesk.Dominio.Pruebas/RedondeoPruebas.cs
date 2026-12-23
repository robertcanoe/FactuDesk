using FactuDesk.Dominio.Dinero;

namespace FactuDesk.Dominio.Pruebas;

public class RedondeoPruebas
{
    [Theory]
    [InlineData("2.205", "2.21")]
    [InlineData("-2.205", "-2.21")]
    [InlineData("2.2049", "2.20")]
    [InlineData("89.0625", "89.06")]
    [InlineData("0.005", "0.01")]
    public void El_medio_centimo_sube_en_valor_absoluto(string entrada, string esperado) =>
        Assert.Equal(decimal.Parse(esperado, System.Globalization.CultureInfo.InvariantCulture),
            Redondeo.DosDecimales(decimal.Parse(entrada, System.Globalization.CultureInfo.InvariantCulture)));
}
