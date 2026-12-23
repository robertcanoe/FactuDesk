using System.ComponentModel;
using System.Diagnostics;
using FactuDesk.Aplicacion.Contratos;

namespace FactuDesk.Infraestructura.Sistema;

/// <summary>Abre archivos con el programa que tenga puesto el usuario. Solo rutas que existen y direcciones «mailto:».</summary>
public sealed class EscritorioDelSistema : IEscritorio
{
    private const int MaximoMailto = 1900; // A partir de unos 2.000 caracteres, Windows no abre el programa de correo

    public void Abrir(string ruta)
    {
        if (!File.Exists(ruta) && !Directory.Exists(ruta)) throw new FileNotFoundException("Ese archivo ya no está donde se guardó.", ruta);
        Lanzar(new ProcessStartInfo(Path.GetFullPath(ruta)) { UseShellExecute = true });
    }

    public void EnsenarEnCarpeta(string ruta)
    {
        if (!File.Exists(ruta)) throw new FileNotFoundException("Ese archivo ya no está donde se guardó.", ruta);
        if (OperatingSystem.IsWindows())
        {
            var explorador = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")) { UseShellExecute = false };
            explorador.Arguments = $"/select,\"{Path.GetFullPath(ruta)}\""; // El Explorador no entiende los argumentos entrecomillados por separado
            Lanzar(explorador);
        }
        else
        {
            Abrir(Path.GetDirectoryName(Path.GetFullPath(ruta))!);
        }
    }

    public void PrepararCorreo(string para, string asunto, string mensaje) => Lanzar(new ProcessStartInfo(Mailto(para, asunto, mensaje)) { UseShellExecute = true });

    internal static string Mailto(string para, string asunto, string mensaje)
    {
        var direccion = $"mailto:{Uri.EscapeDataString(para).Replace("%40", "@", StringComparison.Ordinal)}?subject={Uri.EscapeDataString(asunto)}&body=";
        var cuerpo = Uri.EscapeDataString(mensaje.ReplaceLineEndings("\r\n"));
        while (direccion.Length + cuerpo.Length > MaximoMailto)
        {
            mensaje = mensaje[..(mensaje.Length * 9 / 10)];
            cuerpo = Uri.EscapeDataString(mensaje.ReplaceLineEndings("\r\n"));
        }

        return direccion + cuerpo;
    }

    private static void Lanzar(ProcessStartInfo inicio)
    {
        try
        {
            using var proceso = Process.Start(inicio);
        }
        catch (Win32Exception e)
        {
            throw new InvalidOperationException("Windows no sabe con qué programa abrirlo. Puede que falte instalar uno.", e);
        }
    }
}
