using FactuDesk.Dominio.Facturas;

namespace FactuDesk.Fiscal.Verifactu;

/// <summary>Dirección de cotejo que va en el QR («Detalle de las especificaciones técnicas del código QR», versión 0.5.0).</summary>
public static class UrlQr
{
    public static string Componer(EntornoAeat entorno, string nifEmisor, string numSerie, DateOnly fecha, decimal importeTotal) =>
        $"{DireccionesAeat.Cotejo(entorno)}?nif={Uri.EscapeDataString(nifEmisor)}&numserie={Uri.EscapeDataString(numSerie)}"
        + $"&fecha={RegistroXml.Fecha(fecha)}&importe={RegistroXml.Importe(importeTotal)}";

    internal static string De(EntornoAeat entorno, Factura f, string nifEmisor) => Componer(entorno, nifEmisor, f.NumSerie!, f.FechaExpedicion!.Value, f.TotalFactura);
}
