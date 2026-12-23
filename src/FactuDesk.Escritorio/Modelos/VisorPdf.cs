using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using FactuDesk.Infraestructura.Pdf;

namespace FactuDesk.Escritorio.Modelos;

/// <summary>Las páginas de un PDF como imágenes, para verlas dentro del programa.</summary>
public static class VisorPdf
{
    private const float Ppp = 150;
    private const int MaximoPaginas = 30;

    public static IReadOnlyList<Bitmap> Paginas(byte[] pdf)
    {
        using var abierto = new PdfAbierto(pdf);
        var paginas = new List<Bitmap>();
        for (var i = 0; i < Math.Min(abierto.Paginas, MaximoPaginas); i++)
        {
            var p = abierto.Dibujar(i, Ppp);
            var fijado = GCHandle.Alloc(p.Bgra, GCHandleType.Pinned);
            try
            {
                paginas.Add(new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Opaque, fijado.AddrOfPinnedObject(), new PixelSize(p.Ancho, p.Alto), new Vector(96, 96), p.Ancho * 4));
            }
            finally
            {
                fijado.Free();
            }
        }

        return paginas;
    }
}
