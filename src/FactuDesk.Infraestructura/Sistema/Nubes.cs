using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using FactuDesk.Aplicacion.Contratos;

namespace FactuDesk.Infraestructura.Sistema;

/// <summary>
/// Pregunta a Windows si una carpeta pertenece a una nube. OneDrive puede llevarse el Escritorio y Documentos sin que nadie lo note.
/// Detecta OneDrive y las que usan el mismo sistema de Windows; de otras, solo reconoce sus carpetas habituales.
/// </summary>
public sealed partial class Nubes : INubes
{
    private static readonly string[] Conocidas = ["OneDrive", "Dropbox", "Google Drive", "GoogleDrive", "Mi unidad", "iCloudDrive", "iCloud Drive", "Nextcloud", "ownCloud", "MEGA", "MEGAsync", "pCloud", "Box Sync", "Proton Drive", "Tresorit", "SynologyDrive"];

    public string? QuienSincroniza(string ruta)
    {
        if (string.IsNullOrWhiteSpace(ruta)) return null;
        var completa = Path.GetFullPath(ruta);
        foreach (var variable in (string[])["OneDrive", "OneDriveConsumer", "OneDriveCommercial"])
            if (Environment.GetEnvironmentVariable(variable) is { Length: > 3 } raiz && EstaDentro(completa, raiz)) return "OneDrive";

        // «OneDrive - Empresa SL» también es OneDrive.
        foreach (var parte in completa.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            if (Conocidas.FirstOrDefault(n => parte.Equals(n, StringComparison.OrdinalIgnoreCase) || parte.StartsWith(n + " - ", StringComparison.OrdinalIgnoreCase)) is { } nube) return nube;

        return OperatingSystem.IsWindowsVersionAtLeast(10, 0, 16299) && SegunWindows(completa) ? "una nube" : null;
    }

    internal static bool EstaDentro(string ruta, string raiz)
    {
        var limpia = Path.GetFullPath(raiz).TrimEnd(Path.DirectorySeparatorChar);
        return ruta.Equals(limpia, StringComparison.OrdinalIgnoreCase) || ruta.StartsWith(limpia + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    [SupportedOSPlatform("windows10.0.16299")]
    private static bool SegunWindows(string ruta)
    {
        // La función necesita una carpeta que exista: se sube hasta encontrarla.
        var carpeta = ruta;
        while (!Directory.Exists(carpeta))
        {
            if (Path.GetDirectoryName(carpeta) is not { } padre) return false;
            carpeta = padre;
        }

        var espacio = new byte[4096];
        try
        {
            return CfGetSyncRootInfoByPath(carpeta, 0, espacio, espacio.Length, out _) == 0; // S_OK: está dentro de una carpeta sincronizada
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    [LibraryImport("cldapi", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CfGetSyncRootInfoByPath(string ruta, int clase, [Out] byte[] datos, int tamano, out int devuelto);
}
