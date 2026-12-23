using System.Globalization;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Infraestructura.Seguridad;

namespace FactuDesk.Infraestructura.Sistema;

/// <summary>
/// «Facturas\2027\F-2027-0001 Cliente.pdf». Está en la carpeta del usuario y no en Documentos, que OneDrive suele sincronizar.
/// Es una comodidad: el original está dentro de la base de datos.
/// </summary>
public sealed class CarpetaFacturas(Func<string?> elegida) : ICarpetaFacturas
{
    public static string DeFabrica { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Facturas");

    public string Raiz => elegida() is { Length: > 0 } ruta ? ruta : DeFabrica;

    public string Guardar(int anio, string nombreArchivo, byte[] contenido)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        var carpeta = Path.Combine(Raiz, anio.ToString(CultureInfo.InvariantCulture));
        Directory.CreateDirectory(carpeta);
        string nombre = Path.GetFileNameWithoutExtension(nombreArchivo), extension = Path.GetExtension(nombreArchivo);
        for (var i = 1; ; i++)
        {
            var ruta = Path.Combine(carpeta, i == 1 ? nombreArchivo : $"{nombre} ({i}){extension}");
            if (!File.Exists(ruta))
            {
                Archivos.EscribirDeUnaVez(ruta, contenido);
                return ruta;
            }

            if (EsIgual(ruta, contenido)) return ruta;
            // Hay otro archivo con ese nombre y no es el mismo: no se pisa.
        }
    }

    public byte[]? Buscar(int anio, string numSerie)
    {
        var carpeta = Path.Combine(Raiz, anio.ToString(CultureInfo.InvariantCulture));
        if (!Directory.Exists(carpeta)) return null;
        var archivo = Directory.EnumerateFiles(carpeta, "*.pdf").Where(a => Path.GetFileName(a).StartsWith(numSerie.Replace('/', '-') + " ", StringComparison.OrdinalIgnoreCase)).OrderBy(a => a.Length).ThenBy(a => a, StringComparer.OrdinalIgnoreCase).FirstOrDefault(); // El original antes que «(2)»
        return archivo is null ? null : File.ReadAllBytes(archivo);
    }

    private static bool EsIgual(string ruta, byte[] contenido) => new FileInfo(ruta).Length == contenido.Length && File.ReadAllBytes(ruta).AsSpan().SequenceEqual(contenido);
}
