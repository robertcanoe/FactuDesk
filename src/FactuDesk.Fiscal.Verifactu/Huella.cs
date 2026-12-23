using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace FactuDesk.Fiscal.Verifactu;

/// <summary>
/// Huella SHA-256 de los registros, según «Algoritmo de cálculo de codificación de la huella o hash» de la AEAT, versión 0.1.2.
/// Los valores son los textos que aparecen en el XML, sin espacios alrededor.
/// </summary>
public static class Huella
{
    public static string DeAlta(string nifEmisor, string numSerie, string fechaExpedicion, string tipoFactura, string cuotaTotal, string importeTotal, string? huellaAnterior, string fechaHoraHuso) =>
        Resumir(("IDEmisorFactura", nifEmisor), ("NumSerieFactura", numSerie), ("FechaExpedicionFactura", fechaExpedicion), ("TipoFactura", tipoFactura), ("CuotaTotal", cuotaTotal),
            ("ImporteTotal", importeTotal), ("Huella", huellaAnterior), ("FechaHoraHusoGenRegistro", fechaHoraHuso));

    public static string DeAnulacion(string nifEmisor, string numSerie, string fechaExpedicion, string? huellaAnterior, string fechaHoraHuso) =>
        Resumir(("IDEmisorFacturaAnulada", nifEmisor), ("NumSerieFacturaAnulada", numSerie), ("FechaExpedicionFacturaAnulada", fechaExpedicion), ("Huella", huellaAnterior),
            ("FechaHoraHusoGenRegistro", fechaHoraHuso));

    /// <summary>La vuelve a calcular a partir de un registro ya generado.</summary>
    internal static string DeRegistro(XElement registro)
    {
        var id = registro.Element(Espacios.Informacion + "IDFactura")!;
        string De(XElement padre, string nombre) => padre.Element(Espacios.Informacion + nombre)?.Value ?? "";
        var anterior = registro.Element(Espacios.Informacion + "Encadenamiento")?.Element(Espacios.Informacion + "RegistroAnterior") is { } r ? De(r, "Huella") : null;
        return registro.Name.LocalName == "RegistroAnulacion"
            ? DeAnulacion(De(id, "IDEmisorFacturaAnulada"), De(id, "NumSerieFacturaAnulada"), De(id, "FechaExpedicionFacturaAnulada"), anterior, De(registro, "FechaHoraHusoGenRegistro"))
            : DeAlta(De(id, "IDEmisorFactura"), De(id, "NumSerieFactura"), De(id, "FechaExpedicionFactura"), De(registro, "TipoFactura"), De(registro, "CuotaTotal"), De(registro, "ImporteTotal"), anterior,
                De(registro, "FechaHoraHusoGenRegistro"));
    }

    private static string Resumir(params ReadOnlySpan<(string Campo, string? Valor)> campos)
    {
        var texto = new StringBuilder();
        foreach (var (campo, valor) in campos)
        {
            if (texto.Length > 0) texto.Append('&');
            texto.Append(campo).Append('=').Append(valor?.Trim());
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto.ToString())));
    }
}
