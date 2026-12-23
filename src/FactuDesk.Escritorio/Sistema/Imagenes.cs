using Avalonia.Media.Imaging;
using FactuDesk.Dominio;

namespace FactuDesk.Escritorio.Sistema;

public static class Imagenes
{
    private const long Maximo = 20_000_000;

    /// <summary>Lee un logotipo, comprueba que es una imagen y la reduce: más grande solo engordaría cada PDF.</summary>
    public static (byte[] Contenido, string Mime) PrepararLogo(string ruta, int anchoMaximo)
    {
        if (new FileInfo(ruta).Length > Maximo) throw new ReglaNegocioException("Esa imagen es demasiado grande. Usa una de menos de 20 MB.");
        var datos = File.ReadAllBytes(ruta);
        var esPng = datos.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]);
        var esJpeg = datos.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]);
        if (!esPng && !esJpeg) throw new ReglaNegocioException("El logotipo tiene que ser una imagen PNG o JPG.");
        try
        {
            using var original = new Bitmap(new MemoryStream(datos));
            if (original.PixelSize.Width <= anchoMaximo) return (datos, esPng ? "image/png" : "image/jpeg");
            using var reducida = Bitmap.DecodeToWidth(new MemoryStream(datos), anchoMaximo, BitmapInterpolationMode.HighQuality);
            using var salida = new MemoryStream();
            reducida.Save(salida, new PngBitmapEncoderOptions());
            return (salida.ToArray(), "image/png");
        }
        catch (Exception e) when (e is not (OutOfMemoryException or ReglaNegocioException))
        {
            throw new ReglaNegocioException("No se ha podido leer esa imagen. Prueba a guardarla otra vez como PNG.", e);
        }
    }
}
