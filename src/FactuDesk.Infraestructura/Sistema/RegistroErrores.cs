using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace FactuDesk.Infraestructura.Sistema;

/// <summary>
/// Anota los fallos para poder arreglarlos. Nunca nombres, NIF, correos, importes ni contenido de facturas: se guarda dónde ocurrió, y del
/// mensaje solo lo que queda después de tacharlo. Treinta días.
/// </summary>
public sealed partial class RegistroErrores(string carpeta, string version)
{
    private const int Dias = 30;
    private readonly Lock _turno = new();

    public string Carpeta => carpeta;

    public void Anotar(string donde, Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        var t = new StringBuilder(donde);
        for (var e = error; e is not null; e = e.InnerException) t.AppendLine().Append(e.GetType().FullName).Append(" (0x").Append(e.HResult.ToString("X8", CultureInfo.InvariantCulture)).Append("): ").AppendLine(Tachar(e.Message)).Append(Carpeta_().Replace(e.StackTrace ?? "", "$1[usuario]"));
        Escribir("ERROR", t.ToString());
    }

    public void Anotar(string mensaje) => Escribir("INFO", Tachar(mensaje));

    /// <summary>Un ZIP con lo anotado y la versión del sistema. No lleva la base de datos.</summary>
    public void GuardarInforme(string destino)
    {
        using var zip = ZipFile.Open(destino, ZipArchiveMode.Create);
        if (Directory.Exists(carpeta)) foreach (var a in Directory.EnumerateFiles(carpeta, "*.log")) zip.CreateEntryFromFile(a, Path.GetFileName(a));
        using var texto = new StreamWriter(zip.CreateEntry("sistema.txt").Open(), Encoding.UTF8);
        texto.WriteLine($"FactuDesk {version}\n{RuntimeInformation.OSDescription} {RuntimeInformation.OSArchitecture}\n{RuntimeInformation.FrameworkDescription}\nEste informe no contiene nombres, NIF, importes ni facturas.");
    }

    internal static string Tachar(string texto)
    {
        texto = Entrecomillado().Replace(texto, "«…»");
        texto = Correo().Replace(texto, "[correo]");
        texto = Identificador().Replace(texto, "[número]");
        return Carpeta_().Replace(texto, "$1[usuario]");
    }

    private void Escribir(string clase, string texto)
    {
        try
        {
            lock (_turno)
            {
                Directory.CreateDirectory(carpeta);
                var ahora = DateTimeOffset.Now;
                File.AppendAllText(Path.Combine(carpeta, $"factudesk-{ahora:yyyy-MM-dd}.log"), $"{ahora:yyyy-MM-dd HH:mm:ss zzz} [{clase}] {version} {texto}{Environment.NewLine}");
                foreach (var viejo in Directory.EnumerateFiles(carpeta, "factudesk-*.log").Where(a => File.GetLastWriteTime(a) < DateTime.Now.AddDays(-Dias))) File.Delete(viejo);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Anotar un fallo no puede provocar otro.
        }
    }

    [GeneratedRegex("«[^»]*»|\"[^\"]*\"|'[^']*'|“[^”]*”")]
    private static partial Regex Entrecomillado();

    [GeneratedRegex(@"[^\s@<>()]+@[^\s@<>()]+")]
    private static partial Regex Correo();

    // NIF, IBAN, teléfonos, importes y números de factura
    [GeneratedRegex(@"\b[A-Z]{2}\d{2}[ \d]{10,}\d\b|\b[A-Z]{1,6}-\d{4}-\d+\b|\b[A-Z]?\d{7,}[A-Z]?\b|\b\d[\d.]*,\d{2}\b", RegexOptions.IgnoreCase)]
    private static partial Regex Identificador();

    [GeneratedRegex(@"([\\/](?:Users|home|Usuarios)[\\/])[^\\/]+", RegexOptions.IgnoreCase)]
    private static partial Regex Carpeta_();
}
