using System.Globalization;
using System.Text;
using QRCoder;

namespace FactuDesk.Infraestructura.Pdf;

/// <summary>
/// QR dibujado como vector: se imprime nítido a cualquier resolución. Nivel M de corrección, como exige la AEAT. El margen blanco lo pone
/// quien lo coloca en la página.
/// </summary>
internal static class CodigoQr
{
    public static string Svg(string texto)
    {
        using var generador = new QRCodeGenerator();
        using var datos = generador.CreateQrCode(texto, QRCodeGenerator.ECCLevel.M, forceUtf8: false);
        var m = datos.ModuleMatrix;
        const int margen = 4; // QRCoder añade cuatro módulos en blanco por lado
        var lado = m.Count - (2 * margen);
        var trazo = new StringBuilder();
        for (var y = 0; y < lado; y++)
        {
            for (var x = 0; x < lado; x++)
            {
                if (!m[y + margen][x + margen]) continue;
                var ancho = 1;
                while (x + ancho < lado && m[y + margen][x + ancho + margen]) ancho++;
                trazo.Append(CultureInfo.InvariantCulture, $"M{x} {y}h{ancho}v1h-{ancho}z");
                x += ancho;
            }
        }

        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {lado} {lado}\" shape-rendering=\"crispEdges\"><path fill=\"#000000\" d=\"{trazo}\"/></svg>";
    }
}
