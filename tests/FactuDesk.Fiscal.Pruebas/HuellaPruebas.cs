using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace FactuDesk.Fiscal.Verifactu.Pruebas;

public partial class HuellaPruebas
{
    /// <summary>Los tres ejemplos que publica la AEAT. Si uno falla, no se puede emitir nada.</summary>
    [Fact]
    public void Reproduce_los_tres_vectores_oficiales()
    {
        var primera = Huella.DeAlta("89890001K", "12345678/G33", "01-01-2024", "F1", "12.35", "123.45", null, "2024-01-01T19:20:30+01:00");
        Assert.Equal("3C464DAF61ACB827C65FDA19F352A4E3BDC2C640E9E9FC4CC058073F38F12F60", primera);
        var segunda = Huella.DeAlta("89890001K", "12345679/G34", "01-01-2024", "F1", "12.35", "123.45", primera, "2024-01-01T19:20:35+01:00");
        Assert.Equal("F7B94CFD8924EDFF273501B01EE5153E4CE8F259766F88CF6ACB8935802A2B97", segunda);
        Assert.Equal("177547C0D57AC74748561D054A9CEC14B4C4EA23D1BEFD6F2E69E3A388F90C68", Huella.DeAnulacion("89890001K", "12345679/G34", "01-01-2024", segunda, "2024-01-01T19:20:40+01:00"));
    }

    [Fact]
    public void Los_espacios_alrededor_no_cuentan() => Assert.Equal(
        Huella.DeAlta("89890001K", "1", "01-01-2024", "F1", "1.00", "2.00", null, "2024-01-01T19:20:30+01:00"),
        Huella.DeAlta(" 89890001K ", " 1", "01-01-2024", "F1", "1.00", "2.00 ", "", "2024-01-01T19:20:30+01:00"));

    [Fact]
    public void Los_esquemas_son_los_oficiales_byte_a_byte()
    {
        var carpeta = Path.Combine(Raiz(), "recursos", "aeat");
        var fuentes = File.ReadAllText(Path.Combine(carpeta, "FUENTES.md"));
        var filas = FilaDeFuentes().Matches(fuentes);
        Assert.Equal(9, filas.Count);
        foreach (Match f in filas)
            Assert.Equal(f.Groups[2].Value, Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(carpeta, f.Groups[1].Value)))));
    }

    internal static string Raiz()
    {
        var raiz = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(raiz, "FactuDesk.slnx"))) raiz = Path.GetDirectoryName(raiz)!;
        return raiz;
    }

    [GeneratedRegex(@"\[`([\w.]+)`\].*`([0-9a-f]{64})`")]
    private static partial Regex FilaDeFuentes();
}
