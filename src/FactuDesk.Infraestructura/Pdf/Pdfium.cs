using System.Runtime.InteropServices;

// Las bibliotecas nativas se buscan junto al programa y en las carpetas de Windows, nunca en la carpeta actual.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]

namespace FactuDesk.Infraestructura.Pdf;

/// <summary>Una página dibujada: cuatro bytes por punto, en orden azul, verde, rojo y alfa.</summary>
public sealed record PaginaDibujada(int Ancho, int Alto, byte[] Bgra);

/// <summary>El archivo no es un PDF válido o está dañado.</summary>
public sealed class PdfDanadoException : Exception
{
    public PdfDanadoException() : base("El PDF está dañado y no se puede abrir.")
    {
    }

    public PdfDanadoException(string mensaje) : base(mensaje)
    {
    }

    public PdfDanadoException(string mensaje, Exception interna) : base(mensaje, interna)
    {
    }
}

/// <summary>
/// Abre un PDF para verlo o imprimirlo con PDFium, el motor de Chrome, sin depender de que haya un lector instalado. PDFium no admite varios
/// hilos a la vez: todas las llamadas pasan por el mismo turno.
/// </summary>
public sealed class PdfAbierto : IDisposable
{
    internal const float PuntosPorPulgada = 72;
    private static readonly Lock Turno = new();
    private static bool _iniciado;
    private readonly GCHandle _contenido;
    private nint _documento;

    public PdfAbierto(byte[] contenido)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        _contenido = GCHandle.Alloc(contenido, GCHandleType.Pinned); // PDFium lee del original mientras esté abierto
        lock (Turno)
        {
            if (!_iniciado)
            {
                Nativo.FPDF_InitLibrary();
                _iniciado = true;
            }

            _documento = Nativo.FPDF_LoadMemDocument(_contenido.AddrOfPinnedObject(), contenido.Length, null);
            if (_documento != 0) Paginas = Nativo.FPDF_GetPageCount(_documento);
        }

        if (_documento != 0) return;
        _contenido.Free();
        throw new PdfDanadoException();
    }

    public int Paginas { get; }

    /// <summary>Ancho y alto en puntos de PDF: 72 por pulgada.</summary>
    public (float Ancho, float Alto) Medida(int pagina) => ConPagina(pagina, p => (Nativo.FPDF_GetPageWidthF(p), Nativo.FPDF_GetPageHeightF(p)));

    /// <param name="ppp">Puntos por pulgada: unos 100 para ver en pantalla, 300 para imprimir.</param>
    public PaginaDibujada Dibujar(int pagina, float ppp) => ConPagina(pagina, p =>
    {
        int ancho = (int)Math.Round(Nativo.FPDF_GetPageWidthF(p) * ppp / PuntosPorPulgada), alto = (int)Math.Round(Nativo.FPDF_GetPageHeightF(p) * ppp / PuntosPorPulgada);
        if (ancho is < 1 or > 20_000 || alto is < 1 or > 20_000) throw new PdfDanadoException("La página tiene un tamaño imposible.");
        var puntos = new byte[ancho * alto * 4];
        var fijado = GCHandle.Alloc(puntos, GCHandleType.Pinned);
        try
        {
            var mapa = Nativo.FPDFBitmap_CreateEx(ancho, alto, Nativo.Bgra, fijado.AddrOfPinnedObject(), ancho * 4);
            if (mapa == 0) throw new PdfDanadoException("No hay memoria para dibujar la página.");
            _ = Nativo.FPDFBitmap_FillRect(mapa, 0, 0, ancho, alto, 0xFFFFFFFF);
            Nativo.FPDF_RenderPageBitmap(mapa, p, 0, 0, ancho, alto, 0, Nativo.ConAnotaciones);
            Nativo.FPDFBitmap_Destroy(mapa);
        }
        finally
        {
            fijado.Free();
        }

        return new PaginaDibujada(ancho, alto, puntos);
    });

    /// <summary>Dibuja directamente en la impresora, como vector: texto y QR nítidos. Solo en Windows.</summary>
    internal void DibujarEnImpresora(int pagina, nint contexto, int x, int y, int ancho, int alto) => ConPagina(pagina, p =>
    {
        Nativo.FPDF_RenderPage(contexto, p, x, y, ancho, alto, 0, Nativo.ConAnotaciones | Nativo.ParaImprimir);
        return true;
    });

    public void Dispose()
    {
        lock (Turno)
        {
            if (_documento == 0) return;
            Nativo.FPDF_CloseDocument(_documento);
            _documento = 0;
        }

        _contenido.Free();
    }

    private T ConPagina<T>(int numero, Func<nint, T> usar)
    {
        lock (Turno)
        {
            ObjectDisposedException.ThrowIf(_documento == 0, this);
            var pagina = Nativo.FPDF_LoadPage(_documento, numero);
            if (pagina == 0) throw new PdfDanadoException($"No se puede leer la página {numero + 1}.");
            try
            {
                return usar(pagina);
            }
            finally
            {
                Nativo.FPDF_ClosePage(pagina);
            }
        }
    }
}

internal static partial class Nativo
{
    public const int Bgra = 4;
    public const int ConAnotaciones = 0x01;
    public const int ParaImprimir = 0x800;
    private const string Pdfium = "pdfium";

    [LibraryImport(Pdfium)]
    public static partial void FPDF_InitLibrary();

    [LibraryImport(Pdfium, StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint FPDF_LoadMemDocument(nint datos, int tamano, string? contrasena);

    [LibraryImport(Pdfium)]
    public static partial int FPDF_GetPageCount(nint documento);

    [LibraryImport(Pdfium)]
    public static partial nint FPDF_LoadPage(nint documento, int pagina);

    [LibraryImport(Pdfium)]
    public static partial float FPDF_GetPageWidthF(nint pagina);

    [LibraryImport(Pdfium)]
    public static partial float FPDF_GetPageHeightF(nint pagina);

    [LibraryImport(Pdfium)]
    public static partial nint FPDFBitmap_CreateEx(int ancho, int alto, int formato, nint primero, int paso);

    [LibraryImport(Pdfium)]
    public static partial int FPDFBitmap_FillRect(nint mapa, int x, int y, int ancho, int alto, uint color);

    [LibraryImport(Pdfium)]
    public static partial void FPDF_RenderPageBitmap(nint mapa, nint pagina, int x, int y, int ancho, int alto, int giro, int opciones);

    [LibraryImport(Pdfium)]
    public static partial void FPDF_RenderPage(nint contexto, nint pagina, int x, int y, int ancho, int alto, int giro, int opciones);

    [LibraryImport(Pdfium)]
    public static partial void FPDFBitmap_Destroy(nint mapa);

    [LibraryImport(Pdfium)]
    public static partial void FPDF_ClosePage(nint pagina);

    [LibraryImport(Pdfium)]
    public static partial void FPDF_CloseDocument(nint documento);
}
