using System.ComponentModel;
using System.Drawing.Printing;
using System.Runtime.Versioning;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Infraestructura.Pdf;

namespace FactuDesk.Infraestructura.Sistema;

/// <summary>
/// Imprime el PDF guardado, a escala 100 % y como vector. No depende de que haya un lector de PDF instalado ni abre ventanas.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ImpresoraWindows : IImpresora
{
    private const float CentesimasPorPulgada = 100;

    /// <summary>Para las pruebas: «Microsoft Print to PDF» pide un nombre de archivo si no se le da.</summary>
    internal string? ImprimirEnArchivo { get; init; }

    public IReadOnlyList<string> Disponibles()
    {
        try
        {
            return [.. PrinterSettings.InstalledPrinters.Cast<string>().Order(StringComparer.CurrentCultureIgnoreCase)];
        }
        catch (Win32Exception)
        {
            return []; // El servicio de impresión de Windows está parado
        }
    }

    public string? Predeterminada()
    {
        try
        {
            var ajustes = new PrinterSettings();
            return ajustes.IsValid ? ajustes.PrinterName : null;
        }
        catch (Win32Exception)
        {
            return null;
        }
    }

    public void Imprimir(byte[] pdf, string trabajo, string? impresora, int ejemplares = 1)
    {
        using var abierto = new PdfAbierto(pdf);
        using var documento = new PrintDocument { DocumentName = trabajo, PrintController = new StandardPrintController(), OriginAtMargins = false };
        if (!string.IsNullOrEmpty(impresora)) documento.PrinterSettings.PrinterName = impresora;
        try
        {
            if (!documento.PrinterSettings.IsValid) throw new ImpresionException(string.IsNullOrEmpty(impresora) ? "No hay ninguna impresora instalada en este ordenador." : $"No encontramos la impresora «{impresora}». Comprueba que está encendida o elige otra.");
            if (ImprimirEnArchivo is not null)
            {
                documento.PrinterSettings.PrintToFile = true;
                documento.PrinterSettings.PrintFileName = ImprimirEnArchivo;
            }

            documento.PrinterSettings.Copies = (short)Math.Clamp(ejemplares, 1, Math.Max(1, documento.PrinterSettings.MaximumCopies));
            if (documento.PrinterSettings.PaperSizes.Cast<PaperSize>().FirstOrDefault(p => p.Kind == PaperKind.A4) is { } a4) documento.DefaultPageSettings.PaperSize = a4;
            documento.DefaultPageSettings.Landscape = false;
            documento.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
            var pagina = 0;
            documento.PrintPage += (_, e) =>
            {
                Dibujar(abierto, pagina, e);
                e.HasMorePages = ++pagina < abierto.Paginas;
            };
            documento.Print();
        }
        catch (Exception e) when (e is Win32Exception or InvalidPrinterException)
        {
            throw new ImpresionException("La impresora no ha aceptado el trabajo. Comprueba que está encendida y tiene papel.", e);
        }
    }

    private static void Dibujar(PdfAbierto pdf, int pagina, PrintPageEventArgs e)
    {
        var (ancho, alto) = pdf.Medida(pagina);
        float x = e.Graphics!.DpiX, y = e.Graphics.DpiY;
        // El origen de la impresora es la esquina de la zona imprimible, no la del papel: se descuenta su margen para que todo quede en su sitio.
        int izquierda = (int)Math.Round(-e.PageSettings.HardMarginX / CentesimasPorPulgada * x), arriba = (int)Math.Round(-e.PageSettings.HardMarginY / CentesimasPorPulgada * y);
        var contexto = e.Graphics.GetHdc();
        try
        {
            pdf.DibujarEnImpresora(pagina, contexto, izquierda, arriba, (int)Math.Round(ancho / PdfAbierto.PuntosPorPulgada * x), (int)Math.Round(alto / PdfAbierto.PuntosPorPulgada * y));
        }
        finally
        {
            e.Graphics.ReleaseHdc(contexto);
        }
    }
}
