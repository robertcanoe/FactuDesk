using ClosedXML.Excel;
using ClosedXML.Graphics;

namespace FactuDesk.Infraestructura.Excel;

/// <summary>
/// Crea y abre libros de Excel sin tocar las fuentes de Windows. Para medir el ancho de las columnas, la biblioteca las lee todas: son cientos, y
/// la primera vez se esperaban muchos segundos. Lleva dentro una que mide igual que la de Excel, y con esa basta.
/// </summary>
internal static class HojaDeCalculo
{
    private static readonly LoadOptions Opciones = new()
    {
        GraphicEngine = DefaultGraphicEngine.CreateOnlyWithFonts(typeof(XLWorkbook).Assembly.GetManifestResourceStream("ClosedXML.Graphics.Fonts.CarlitoBare-Regular.ttf")!),
    };

    public static XLWorkbook Nueva() => new(Opciones);

    public static XLWorkbook Abrir(string ruta) => new(ruta, Opciones);

    public static XLWorkbook Abrir(byte[] contenido) => new(new MemoryStream(contenido), Opciones);
}
